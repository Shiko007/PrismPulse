Shader "PrismPulse/Frame"
{
    // Dark metal and silver mirrors. The world light map colours bevels that face a beam.
    Properties
    {
        _Base ("Base (linear)", Vector) = (0.10, 0.11, 0.15, 1)
        _Reflect ("Reflection", Float) = 0.8
        _Catch ("Beam light caught", Float) = 0.5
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
                float _Reflect, _Catch;
            CBUFFER_END

            half4 Frag(MeshOut i) : SV_Target
            {
                half3 n = normalize(i.n);
                half3 r = reflect(-i.v, n);
                half fresnel = 0.6h + 0.4h * pow(1 - saturate(dot(n, i.v)), 3);
                half3 c = _Base.rgb * KeyLight(n) * 1.6h + StudioEnv(r) * _Reflect * fresnel * (_Base.rgb * 3 + 0.12h);
                half4 pool = BoardLight(i.ws.xz + n.xz * 0.30);
                c += pool.rgb * (_Base.rgb * 1.6h + 0.03h) * _Catch * (0.35h + 0.9h * saturate(1 - n.y));
                c += BoardWave(i.ws) * _Base.rgb;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
