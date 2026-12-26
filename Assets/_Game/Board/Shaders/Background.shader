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
                float2 uv = i.uv;
                float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;
                float2 p = (uv - 0.5) * float2(aspect, 1) / max(aspect, 0.6);
                half3 c = lerp(_Bottom.rgb, _Top.rgb, smoothstep(0.0, 1.0, uv.y));
                float t = _BoardTime * 0.05 * _BoardFlow;
                float2 a = p - float2(-0.35 + 0.10 * sin(t), -0.42 + 0.06 * cos(t * 0.8));
                float2 b = p - float2(0.38 + 0.08 * cos(t * 0.7), 0.40 + 0.07 * sin(t * 1.1));
                c += _GlowA.rgb * exp(-dot(a, a) * 4.5);
                c += _GlowB.rgb * exp(-dot(b, b) * 5.5);
                c *= 1 - 0.5 * saturate(dot(p, p));
                // One 8-bit step of noise, so dark gradients never band.
                float noise = frac(52.9829189 * frac(dot(i.cs.xy, float2(0.06711056, 0.00583715))));
                c += (noise - 0.5) * 0.0011;
                return half4(max(c, 0), 1);
            }
            ENDHLSL
        }
    }
}
