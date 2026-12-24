// What everything in Drone Racer shares. The world moves past a still camera, so light, haze and patterns
// are worked out in the course's own space (street and sea at y = 0), reached through _RaceFrom.
#ifndef BB_RACE
#define BB_RACE
float4x4 _RaceFrom, _RaceTo;   // world to course, course to world
float4 _RaceVelocity;          // the drone's, in course space (m/s)
float _RaceTime, _RaceNext, _RaceRain, _BBEnvDim;
TEXTURE2D(_Detail);
SAMPLER(sampler_Detail);

float4 _RaceBlur;    // how far the drone moves while the shutter is open (m, course space)
float4 _RaceSwing;   // and how far it turns (radians about each axis)
float _RaceAir;      // 0 a clear day, 1 high thin cloud
SAMPLER(sampler_linear_repeat_aniso8);

// Motion blur without a second pass: how far this surface slides under this pixel while the shutter is open.
// Straight ahead that is nothing and at the edges a lot, so near things streak outward and the horizon
// stays sharp, as in a real drone's camera. Patterns widen their edges by it; textures are read along it.
float3 RaceSlide(float3 p, float3 n, float3 eye)
{
    float3 ray = p - eye;
    float3 m = _RaceBlur.xyz + cross(_RaceSwing.xyz, ray);
    float facing = dot(ray, n);
    facing = abs(facing) < 0.05 ? (facing < 0.0 ? -0.05 : 0.05) : facing;
    float3 slide = m - ray * (dot(m, n) / facing);
    float size = length(slide);
    return slide * (min(size, 3.0) / max(size, 1e-4));
}

half4 RaceTexture(float2 uv, float2 streak)
{
    float2 a = ddx(uv), b = ddy(uv);
    float2 longer = dot(a, a) > dot(b, b) ? a : b, shorter = dot(a, a) > dot(b, b) ? b : a;
    if (dot(streak, streak) > dot(longer, longer))
    {
        shorter = normalize(float2(-streak.y, streak.x)) * max(length(shorter), length(streak) / 8.0);
        longer = streak;
    }
    return SAMPLE_TEXTURE2D_GRAD(_Detail, sampler_linear_repeat_aniso8, uv, longer, shorter);
}

float3 RacePlace(float3 world) { return mul(_RaceFrom, float4(world, 1)).xyz; }
float3 RaceEye() { return RacePlace(GetCameraPositionWS()); }
float RaceHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

// Kite Day (BB_RACE_DAY): a clear morning, with the sun's shadows drawn once into _RaceSunMap by
// DroneRacer: for each spot seen from the sun, how near the first surface is.
static const float3 k_Sun = float3(0.5071, 0.6086, -0.6102);
static const float3 k_SunMiddle = float3(22, 0, 90);
static const float k_SunReach = 430.0;
TEXTURE2D(_RaceSunMap);
SAMPLER(sampler_RaceSunMap);

float3 RaceSunSpace(float3 p)
{
    float3 right = normalize(cross(float3(0, 1, 0), k_Sun));
    float3 q = p - k_SunMiddle;
    return float3(dot(q, right) / k_SunReach, dot(q, cross(k_Sun, right)) / k_SunReach, dot(q, k_Sun));
}

half RaceSunlit(float3 p, float3 n)
{
    float3 s = RaceSunSpace(p + n * 0.35);
    float first = SAMPLE_TEXTURE2D_LOD(_RaceSunMap, sampler_RaceSunMap, s.xy * 0.5 + 0.5, 0).r;
    return max(abs(s.x), abs(s.y)) > 0.99 ? 1.0 : 1.0 - saturate((first - s.z - 0.30) * 1.8);
}

half3 RaceDaySky(float3 d)
{
    float up = saturate(d.y);
    half3 color = lerp(half3(0.62, 0.66, 0.66), half3(0.11, 0.31, 0.68), 1.0 - exp(-up * 4.2));
    float sun = saturate(dot(d, k_Sun));
    color = lerp(color, lerp(half3(0.66, 0.64, 0.60), half3(0.36, 0.44, 0.54), saturate(up * 1.6)), _RaceAir * 0.75);
    return color + half3(0.42, 0.30, 0.16) * pow(sun, 7.0) * 0.55;
}

// A city night under low monsoon cloud: lit from beneath, open and darker over the sea to the south.
half3 RaceSky(float3 d)
{
#ifdef BB_RACE_DAY
    return RaceDaySky(d);
#else
    float up = saturate(d.y);
    half city = 0.62 + 0.38 * d.z;
    half3 low = lerp(half3(0.012, 0.032, 0.058), half3(0.092, 0.030, 0.078), city);
    half3 mid = lerp(half3(0.006, 0.013, 0.030), half3(0.024, 0.014, 0.040), city);
    return lerp(lerp(low, mid, smoothstep(0.0, 0.28, up)), half3(0.004, 0.006, 0.015), smoothstep(0.2, 0.9, up));
#endif
}

half3 RaceHaze(half3 color, float3 p, float3 eye)
{
    float3 ray = p - eye;
    float range = length(ray);
    float3 d = ray / max(range, 0.01);
#ifdef BB_RACE_DAY
    float haze = 1.0 - exp(-range * 0.0013);
#else
    float haze = 1.0 - exp(-range * 0.0030);
#endif
    return lerp(color, RaceSky(float3(d.x, abs(d.y), d.z)), haze * 0.94) * (1.0 - _BBEnvDim);
}
#endif
