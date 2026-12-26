Shader "PrismPulse/ShardCore"
{
    // The light inside a sculpture shard.
    Properties { _Color ("Colour (linear)", Vector) = (0.2, 0.4, 1, 1) _Lit ("Lit", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex ShardVert
            #pragma fragment Frag
            #include "ShardCommon.hlsl"

            half4 Frag(Out i) : SV_Target
            {
                half nv = saturate(dot(normalize(i.n), i.v));
                half3 dark = _Color.rgb * 0.02h;
                half3 lit = (_Color.rgb + 0.06h) * (0.7h + 0.9h * nv * nv) * max(1, _Lit);
                return half4(lerp(dark, lit, saturate(_Lit)), 1);
            }
            ENDHLSL
        }
    }
}
