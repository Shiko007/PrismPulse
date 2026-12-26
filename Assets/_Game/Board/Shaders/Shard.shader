Shader "PrismPulse/Shard"
{
    // The clear shell of a sculpture shard. Dark glass until it is lit.
    Properties { _Color ("Colour (linear)", Vector) = (0.2, 0.4, 1, 1) _Lit ("Lit", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+200" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex ShardVert
            #pragma fragment Frag
            #include "ShardCommon.hlsl"

            half4 Frag(Out i) : SV_Target
            {
                half3 n = normalize(i.n);
                half nv = saturate(dot(n, i.v));
                half edge = pow(1 - nv, 2.5h);
                half3 env = ShardEnv(reflect(-i.v, n));
                half on = saturate(_Lit);
                half3 dark = _Color.rgb * (0.03h + 0.10h * edge) + env * (0.10h + 0.55h * edge);
                half3 lit = _Color.rgb * _Color.rgb * 0.25h + _Color.rgb * (0.16h + 0.75h * edge) * max(1, _Lit) + env * (0.03h + 0.3h * edge);
                return half4(lerp(dark, lit, on), lerp(0.72h + 0.2h * edge, 0.35h + 0.35h * edge, on));
            }
            ENDHLSL
        }
    }
}
