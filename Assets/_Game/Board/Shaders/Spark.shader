Shader "PrismPulse/Spark"
{
    // A soft point of light on its way to the sculpture, in front of everything on the stage.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+250" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"

            struct In { float3 p : POSITION; float4 color : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Out { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Out Vert(In i)
            {
                Out o;
                o.positionCS = TransformWViewToHClip(TransformWorldToView(i.p) + float3(i.a.xy * i.a.zw, 0));
                o.uv = i.a.xy;
                o.color = i.color;
                return o;
            }

            half4 Frag(Out i) : SV_Target
            {
                float r = dot(i.uv, i.uv);
                half edge = saturate(1 - r);
                half3 c = i.color.rgb * exp(-r * 6) + (i.color.rgb + 0.25h) * exp(-r * 60) * 1.6h;
                return half4(c * edge * i.color.a, 0);
            }
            ENDHLSL
        }
    }
}
