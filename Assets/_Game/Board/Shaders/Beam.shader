Shader "PrismPulse/Beam"
{
    // One quad per run of light. The front, the fade and the flow are all functions of time,
    // so the mesh changes only when the light does.
    Properties
    {
        _Core ("Core width", Float) = 0.030
        _Halo ("Halo width", Float) = 0.085
        _CoreGain ("Core brightness", Float) = 2.2
        _HaloGain ("Halo brightness", Float) = 0.55
        _Speed ("Cells per second", Float) = 25
    }
    HLSLINCLUDE
    #include "BoardCommon.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float _Core, _Halo, _CoreGain, _HaloGain, _Speed;
    CBUFFER_END
    struct In
    {
        float3 p : POSITION;
        float4 a : TEXCOORD0; // corner along 0/1, corner across -1/1, length, flags (1 leaves the board, 2 is eaten by its successor)
        float4 b : TEXCOORD1; // direction xz, start, end
        half4 color : COLOR;  // linear, a = strength
    };
    struct Out
    {
        float4 positionCS : SV_POSITION;
        float4 a : TEXCOORD0; // along, across, front, tail
        float4 b : TEXCOORD1; // length, leaves, fade, unused
        half4 color : COLOR;
    };
    Out Build(In i, float halfWidth, out float3 ws)
    {
        Out o;
        float len = i.a.z;
        float along = lerp(-halfWidth, len + halfWidth, i.a.x);
        float across = i.a.y * halfWidth;
        ws = i.p + float3(i.b.x, 0, i.b.y) * along + float3(-i.b.y, 0, i.b.x) * across;
        float front = min(len, (_BoardTime - i.b.z) * _Speed);
        bool eaten = i.a.w > 1.5;
        float tail = eaten ? max(0, (_BoardTime - i.b.w) * _Speed) : 0;
        float fade = eaten ? 1 : saturate(1 - (_BoardTime - i.b.w) / 0.12);
        if (front <= 0 || fade <= 0 || tail >= len) ws = i.p;
        o.a = float4(along, across, front, tail);
        o.b = float4(len, fmod(i.a.w + 0.25, 2) > 1 ? 1 : 0, fade, 0);
        o.color = i.color;
        o.positionCS = 0;
        return o;
    }
    float Distance(Out i)
    {
        float d = max(max(i.a.w - i.a.x, i.a.x - i.a.z), 0);
        return sqrt(d * d + i.a.y * i.a.y);
    }
    half Life(Out i)
    {
        half gone = i.b.y > 0.5 ? 1 - smoothstep(i.b.x - 0.95, i.b.x - 0.05, i.a.x) : 1;
        return gone * i.b.z * i.color.a;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Out Vert(In i)
            {
                float3 ws;
                Out o = Build(i, 0.30, ws);
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float d = Distance(i);
                float flow = sin((i.a.x - _BoardTime * 2.2) * 5.2) * 0.5 + 0.5;
                half energy = 1 + _BoardFlow * (flow * flow * 0.35 - 0.12);
                half core = 1 - smoothstep(_Core * 0.55, _Core * 1.35, d);
                half halo = exp(-d * d / (_Halo * _Halo)) + 0.22h * saturate(1 - d / 0.30) * saturate(1 - d / 0.30);
                half tip = exp(-abs(i.a.x - i.a.z) * 7) * step(i.a.z, i.b.x - 0.01);
                // The core keeps its hue: a blue beam must not turn cyan just because it is bright.
                half3 hot = i.color.rgb * i.color.rgb * 0.45h + i.color.rgb * 0.55h + 0.035h;
                half3 c = hot * core * _CoreGain * energy + i.color.rgb * halo * _HaloGain * energy;
                c += hot * tip * (core + halo * 0.6h) * 1.5h;
                return half4(c * Life(i), 0);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="BoardPool" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Out Vert(In i)
            {
                float3 ws;
                Out o = Build(i, 0.85, ws);
                float2 cs = (ws.xz - _BoardLightRect.xy) * _BoardLightRect.zw * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                cs.y = -cs.y;
                #endif
                o.positionCS = float4(cs, 0.5, 1);
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float d = Distance(i);
                half pool = exp(-d * d * 14) * 0.75h + 0.25h * exp(-d * d * 5) * saturate(1 - d / 0.85);
                return half4(i.color.rgb * pool * Life(i), 0);
            }
            ENDHLSL
        }
    }
}
