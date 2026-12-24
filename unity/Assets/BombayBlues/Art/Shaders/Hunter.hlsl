// The light everything in Hunter Inbound shares. A map's lamps are worked out once into a small box of light
// (_HunterLight), so walls, monkeys and thrown chairs all stand in the same room.
#ifndef BB_HUNTER
#define BB_HUNTER
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4x4 _HunterFrom;            // world to map
TEXTURE3D(_HunterLight); SAMPLER(sampler_HunterLight);
float4 _HunterLightLow, _HunterLightSize; // the box's corner; 1 / its size, w = 1 when there is one
float4 _HunterSun;               // the direction light mostly comes from, w = how much
half4 _HunterHaze;               // colour, and how thick per metre
float4 _HunterPing;              // see-through: where it started, w = how far it has run (m); 0 = off
float _HunterGlass;              // how see-through things are inside it, 0..1
float _BBEnvDim;

float3 HunterPlace(float3 world) { return mul(_HunterFrom, float4(world, 1)).xyz; }
half3 HunterLight(float3 at, half3 n)
{
    half3 open = lerp(half3(0.13, 0.115, 0.10), half3(0.34, 0.37, 0.42), n.y * 0.5 + 0.5) + half3(1.0, 0.92, 0.76) * saturate(dot(n, _HunterSun.xyz)) * _HunterSun.w;
    // A step out along the surface's own way sees the light on that side of it.
    float3 u = (at + n * 0.38 - _HunterLightLow.xyz) * _HunterLightSize.xyz;
    half3 room = SAMPLE_TEXTURE3D_LOD(_HunterLight, sampler_HunterLight, u, 0).rgb * (0.82 + 0.18 * n.y);
    return lerp(open, room, _HunterLightSize.w);
}
// 1 inside the ring that ran out, with a bright edge at its front.
half2 HunterSeen(float3 at)
{
    float far = _HunterPing.w - distance(at, _HunterPing.xyz);
    return half2(saturate(far * 2.0), exp(-far * far * 1.4) * step(0.01, _HunterPing.w)) * _HunterGlass;
}
half4 HunterFinish(half3 color, float range)
{
    color = lerp(color, _HunterHaze.rgb, 1.0 - exp(-range * _HunterHaze.a));
    color = color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14);
    return half4(saturate(color) * (1.0 - _BBEnvDim), 1);
}
#endif
