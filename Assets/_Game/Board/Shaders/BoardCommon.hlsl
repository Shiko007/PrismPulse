#ifndef PRISM_BOARD_COMMON
#define PRISM_BOARD_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Written by BoardStage and BeamLayer. All colours are linear.
float _BoardTime;
float _BoardFlow;          // 1 normally, 0 with reduced motion
float4 _BoardLightRect;    // world xz minimum, 1 / size
float4 _BoardWave;         // world xz centre, radius, strength
half4 _BoardWaveColor;
half4 _EnvLow, _EnvHigh, _EnvBox;
TEXTURE2D(_BoardLightTex); SAMPLER(sampler_BoardLightTex);

// rgb: light on the board from the beams, a: contact shade under the pieces.
half4 BoardLight(float2 xz)
{
    float2 uv = (xz - _BoardLightRect.xy) * _BoardLightRect.zw;
    return SAMPLE_TEXTURE2D_LOD(_BoardLightTex, sampler_BoardLightTex, uv, 0);
}

half3 BoardWave(float3 ws)
{
    float d = distance(ws.xz, _BoardWave.xy) - _BoardWave.z;
    half ring = exp(-d * d * 5.0) * _BoardWave.w;
    return _BoardWaveColor.rgb * ring;
}

// A dark studio with one soft box, enough to give bevels and facets something to catch.
half3 StudioEnv(half3 r)
{
    half3 c = lerp(_EnvLow.rgb, _EnvHigh.rgb, saturate(r.y * 0.6h + 0.4h));
    half box = smoothstep(0.86h, 0.985h, dot(r, half3(-0.508h, 0.609h, 0.609h)));
    half rim = smoothstep(0.80h, 0.98h, dot(r, half3(0.80h, 0.30h, -0.52h)));
    return c + _EnvBox.rgb * (box + rim * 0.35h);
}

half3 KeyLight(half3 n)
{
    half key = saturate(dot(n, half3(-0.45h, 0.80h, 0.40h)));
    return _EnvHigh.rgb * (0.35h + 0.65h * saturate(n.y)) + _EnvBox.rgb * key * 0.55h;
}

struct MeshIn { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct MeshOut { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half3 v : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

MeshOut MeshVert(MeshIn i)
{
    MeshOut o = (MeshOut)0;
    UNITY_SETUP_INSTANCE_ID(i);
    o.ws = TransformObjectToWorld(i.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.ws);
    o.n = TransformObjectToWorldNormal(i.normalOS);
    o.v = GetWorldSpaceNormalizeViewDir(o.ws);
    return o;
}
#endif
