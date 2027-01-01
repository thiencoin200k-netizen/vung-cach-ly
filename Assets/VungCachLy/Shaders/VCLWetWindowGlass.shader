Shader "VungCachLy/WetWindowGlass"
{
    Properties
    {
        _Tint ("Glass Tint", Color) = (0.58, 0.76, 0.80, 0.24)
        _RainNormal ("Rain Drop Normal", 2D) = "bump" {}
        _DripSpeed ("Drip Speed", Float) = 0.14
        _Distort ("Normal Strength", Range(0,2)) = 0.65
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wt : TEXCOORD2;
                float3 wb : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };

            TEXTURE2D(_RainNormal); SAMPLER(sampler_RainNormal);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _DripSpeed, _Distort;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.wp = TransformObjectToWorld(v.pos.xyz);
                float3 wn = normalize(TransformObjectToWorldNormal(v.nrm));
                float3 upRef = abs(wn.y) > 0.95 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                float3 wt = normalize(cross(upRef, wn));
                float3 wb = normalize(cross(wn, wt));
                o.wn = wn;
                o.wt = wt;
                o.wb = wb;
                // General-axis triplanar-style projection using surface tangent frame
                o.uv = float2(dot(o.wp, wt), dot(o.wp, wb)) * 0.7;
                o.pos = TransformWorldToHClip(o.wp);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv1 = i.uv + float2(0.0, _Time.y * _DripSpeed);
                float2 uv2 = i.uv * 1.65 + float2(0.21, _Time.y * _DripSpeed * 0.72);
                float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_RainNormal, sampler_RainNormal, uv1), _Distort);
                float3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_RainNormal, sampler_RainNormal, uv2), _Distort * 0.6);
                float2 dn = (n1.xy + n2.xy) * 0.35;
                float3 N = normalize(i.wn + i.wt * dn.x + i.wb * dn.y);
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float fres = 0.14 + 0.86 * pow(max(1.0 - abs(dot(N, V)), 1e-4), 3.0);
                float spec = pow(max(saturate(dot(reflect(-normalize(float3(0.6, 0.7, 0.3)), N), V)), 1e-4), 36.0);
                float3 col = _Tint.rgb + float3(0.85, 0.92, 1.0) * spec * 1.4;
                float alpha = saturate(_Tint.a + fres * 0.32 + spec * 0.5);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
