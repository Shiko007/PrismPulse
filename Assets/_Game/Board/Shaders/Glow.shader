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
            #pragma vertex MeshVert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Pulse;
            CBUFFER_END

            half4 Frag(MeshOut i) : SV_Target
            {
                half3 n = normalize(i.n);
                half nv = saturate(dot(n, i.v));
                float beat = _BoardTime * 5.0;
                half pulse = 1 + _Pulse * _BoardFlow * (sin(beat) * 0.6 + sin(beat * 1.7) * 0.4);
                half3 c = _Color.rgb * pulse * (0.55h + 0.45h * nv) + StudioEnv(reflect(-i.v, n)) * 0.08h;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
