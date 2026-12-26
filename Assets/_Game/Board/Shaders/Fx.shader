Shader "PrismPulse/Fx"
{
    // Everything small that glows or marks: flares, rings, bursts, hints, symbols. One mesh, one draw.
    HLSLINCLUDE
    #include "BoardCommon.hlsl"
    struct In
    {
        float3 p : POSITION;
        float4 a : TEXCOORD0; // corner x, corner y, size x, size y
        float4 b : TEXCOORD1; // kind, value, turn (radians), start time
        half4 color : COLOR;
    };
    struct Out
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
        nointerpolation float4 b : TEXCOORD1; // kind, value, age, aspect
        half4 color : COLOR;
    };
    // Kinds, same numbers as FxKind in FxLayer.cs
    #define FLARE 0
    #define RING 1
    #define BURST 2
    #define HINT_RING 3
    #define TURN_ARROW 4
    #define PATH 5
    #define SYMBOL 6
    #define PIPS 7
    #define SOCKET 8
    #define CABLE 9
    #define POOL 10
    #define SHADE 11
    #define GUIDE 12
    #define PREVIEW 13

    float2 Rot(float2 p, float a) { float s, c; sincos(a, s, c); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+100" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Out Vert(In i)
            {
                Out o;
                int kind = (int)(i.b.x + 0.5);
                float age = _BoardTime - i.b.w;
                float2 corner = Rot(i.a.xy, 0) * i.a.zw;
                bool onFloor = kind == RING || kind == HINT_RING || kind == TURN_ARROW || kind == PATH || kind == SOCKET || kind == CABLE || kind == GUIDE || kind == PREVIEW;
                if (kind == POOL || kind == SHADE || age < 0 || (kind == BURST && age > 0.75)) corner = 0;
                float3 ws = i.p;
                float3 vs;
                if (onFloor)
                {
                    float2 r = Rot(corner, i.b.z);
                    vs = TransformWorldToView(ws + float3(r.x, 0, r.y));
                }
                else
                {
                    vs = TransformWorldToView(ws) + float3(corner, 0);
                    vs *= 1 - 1.2 / max(2, length(vs)); // in front of its piece, same place on screen
                }
                o.positionCS = TransformWViewToHClip(vs);
                o.uv = i.a.xy;
                o.b = float4(kind, i.b.y, age, i.a.z / max(i.a.w, 1e-4));
                o.color = i.color;
                return o;
            }

            float Box(float2 p, float2 s) { float2 d = abs(p) - s; return length(max(d, 0)) + min(max(d.x, d.y), 0); }
            float Seg(float2 p, float2 a, float2 b) { float2 q = p - a, e = b - a; return length(q - e * saturate(dot(q, e) / dot(e, e))); }
            float Tri(float2 p, float r) { p.y += r * 0.18; return max(abs(p.x) * 0.866 + p.y * 0.5, -p.y) - r * 0.52; }
            float Star(float2 p, float r)
            {
                float a = atan2(p.x, p.y), s = 6.28318 / 5;
                a = abs(a - s * floor(a / s + 0.5));
                float2 q = length(p) * float2(sin(a), cos(a));
                float2 tip = float2(0, r), dent = r * 0.45 * float2(sin(s * 0.5), cos(s * 0.5));
                float2 e = dent - tip, n = normalize(float2(-e.y, e.x));
                return dot(q - tip, n);
            }
            // 1 red triangle, 2 green disc, 3 yellow star, 4 blue square, 5 magenta diamond, 6 cyan bars, 7 white ring
            float Shape(float2 p, int c)
            {
                if (c == 1) return Tri(p, 0.72);
                if (c == 2) return length(p) - 0.50;
                if (c == 3) return Star(p, 0.72);
                if (c == 4) return Box(p, 0.44);
                if (c == 5) return (abs(p.x) * 1.25 + abs(p.y)) * 0.66 - 0.43;
                if (c == 6) return min(Box(p - float2(0, 0.27), float2(0.52, 0.15)), Box(p + float2(0, 0.27), float2(0.52, 0.15)));
                return abs(length(p) - 0.44) - 0.14;
            }
            half Cover(float d) { return saturate(0.5 - d / max(fwidth(d), 1e-4)); }

            half4 Frag(Out i) : SV_Target
            {
                int kind = (int)(i.b.x + 0.5);
                float2 p = i.uv;
                float age = i.b.z, value = i.b.y, r = length(p);
                half3 c = i.color.rgb;
                half power = i.color.a;
                if (kind == FLARE)
                {
                    half on = saturate(age * 9);
                    half glow = exp(-r * r * 9) * saturate(1 - r);
                    half2 s = exp(-abs(p.yx) * 26) * exp(-abs(p) * 4.5) * saturate(1 - abs(p));
                    half pop = 1 + 1.6h * exp(-age * 9);
                    return half4((c * glow + (c + 0.15h) * (s.x + s.y) * 0.55h) * power * on * pop, 0);
                }
                if (kind == RING)
                {
                    // Contact line on the floor: thin when wanting, wide glow when satisfied (value 0..1).
                    float d = abs(r - 0.82);
                    half line_ = 1 - smoothstep(0.035, 0.035 + fwidth(r) * 1.5, d);
                    half glow = exp(-d * d * lerp(160, 40, value)) * lerp(0.25h, 0.9h, value);
                    return half4(c * power * (line_ + glow) * saturate((1 - r) * 8), 0);
                }
                if (kind == BURST)
                {
                    float t = saturate(age / 0.75), e = 1 - (1 - t) * (1 - t) * (1 - t);
                    float ringD = r - 0.15 - 0.72 * e;
                    half ring = exp(-ringD * ringD * lerp(300, 900, t)) * lerp(1, saturate(t * 3), i.b.y);
                    float ang = atan2(p.y, p.x) * 5 / 3.14159;
                    float ray = abs(frac(ang + 0.5) - 0.5) * r * 4;
                    half rays = exp(-ray * ray * 160) * smoothstep(e * 0.45, e * 0.7, r) * (1 - smoothstep(e * 0.75, e * 0.95, r));
                    half fl = exp(-r * r * 14) * (1 - t) * 1.6h * (1 - i.b.y); // i.b.y 1: only the ring
                    half fade = (1 - t) * (1 - t) * saturate((1 - r) * 6);
                    return half4((c * ring + (c + 0.2h) * rays * 1.4h + (c + 0.3h) * fl) * fade * power, 0);
                }
                if (kind == HINT_RING)
                {
                    float beat = lerp(0.5, frac(age * 0.9), _BoardFlow);
                    float w = 0.05;
                    half ring = 1 - smoothstep(w, w + fwidth(r) * 1.5, abs(r - 0.70));
                    float d2 = r - lerp(0.70, 0.96, beat);
                    half echo = exp(-d2 * d2 * 900) * (1 - beat);
                    half glow = exp(-(r - 0.70) * (r - 0.70) * 60) * 0.35h;
                    return half4(c * power * (ring + echo * 1.2h + glow) * saturate((1 - r) * 10), 0);
                }
                if (kind == TURN_ARROW)
                {
                    // A clockwise arc of 100 degrees with a head, swinging gently in its own direction.
                    float swing = _BoardFlow * (frac(age * 0.9) * 0.9 - 0.45);
                    float2 q = Rot(p, swing + 0.2);
                    float ang = atan2(q.x, q.y);
                    float d = max(abs(r - 0.80) - 0.055, abs(ang) - 0.75);
                    float2 h = q - 0.80 * float2(sin(0.75), cos(0.75));
                    h = Rot(h, 0.75);
                    float head = max(abs(h.y) * 0.8 + h.x * 0.6 - 0.13, -h.x);
                    half a = Cover(min(d, head));
                    half fade = lerp(1, sin(frac(age * 0.9) * 3.14159), _BoardFlow);
                    return half4(c * power, 0) * a * fade;
                }
                if (kind == PATH)
                {
                    // Chevrons running from the piece to its new place. value = length in cells
                    float x = (p.x * 0.5 + 0.5) * value;
                    float s = frac(x * 3 - age * 2.4 * _BoardFlow - abs(p.y) * -0.45);
                    half band = smoothstep(0, 0.1, s) * (1 - smoothstep(0.32, 0.42, s));
                    half ends = smoothstep(0.35, 0.6, x) * (1 - smoothstep(value - 0.6, value - 0.35, x));
                    half side = 1 - smoothstep(0.8, 0.95, abs(p.y));
                    return half4(c * power * band * ends * side, 0);
                }
                if (kind == SYMBOL)
                {
                    int s = (int)(value + 0.5);
                    float d = Shape(p, s);
                    half ink = Cover(d);
                    half edge = Cover(d - 0.20);
                    return half4(ink * power, ink * power, ink * power, edge * 0.80h);
                }
                if (kind == PIPS)
                {
                    float n = value, best = 9;
                    for (int k = 0; k < (int)(n + 0.5); k++)
                        best = min(best, length(p - float2((k - (n - 1) * 0.5) * 0.52, 0)) - 0.17);
                    half ink = Cover(best);
                    half edge = Cover(best - 0.13);
                    return half4(c * power * ink, edge * 0.8h);
                }
                if (kind == SOCKET)
                {
                    // Where a held piece may go. value 1 = it would land here
                    float rr = r - 0.83 - 0.06 * cos(8 * atan2(p.y, p.x)); // the scalloped shape of a movable mount
                    float d = abs(rr);
                    half ring = exp(-d * d * lerp(900, 300, value));
                    half fill = saturate(-rr * 5) * (0.06h + 0.16h * value);
                    half beat = 1 + 0.2h * _BoardFlow * sin(age * 5);
                    return half4(c * power * (ring * lerp(0.6h, 1.4h, value) + fill) * beat, 0);
                }
                if (kind == CABLE)
                {
                    half body = 1 - smoothstep(0.55, 0.95, abs(p.y));
                    half spec = 1 - smoothstep(0.0, 0.4, abs(p.y - 0.15));
                    float run = frac(value - age * 0.9 * _BoardFlow);
                    half pulse = 0.6h + 0.8h * smoothstep(0.7, 1.0, run) ;
                    half3 lit = c * power * pulse * body;
                    return half4(half3(0.012h, 0.014h, 0.022h) * body + spec * 0.02h + lit, body * 0.9h);
                }
                if (kind == GUIDE)
                {
                    // Two bends, one on each side of a mirror that lies from bottom left to top right.
                    float d = min(abs(length(p - float2(1, -1)) - 1), abs(length(p - float2(-1, 1)) - 1));
                    half line_ = 1 - smoothstep(0.03, 0.03 + fwidth(r) * 1.5, d);
                    half glow = exp(-d * d * 90) * 0.45h;
                    half ends = saturate((1 - max(abs(p.x), abs(p.y))) * 3.5);
                    return half4(c * power * (line_ + glow) * ends * saturate(age * 4), 0);
                }
                if (kind == PREVIEW)
                {
                    // Dots that drift the way the light would run. value = length in cells
                    float x = (p.x * 0.5 + 0.5) * value;
                    float half_ = value * 0.5 / i.b.w; // half width in cells
                    float2 q = float2((frac(x * 4 - age * 0.8 * _BoardFlow) - 0.5) * 0.25, p.y * half_);
                    half dots = 1 - smoothstep(0.035, 0.05, length(q));
                    half glow = exp(-p.y * p.y * 5) * saturate(1 - abs(p.y)) * 0.35h;
                    half ends = saturate(x * 5) * saturate((value - x) * 2.5);
                    return half4(c * power * (dots + glow) * ends * saturate(age * 4), 0);
                }
                return 0;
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
                Out o;
                int kind = (int)(i.b.x + 0.5);
                float age = _BoardTime - i.b.w;
                float2 corner = (kind == POOL || kind == SHADE) && age >= 0 ? i.a.xy * i.a.zw : 0;
                float2 cs = (i.p.xz + corner - _BoardLightRect.xy) * _BoardLightRect.zw * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                cs.y = -cs.y;
                #endif
                o.positionCS = float4(cs, 0.5, 1);
                o.uv = i.a.xy;
                o.b = float4(kind, i.b.y, age, 1);
                o.color = i.color;
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float r = length(i.uv);
                if (i.b.x > POOL + 0.5)
                {
                    float2 q = max(abs(i.uv) - i.b.y, 0);
                    half s = saturate(1 - length(q) / (1 - i.b.y));
                    return half4(0, 0, 0, s * s * i.color.a);
                }
                return half4(i.color.rgb * i.color.a * exp(-r * r * 5) * saturate(1 - r) * saturate(i.b.z * 8), 0);
            }
            ENDHLSL
        }
    }
}
