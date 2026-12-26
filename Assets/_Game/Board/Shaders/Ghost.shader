Shader "PrismPulse/Ghost"
{
    // The outline of a piece where a hint wants it.
    Properties { _Color ("Colour (linear)", Vector) = (1.3, 0.92, 0.38, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+60" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex MeshVert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END
            half4 Frag(MeshOut i) : SV_Target
            {
                half3 n = normalize(i.n);
                half edge = pow(1 - saturate(dot(n, i.v)), 1.5h);
                half breathe = 0.8h + 0.2h * _BoardFlow * sin(_BoardTime * 4);
                return half4(_Color.rgb * (0.05h + 0.55h * edge + 0.12h * saturate(n.y)) * breathe, 0);
            }
            ENDHLSL
        }
    }
}
