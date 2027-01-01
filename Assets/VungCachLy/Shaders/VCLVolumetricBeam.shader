Shader "VungCachLy/VolumetricBeam"
{
    Properties
    {
        _BeamColor ("Beam Color", Color) = (0.72, 0.84, 0.96, 0.14)
        _FadePower ("Edge Fade", Range(0.5, 6)) = 2.2
        _SoftDepth ("Soft Depth Fade", Range(0.1, 4.0)) = 1.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BeamColor;
                float _FadePower;
                float _SoftDepth;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.wp = TransformObjectToWorld(v.pos.xyz);
                o.wn = TransformObjectToWorldNormal(v.nrm);
                o.uv = v.uv;
                o.pos = TransformWorldToHClip(o.wp);
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float edge = pow(max(abs(dot(normalize(i.wn), V)), 1e-4), _FadePower);
                float along = smoothstep(0.0, 0.15, i.uv.y) * (1.0 - smoothstep(0.25, 1.0, i.uv.y));
                float dust = 0.85 + 0.15 * sin(i.wp.x * 6.0 + _Time.y * 0.7) * cos(i.wp.y * 5.0 - _Time.y * 0.5);

                float2 screenUV = i.screenPos.xy / max(0.0001, i.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float beamEye = LinearEyeDepth(i.pos.z, _ZBufferParams);
                float depthFade = saturate((sceneEye - beamEye) / max(0.05, _SoftDepth));

                float a = _BeamColor.a * edge * along * dust * depthFade;
                return half4(_BeamColor.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
