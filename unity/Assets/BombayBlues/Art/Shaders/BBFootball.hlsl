// Shared by GFC's shaders: the light the Pulse throws on everything round it.
#ifndef BB_FOOTBALL
#define BB_FOOTBALL
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float _PulseTime;
half _BBEnvDim;
float4 _PulseLights[4];   // world place, reach in metres
half4 _PulseColors[4];    // colour, strength
TEXTURE2D(_Silk); SAMPLER(sampler_Silk);   // threads, smoke, sparks: one tiling picture for every light effect

half3 PulseLight(float3 at, half3 n, half wrap)
{
    half3 sum = 0;
    for (int i = 0; i < 4; i++)
    {
        float3 to = _PulseLights[i].xyz - at;
        float r = length(to);
        half fall = saturate(1.0 - r / max(_PulseLights[i].w, 0.01));
        sum += _PulseColors[i].rgb * (_PulseColors[i].a * fall * fall * saturate(dot(n, to / max(r, 0.01)) * (1.0 - wrap) + wrap));
    }
    return sum;
}
// From thin smoke to white-hot threads. deep: the light's colour.
half4 Silk(half threads, half smoke, half3 deep)
{
    half hot = threads * threads;
    half3 color = deep * deep * smoke * 0.55 + deep * (smoke * 0.45 + threads * 0.9) + lerp(deep, 1, 0.85) * hot * hot * 1.5;
    return half4(color, saturate(smoke * 0.55 + hot * 0.4));
}
float4 _PulseRings[3];
half _Rain, _Snow;        // how much of each is falling
half _Neon;               // 1 in the city, 0 on the grass
half Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 4375.5453); }
half Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
}
// Drops landing: rings that open and die, one in each patch of floor at its own time. Returns how it tilts the water.
float2 Drops(float2 p)
{
    float2 id = floor(p), f = frac(p) - 0.5;
    float t = _PulseTime * 1.3 + Hash(id) * 7.0;
    float2 at = (float2(Hash(id + floor(t)), Hash(id + floor(t) + 4.0)) - 0.5) * 0.5;
    float r = length(f - at), age = frac(t);
    return (f - at) / max(r, 0.01) * sin((r - age * 0.4) * 60.0) * saturate(1.0 - abs(r - age * 0.4) * 14.0) * (1.0 - age);
}
half3 Rings(half3 color, float2 p, half3 deep)
{
    // The Pulse running through the grass: silk drawn outwards from the player, two copies fading into each
    // other so it never jumps, and a front that races away.
    for (int r = 0; r < 3; r++)
    {
        float4 ring = _PulseRings[r];
        if (ring.w > 0.001)
        {
            float2 d = p - ring.xy;
            float away = length(d);
            if (away < ring.z * 1.35)
            {
                float2 out_ = d / max(away, 0.05);
                float2 swirl = d + float2(-d.y, d.x) * 0.35 * exp(-away * 0.3);
                half t0 = frac(_PulseTime * 0.55), t1 = frac(t0 + 0.5);
                half2 s0 = SAMPLE_TEXTURE2D(_Silk, sampler_Silk, swirl * 0.13 - out_ * t0 * 0.24).rg;
                half2 s1 = SAMPLE_TEXTURE2D(_Silk, sampler_Silk, swirl * 0.13 + 0.43 - out_ * t1 * 0.24).rg;
                half2 s = lerp(s0, s1, abs(t0 * 2.0 - 1.0));
                half reach = saturate(1.0 - away / ring.z), front = saturate(1.0 - abs(away - ring.z) / (0.12 + ring.z * 0.09));
                half4 light = Silk(saturate(s.x * 1.6) * (0.35 + reach), s.y * (0.25 + 0.9 * reach), deep);
                half much = ring.w * saturate(reach * 2.2) ;
                color = color * (1.0 - light.a * much * 0.55) + light.rgb * much * 1.35;
                color += (deep * front + front * front * front * 0.8) * ring.w * (0.4 + s.y) * 1.3;
            }
        }
    }
    return color;
}
#endif
