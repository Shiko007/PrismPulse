Shader "PrismPulse/Glass"
{
    // Glass without a screen copy: it bends its look-up into the board's light map instead of the frame buffer.
    Properties
    {
        _Tint ("Tint (linear, a = body)", Vector) = (0.6, 0.75, 1, 0.25)
        _Inner ("Light inside (linear)", Vector) = (0, 0, 0, 0)
        _Pulse ("Unsettled pulse", Float) = 0
        _Gone ("Broken away", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+50" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Inner;
                float _Pulse;
                float _Gone;
            CBUFFER_END

            MeshOut Vert(MeshIn i)
            {
                MeshOut o = MeshVert(i);
                if (_Gone > 0.5) o.positionCS = float4(0, 0, 0, 1); // no area, nothing is drawn
                return o;
            }

            half4 Frag(MeshOut i) : SV_Target
            {
                half3 n = normalize(i.n);
                half nv = saturate(dot(n, i.v));
                half edge = pow(1 - nv, 3);
                half3 env = StudioEnv(reflect(-i.v, n));

                half3 bent = BoardLight(i.ws.xz - n.xz * 0.38).rgb;
                half3 body = _Tint.rgb * (0.10h + 0.55h * edge) * (0.4h + KeyLight(n) * 2.2h);
                body += _Tint.rgb * bent * 0.30h;

                float beat = _BoardTime * 5.0;
                half pulse = 1 + _Pulse * _BoardFlow * (sin(beat) * 0.6 + sin(beat * 1.7) * 0.4);
                half3 inner = _Inner.rgb * pulse * (0.35h + 0.65h * nv * nv + 0.5h * edge);

                half3 c = body + env * (0.10h + 0.75h * edge) + inner + BoardWave(i.ws) * 0.5h;
                half alpha = saturate(_Tint.a + 0.45h * edge);
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
