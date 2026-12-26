#ifndef PRISM_BACKDROP
#define PRISM_BACKDROP
// The empty stage. Needs _Top, _Bottom, _GlowA and _GlowB. uv: 0 to 1 over the screen, upright.
half3 Backdrop(float2 uv, float2 pixel)
{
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
    float noise = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
    c += (noise - 0.5) * 0.0011;
    return max(c, 0);
}
#endif
