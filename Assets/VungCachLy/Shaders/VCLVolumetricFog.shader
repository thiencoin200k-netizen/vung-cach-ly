Shader "VungCachLy/VolumetricFogFullscreen"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.34, 0.43, 0.52, 1)
        _Density ("Fog Density", Range(0, 0.2)) = 0.022
        _HeightFalloff ("Height Falloff", Range(0.05, 1.5)) = 0.35
        _BaseHeight ("Base Height", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "VCLVolumetricFogPass"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _VCLFogBaseHeight;

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _Density, _HeightFalloff, _BaseHeight;
            CBUFFER_END

            float hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float smoothNoise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash3(i + float3(0, 0, 0));
                float n100 = hash3(i + float3(1, 0, 0));
                float n010 = hash3(i + float3(0, 1, 0));
                float n110 = hash3(i + float3(1, 1, 0));
                float n001 = hash3(i + float3(0, 0, 1));
                float n101 = hash3(i + float3(1, 0, 1));
                float n011 = hash3(i + float3(0, 1, 1));
                float n111 = hash3(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float4 sceneCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float rawDepth = SampleSceneDepth(uv);
                float3 wp = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = wp - ro;
                float dist = min(length(rd), 42.0);
                rd /= max(0.0001, length(rd));

                float baseH = (_VCLFogBaseHeight != 0.0) ? _VCLFogBaseHeight : (ro.y - 1.55);
                float3 accum = 0;
                float trans = 1.0;
                const int STEPS = 10;
                float stepLen = dist / STEPS;
                for (int i = 0; i < STEPS; i++)
                {
                    float t = (i + 0.5) * stepLen;
                    float3 p = ro + rd * t;
                    float hFade = exp(-max(0.0, p.y - baseH) * _HeightFalloff);
                    float n = smoothNoise3(p * 0.35 + float3(_Time.y * 0.04, 0.0, _Time.y * 0.02));
                    float d = _Density * hFade * (0.80 + 0.40 * n);
                    float segT = exp(-d * stepLen);
                    accum += trans * (1.0 - segT) * _FogColor.rgb;
                    trans *= segT;
                }
                return half4(sceneCol.rgb * trans + accum, sceneCol.a);
            }
            ENDHLSL
        }
    }
}
