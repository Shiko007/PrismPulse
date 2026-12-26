Shader "PrismPulse/Veil"
{
    // The empty stage again, on a quad between the board and the sculpture: fading it in makes the board disappear.
    Properties
    {
        _Alpha ("Alpha", Float) = 1
        _Top ("Top (linear)", Vector) = (0.01, 0.012, 0.04, 1)
        _Bottom ("Bottom (linear)", Vector) = (0.004, 0.004, 0.012, 1)
        _GlowA ("Glow A (linear)", Vector) = (0.03, 0.02, 0.09, 1)
        _GlowB ("Glow B (linear)", Vector) = (0.01, 0.04, 0.07, 1)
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
                float4 _Top, _Bottom, _GlowA, _GlowB;
                float _Alpha;
            CBUFFER_END
            #include "Backdrop.hlsl"

            struct Out { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            Out Vert(float4 p : POSITION)
            {
                Out o;
                o.cs = TransformObjectToHClip(p.xyz);
                float2 at = o.cs.xy / o.cs.w; // the quad faces the camera, so this runs evenly over it
                o.uv = float2(at.x, at.y * _ProjectionParams.x) * 0.5 + 0.5;
                return o;
            }
            half4 Frag(Out i) : SV_Target { return half4(Backdrop(i.uv, i.cs.xy), _Alpha); }
            ENDHLSL
        }
    }
}
