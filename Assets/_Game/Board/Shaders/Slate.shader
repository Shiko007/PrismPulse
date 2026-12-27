Shader "PrismPulse/Slate"
{
    Properties
    {
        _Base ("Base (linear)", Vector) = (0.03, 0.035, 0.06, 1)
        _Checker ("Checker", Range(0, 0.5)) = 0.08
        _Receive ("Light received", Float) = 1
    }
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
                float4 _Base;
                float _Checker, _Receive;
            CBUFFER_END

            half4 Frag(MeshOut i) : SV_Target
            {
                half3 n = normalize(i.n);
                half4 pool = BoardLight(i.ws.xz + n.xz * 0.12);
                half3 base = _Base.rgb;
                float2 parity = frac((floor(i.ws.xz - _BoardLightRect.xy) ) * 0.5);
                base *= 1 + (abs(parity.x - parity.y) > 0.25 ? _Checker : -_Checker);
                half3 c = base * KeyLight(n) * 3.0h;
                // Bevels facing the viewer's light get a thin sheen, so tiles read as separate stones.
                half3 r = reflect(-i.v, n);
                half f = pow(1 - saturate(dot(n, i.v)), 4);
                c += StudioEnv(r) * (0.14h * f + 0.12h * saturate(1 - n.y));
                c *= 1 - 0.75h * saturate(pool.a);
                c += pool.rgb * (base * 5.0h + 0.09h) * _Receive * saturate(0.55h + 0.45h * n.y);
                c += BoardWave(i.ws) * (base * 6 + 0.04h);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
