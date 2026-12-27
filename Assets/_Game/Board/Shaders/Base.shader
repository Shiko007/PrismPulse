Shader "PrismPulse/Base"
{
    // The glass mount under a piece: dark inside, bright where its edge gathers light, so it glows softly on a black board.
    Properties
    {
        _Tint ("Tint (linear, a = body)", Vector) = (0.6, 0.75, 1, 0.5)
    }
    SubShader
    {
        // Under the beams, which run above the mounts and do not write depth.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex MeshVert
            #pragma fragment Frag
            #include "BoardCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
            CBUFFER_END

            half4 Frag(MeshOut i) : SV_Target
            {
                half3 n = normalize(i.n);
                half edge = pow(1 - saturate(dot(n, i.v)), 3);
                half side = saturate(1 - n.y);
                float2 out2 = (i.ws.xz - UNITY_MATRIX_M._m03_m23) * 2.3; // about 1 at the rim
                half rim = saturate(dot(out2, out2));

                half3 body = _Tint.rgb * (0.035h + 0.075h * rim * rim + 0.42h * side + 0.3h * edge) * (0.4h + KeyLight(n) * 2.2h);
                body += _Tint.rgb * BoardLight(i.ws.xz - n.xz * 0.38).rgb * 0.30h;
                half3 c = body + StudioEnv(reflect(-i.v, n)) * (0.05h + 0.6h * edge) + BoardWave(i.ws) * 0.5h;
                return half4(c, saturate(_Tint.a + 0.45h * edge));
            }
            ENDHLSL
        }
    }
}
