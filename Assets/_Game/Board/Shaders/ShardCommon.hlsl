#ifndef PRISM_SHARD_COMMON
#define PRISM_SHARD_COMMON
#include "BoardCommon.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _Color;
    float _Lit;
CBUFFER_END

struct Out { float4 positionCS : SV_POSITION; half3 n : TEXCOORD0; half3 v : TEXCOORD1; };

// Lit in view space, because the sculpture stands in front of the camera wherever that points.
Out ShardVert(MeshIn i)
{
    Out o;
    float3 vs = TransformWorldToView(TransformObjectToWorld(i.positionOS.xyz));
    o.positionCS = TransformWViewToHClip(vs);
    o.n = TransformWorldToViewDir(TransformObjectToWorldNormal(i.normalOS));
    o.v = -normalize(vs);
    return o;
}

half3 ShardEnv(half3 r)
{
    return lerp(_EnvLow.rgb, _EnvHigh.rgb, saturate(r.y * 0.6h + 0.4h))
        + _EnvBox.rgb * smoothstep(0.82h, 0.97h, dot(r, half3(-0.48h, 0.68h, 0.55h)));
}
#endif
