Shader "PrismPulse/Veil"
{
    // Black like the empty stage, on a quad between the board and the sculpture: fading it in makes the board disappear.
    Properties
    {
        _Alpha ("Alpha", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+150" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Alpha;
            CBUFFER_END

            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return half4(0, 0, 0, _Alpha); }
            ENDHLSL
        }
    }
}
