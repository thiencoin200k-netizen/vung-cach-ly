Shader "VungCachLy/OvercastSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.14, 0.21, 0.28, 1)
        _MidCloudColor ("Mid Cloud Color", Color) = (0.28, 0.36, 0.43, 1)
        _HorizonColor ("Horizon Color", Color) = (0.48, 0.54, 0.58, 1)
        _CloudBreakColor ("Cloud Break", Color) = (0.76, 0.72, 0.65, 1)
        _CloudSpeed ("Cloud Speed", Float) = 0.012
        _NightFactor ("Night Factor", Range(0,1)) = 0
        _VCLLightning ("Lightning Flash", Range(0,2)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 pos : POSITION; };
            struct Varyings { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor, _MidCloudColor, _HorizonColor, _CloudBreakColor;
                float _CloudSpeed, _NightFactor, _VCLLightning;
            CBUFFER_END

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), u.x),
                            lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int i = 0; i < 4; i++) { v += a * noise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.dir = v.pos.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(max(h, 1e-4), 0.55));
                float t = _Time.y * _CloudSpeed;
                float2 uv = d.xz / max(0.12, d.y + 0.16);
                float c1 = fbm(uv * 0.9 + float2(t, t * 0.45));
                float c2 = fbm(uv * 2.1 - float2(t * 0.7, t * 0.3));
                float cloud = smoothstep(0.28, 0.76, c1 * 0.68 + c2 * 0.32);
                float bright = smoothstep(0.55, 0.85, c1 - c2 * 0.25);
                float3 cloudCol = lerp(_MidCloudColor.rgb, _ZenithColor.rgb * 0.72, cloud);
                cloudCol = lerp(cloudCol, _CloudBreakColor.rgb, bright * (1.0 - _NightFactor * 0.85) * 0.55);
                sky = lerp(sky, cloudCol, smoothstep(0.0, 0.24, d.y + 0.06) * 0.88);
                // Warm twilight break near horizon (+X/+Z direction facing balcony)
                float sunBand = pow(max(saturate(dot(normalize(float3(0.85, 0.12, 0.4)), d)), 1e-4), 4.0);
                sky += float3(0.42, 0.30, 0.18) * sunBand * (1.0 - _NightFactor * 0.92) * 0.45;
                // Night darkening + lightning flash
                sky *= lerp(1.0, 0.14, _NightFactor);
                sky += float3(0.62, 0.76, 1.0) * _VCLLightning * (0.35 + cloud * 0.65);
                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
