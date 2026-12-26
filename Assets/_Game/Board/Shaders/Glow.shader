Shader "PrismPulse/Glow"
{
    Properties { _Color ("Colour (linear, HDR)", Vector) = (1, 1, 1, 1) _Pulse ("Unsettled pulse", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Pulse;
            CBUFFER_END

            struct In { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Out { float4 positionCS : SV_POSITION; half3 n : TEXCOORD0; half3 v : TEXCOORD1; half3 color : TEXCOORD2; };
            Out Vert(In i)
            {
                Out o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.n = TransformObjectToWorldNormal(i.normalOS);
                o.v = GetWorldSpaceNormalizeViewDir(ws);
                o.color = i.color.rgb;
                return o;
            }

            half4 Frag(Out i) : SV_Target
            {
                half3 n = normalize(i.n);
                half nv = saturate(dot(n, i.v));
                float beat = _BoardTime * 5.0;
                half pulse = 1 + _Pulse * _BoardFlow * (sin(beat) * 0.6 + sin(beat * 1.7) * 0.4);
                half3 c = _Color.rgb * i.color * pulse * (0.55h + 0.45h * nv) + StudioEnv(reflect(-i.v, n)) * 0.08h;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
