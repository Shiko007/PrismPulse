Shader "PrismPulse/Background"
{
    Properties
    {
        _Top ("Top (linear)", Vector) = (0.01, 0.012, 0.04, 1)
        _Bottom ("Bottom (linear)", Vector) = (0.004, 0.004, 0.012, 1)
        _GlowA ("Glow A (linear)", Vector) = (0.03, 0.02, 0.09, 1)
        _GlowB ("Glow B (linear)", Vector) = (0.01, 0.04, 0.07, 1)
    }
    SubShader
    {
        // After the opaque pieces, so covered pixels cost nothing.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+400" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Top, _Bottom, _GlowA, _GlowB;
            CBUFFER_END

            #include "Backdrop.hlsl"

            struct Out { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            Out Vert(float4 p : POSITION)
            {
                Out o;
                o.cs = float4(p.xy, UNITY_RAW_FAR_CLIP_VALUE, 1);
                o.uv = float2(p.x, p.y * _ProjectionParams.x) * 0.5 + 0.5; // upright whichever way the target is stored
                return o;
            }

            half4 Frag(Out i) : SV_Target
            {
                return half4(Backdrop(i.uv, i.cs.xy), 1);
            }
            ENDHLSL
        }
    }
}
