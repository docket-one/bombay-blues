// The water everything in Abyss shares. World y is height above the surface, so depth is -y. What the water does to
// light (red goes first), the sun's shafts, the lamp and its glow in the murk are all worked out inside each thing's own
// shading: nothing see-through is laid over the view.
#ifndef BB_ABYSS
#define BB_ABYSS
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_AbyssDetail); SAMPLER(sampler_AbyssDetail); // RG small slopes, B a web, A grain
float4 _AbyssLampAt;   // w = how strong
float4 _AbyssLampTo;   // w = cosine of the cone's edge
float4 _AbyssGlow;     // a light of the deep: where, w = how strong
half4 _AbyssGlowColor;
float4 _AbyssWater;    // rgb = how fast each colour is lost per metre, w = how much the murk throws back
float _AbyssTime, _BBEnvDim;
TEXTURE2D(_AbyssLampDepth); SAMPLER(sampler_AbyssLampDepth);
float4x4 _AbyssLampFrom; // world to the lamp's own picture
float _AbyssShadow;      // 1 when that picture has been drawn
static const float3 k_AbyssSun = normalize(float3(0.34, 0.86, 0.38));

half4 AbyssTexture(float2 uv) { return SAMPLE_TEXTURE2D(_AbyssDetail, sampler_AbyssDetail, uv); }
half4 AbyssTextureLow(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_AbyssDetail, sampler_AbyssDetail, uv, 0); }
// Sunlight left this deep.
half3 AbyssDown(float depth) { return half3(1.0, 1.02, 0.96) * exp(-max(depth, 0.0) * float3(0.048, 0.0185, 0.0140)); }
// The water itself, looking this way from this deep.
half3 AbyssSea(float3 way, float depth)
{
    half3 down = AbyssDown(depth + 3.0);
    float up = way.y * 0.5 + 0.5;
    half3 sea = down * half3(0.045, 0.235, 0.350) * (0.10 + 1.45 * up * up * up);
    // Shafts fan out from where the sun is.
    float toward = saturate(dot(way, k_AbyssSun));
    float3 across = normalize(cross(k_AbyssSun, float3(0, 0, 1)));
    float3 along = cross(k_AbyssSun, across);
    float turn = atan2(dot(way, along), dot(way, across)) * 0.318;
    half shaft = AbyssTextureLow(float2(turn * 0.9, _AbyssTime * 0.004)).b * AbyssTextureLow(float2(turn * 2.3 + 0.3, 0.4 - _AbyssTime * 0.006)).a;
    sea += down * half3(0.42, 0.95, 0.85) * (pow(toward, 26.0) * 1.5 + pow(toward, 7.0) * 0.35 + shaft * pow(toward, 2.6) * 0.62) * exp(-depth * 0.012);
    return sea + half3(0.0006, 0.0018, 0.0030);
}
// The current moves what is loose.
float3 AbyssSway(float3 world, float much)
{
    float when = _AbyssTime * 0.7 + world.x * 0.23 + world.z * 0.17 - world.y * 0.16;
    world.xz += float2(sin(when), cos(when * 0.83 + 1.0)) * much;
    return world;
}
// 0 where something stands between here and the lamp.
half AbyssClear(float3 at, float slack)
{
    float4 c = mul(_AbyssLampFrom, float4(at, 1));
    float2 uv = c.xy / max(c.w, 0.01) * 0.5 + 0.5;
    float far = distance(at, _AbyssLampAt.xyz) - slack;
    half2 k = half2(1.0, -1.0) / 1400.0;
    half4 near = half4(SAMPLE_TEXTURE2D_LOD(_AbyssLampDepth, sampler_AbyssLampDepth, uv + k.xx, 0).r, SAMPLE_TEXTURE2D_LOD(_AbyssLampDepth, sampler_AbyssLampDepth, uv + k.xy, 0).r,
        SAMPLE_TEXTURE2D_LOD(_AbyssLampDepth, sampler_AbyssLampDepth, uv + k.yx, 0).r, SAMPLE_TEXTURE2D_LOD(_AbyssLampDepth, sampler_AbyssLampDepth, uv + k.yy, 0).r);
    return lerp(1.0, dot(step(far.xxxx, near), 0.25), _AbyssShadow * step(0.0, c.w));
}
// How much of the lamp reaches here, shadows aside.
half3 AbyssLamp(float3 at, out float3 to)
{
    float3 off = at - _AbyssLampAt.xyz;
    float far = max(length(off), 0.05);
    to = -off / far;
    float cone = smoothstep(_AbyssLampTo.w, lerp(_AbyssLampTo.w, 1.0, 0.95), dot(-to, _AbyssLampTo.xyz));
    return half3(1.0, 0.93, 0.80) * exp(-far * _AbyssWater.rgb) * (_AbyssLampAt.w * cone / (1.0 + far * far * 0.018));
}
// The lamp's and the deep light's glow in the water between the eye and a thing.
half3 AbyssMurk(float3 eye, float3 way, float far)
{
    half3 sum = 0;
    float reach = min(far, 34.0);
    [unroll] for (int i = 0; i < 6; i++)
    {
        float t = reach * (i + 0.5) / 6.0;
        float3 at = eye + way * t, to;
        sum += AbyssLamp(at, to) * exp(-t * _AbyssWater.rgb) * AbyssClear(at, 0.0);
    }
    sum *= _AbyssWater.w * reach / 6.0;
    float along = clamp(dot(_AbyssGlow.xyz - eye, way), 0.0, far);
    float3 near = eye + way * along - _AbyssGlow.xyz;
    return sum + _AbyssGlowColor.rgb * exp(-along * _AbyssWater.rgb * 0.6) * _AbyssGlow.w * 0.10 / (26.0 + dot(near, near));
}
half3 AbyssGlow(float3 at, half3 n)
{
    float3 off = _AbyssGlow.xyz - at;
    float far = length(off);
    return _AbyssGlowColor.rgb * _AbyssGlow.w * (0.35 + 0.65 * saturate(dot(off / far, n))) * exp(-far * _AbyssWater.rgb) / (30.0 + far * far) * 6.0;
}
half4 AbyssFinish(half3 color)
{
    color *= 1.25;
    color = color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14);
    return half4(saturate(color) * (1.0 - _BBEnvDim), 1);
}
half4 AbyssThrough(half3 color, float3 at, float3 eye)
{
    float far = distance(at, eye);
    float3 way = (at - eye) / max(far, 0.001);
    half3 clear = exp(-far * _AbyssWater.rgb);
    return AbyssFinish(color * clear + AbyssSea(way, -eye.y) * (1.0 - clear) + AbyssMurk(eye, way, far));
}
#endif
