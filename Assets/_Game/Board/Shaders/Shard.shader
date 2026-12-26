Shader "PrismPulse/Shard"
{
    // Sculpture glass. Opaque, so a sculpture needs no sorting and costs one layer.
    Properties
    {
        _ColorA ("Colour low (linear)", Vector) = (0.2, 0.4, 1, 1)
        _ColorB ("Colour high (linear)", Vector) = (1, 0.3, 0.8, 1)
        _Lit ("Lit", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ColorA, _ColorB;
                float _Lit;
            CBUFFER_END
            struct Out { float4 positionCS : SV_POSITION; half3 n : TEXCOORD0; half3 v : TEXCOORD1; half h : TEXCOORD2; };

            // Lit in view space, because the sculpture stands in front of the camera wherever that points.
            Out Vert(MeshIn i)
            {
                Out o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.n = TransformWorldToViewDir(TransformObjectToWorldNormal(i.normalOS));
                o.v = -normalize(TransformWorldToView(ws));
                o.h = saturate(i.positionOS.y * 0.5);
                return o;
            }

            half4 Frag(Out i) : SV_Target
            {
                half3 n = normalize(i.n);
                half nv = saturate(dot(n, i.v));
                half edge = pow(1 - nv, 2.5h);
                half3 r = reflect(-i.v, n);
                half3 env = lerp(_EnvLow.rgb, _EnvHigh.rgb, saturate(r.y * 0.6h + 0.4h))
                    + _EnvBox.rgb * smoothstep(0.82h, 0.97h, dot(r, half3(-0.48h, 0.68h, 0.55h)));
                half3 tint = lerp(_ColorA.rgb, _ColorB.rgb, i.h);
                half3 dark = tint * (0.015h + 0.05h * edge) + env * (0.16h + 0.6h * edge);
                half3 lit = tint * (0.55h + 0.75h * nv * nv + 0.8h * edge) + env * 0.25h + 0.06h;
                return half4(lerp(dark, lit * max(1, _Lit), saturate(_Lit)), 1);
            }
            ENDHLSL
        }
    }
}
