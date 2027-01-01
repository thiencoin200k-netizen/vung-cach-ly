Shader "VungCachLy/PlanarFloorOverlay"
{
    Properties
    {
        _ReflectionStrength ("Global Strength", Range(0,1)) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 pos : POSITION; };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 reflClip : TEXCOORD1;
            };

            TEXTURE2D(_VCLPlanarReflectionTex);
            SAMPLER(sampler_VCLPlanarReflectionTex);
            float4x4 _VCLPlanarReflVP;
            float _VCLIsRaining;
            float _FloorY;

            CBUFFER_START(UnityPerMaterial)
                float _ReflectionStrength;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.worldPos = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.worldPos);
                o.reflClip = mul(_VCLPlanarReflVP, float4(o.worldPos, 1.0));
                return o;
            }

            float roomReflectMask(float3 wp, out float blurScale, out float wetRipple)
            {
                blurScale = 0.004;
                wetRipple = 0.0;
                float2 xz = wp.xz;

                // Basement B1 wet concrete & puddle reflections (Y around -3.40)
                if (wp.y < 0.0)
                {
                    if (xz.x > -13.8 && xz.x < 15.8 && xz.y > -11.8 && xz.y < 13.8)
                    {
                        float puddleWave = sin(xz.x * 0.45 + 0.7) * cos(xz.y * 0.52 - 0.3);
                        float puddleMask = smoothstep(0.15, 0.72, puddleWave * 0.5 + 0.5);
                        blurScale = lerp(0.005, 0.0014, puddleMask);
                        wetRipple = puddleMask * 0.65;
                        return lerp(0.14, 0.58, puddleMask);
                    }
                    return 0.0;
                }

                // Floor 6 (Căn 0603, hallway, wet balcony)
                if (xz.x > -6.05 && xz.x < -3.55 && xz.y > 17.15 && xz.y < 19.88) return 0.0;
                if (xz.x > 0.0 && xz.x < 1.45 && xz.y > 16.0 && xz.y < 24.0)
                {
                    blurScale = 0.0018;
                    wetRipple = _VCLIsRaining;
                    return 0.62;
                }
                if (xz.x < -4.18 && xz.x > -6.6 && xz.y > 21.95 && xz.y < 24.0)
                {
                    blurScale = 0.0025;
                    return 0.36;
                }
                if (xz.x < -6.62)
                {
                    blurScale = 0.002;
                    return 0.50;
                }
                if (xz.x >= -6.6 && xz.x <= 0.0 && xz.y >= 16.0 && xz.y <= 24.0)
                {
                    blurScale = 0.0055;
                    return 0.24;
                }
                return 0.0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float blur, ripple;
                float mask = roomReflectMask(i.worldPos, blur, ripple);
                if (mask < 0.01) discard;

                float2 ndc = i.reflClip.xy / max(0.0001, i.reflClip.w);
                float2 uv = ndc * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                if (_ProjectionParams.x < 0.0) uv.y = 1.0 - uv.y;
                #endif

                if (ripple > 0.1)
                {
                    float t = _Time.y * 5.0;
                    float2 p = i.worldPos.xz * 7.5;
                    float r1 = sin(length(frac(p) - 0.5) * 28.0 - t);
                    float r2 = sin(length(frac(p * 1.37 + 0.4) - 0.5) * 24.0 - t * 1.2);
                    uv += float2(r1 + r2, r1 - r2) * 0.0022 * ripple;
                }
                uv = saturate(uv);
                float3 refl = SAMPLE_TEXTURE2D(_VCLPlanarReflectionTex, sampler_VCLPlanarReflectionTex, uv).rgb * 0.4;
                refl += SAMPLE_TEXTURE2D(_VCLPlanarReflectionTex, sampler_VCLPlanarReflectionTex, saturate(uv + float2(blur, 0))).rgb * 0.15;
                refl += SAMPLE_TEXTURE2D(_VCLPlanarReflectionTex, sampler_VCLPlanarReflectionTex, saturate(uv - float2(blur, 0))).rgb * 0.15;
                refl += SAMPLE_TEXTURE2D(_VCLPlanarReflectionTex, sampler_VCLPlanarReflectionTex, saturate(uv + float2(0, blur))).rgb * 0.15;
                refl += SAMPLE_TEXTURE2D(_VCLPlanarReflectionTex, sampler_VCLPlanarReflectionTex, saturate(uv - float2(0, blur))).rgb * 0.15;

                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float fresnel = 0.06 + 0.94 * pow(max(1.0 - saturate(V.y), 1e-4), 4.0);
                float alpha = saturate(mask * fresnel * _ReflectionStrength);
                return half4(refl, alpha);
            }
            ENDHLSL
        }
    }
}
