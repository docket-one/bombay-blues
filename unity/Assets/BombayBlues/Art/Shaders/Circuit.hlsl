// What everything in Night Circuit shares. The circuit moves past a still head, so light and patterns are worked
// out in the circuit's own space (_CircuitFrom). Day, night and rain are numbers, not different scenes.
#ifndef BB_CIRCUIT
#define BB_CIRCUIT
float4x4 _CircuitFrom, _CircuitTo;   // world to circuit, circuit to world
float4 _CircuitVelocity;             // your car's (m/s, circuit space)
float4 _CircuitWay;                  // which way the track runs where you are, and w = how far round you are (m)
float _CircuitTime, _CircuitNight, _CircuitWet, _BBEnvDim;
// Each circuit's own (CircuitTrack): its grass, dry grass and gravel, what stands round the horizon (a: how high), and
// open water: which way (xz), a city's towers instead of woods (y), how much of the horizon it takes (w).
half4 _CircuitGround, _CircuitDry, _CircuitStones, _CircuitHills, _CircuitSea;
TEXTURE2D(_Detail);
SAMPLER(sampler_Detail);
SAMPLER(sampler_linear_repeat_aniso8);
static const float3 k_Sun = float3(0.800, 0.400, 0.447);
static const float k_LampEvery = 46.0, k_LampSide = 14.0, k_LampHigh = 13.0;

float3 CircuitPlace(float3 world) { return mul(_CircuitFrom, float4(world, 1)).xyz; }
float3 CircuitTurn(float3 world) { return mul((float3x3)_CircuitFrom, world); }
float3 CircuitEye() { return CircuitPlace(GetCameraPositionWS()); }
float CircuitHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
half CircuitDay() { return (1.0 - _CircuitNight) * (1.0 - _CircuitWet); }

// The sky without its clouds: what glossy things and the haze are made of.
half3 CircuitSky(float3 d)
{
    float up = saturate(d.y);
    half3 day = lerp(half3(0.60, 0.72, 0.84), half3(0.085, 0.235, 0.62), 1.0 - exp(-up * 3.4));
    day += half3(0.50, 0.36, 0.18) * pow(saturate(dot(d, k_Sun)), 9.0) * 0.6;
    half3 rain = lerp(half3(0.40, 0.44, 0.48), half3(0.20, 0.23, 0.27), saturate(up * 1.5));
    half3 night = lerp(half3(0.055, 0.050, 0.075), half3(0.006, 0.009, 0.024), 1.0 - exp(-up * 5.0));
    return lerp(lerp(day, rain, _CircuitWet), night, _CircuitNight);
}

// Light on a surface. sun: how much of it gets through; lamp: how near the floodlights it is.
half3 CircuitLight(float3 n, half sun, half lamp)
{
    half3 day = half3(3.05, 2.32, 1.46) * saturate(dot(n, k_Sun) * 0.9 + 0.1) * sun + lerp(half3(0.15, 0.16, 0.12), half3(0.34, 0.44, 0.62), n.y * 0.5 + 0.5) * (0.62 + 0.45 * sun);
    half3 rain = lerp(half3(0.16, 0.17, 0.17), half3(0.50, 0.55, 0.61), n.y * 0.5 + 0.5) * (0.7 + 0.3 * sun);
    half3 night = half3(1.40, 1.30, 1.14) * lamp * (0.35 + 0.65 * saturate(n.y * 0.75 + 0.25)) + half3(0.018, 0.022, 0.040);
    return lerp(lerp(day, rain, _CircuitWet), night, _CircuitNight);
}

// The floodlights' pools on the ground: along the track and across it (m).
half CircuitPool(float along, float across)
{
    float s = (frac(along / k_LampEvery) - 0.5) * k_LampEvery;
    float2 q = float2(s / 15.0, (across - k_LampSide * 0.30) / 13.0);
    return 0.07 + 1.30 * exp(-dot(q, q));
}

// What a glossy thing sees: sky, the dark line of trees, the ground, and at night the lamps going by.
half3 CircuitMirror(float3 d, half rough)
{
    half3 sky = CircuitSky(float3(d.x, max(d.y, 0.0), d.z));
    half3 trees = lerp(lerp(_CircuitHills.rgb * 0.66, half3(0.085, 0.105, 0.095), _CircuitWet), half3(0.010, 0.012, 0.018), _CircuitNight);
    half3 ground = lerp(lerp(half3(0.17, 0.17, 0.17), half3(0.10, 0.11, 0.12), _CircuitWet), half3(0.075, 0.072, 0.070), _CircuitNight);
    float edge = 0.02 + rough * 0.35;
    float line1 = 0.10 + 0.05 * sin(atan2(d.x, d.z) * 9.0 + _CircuitWay.w * 0.05);
    half3 color = lerp(trees, sky, smoothstep(line1 - edge, line1 + edge, d.y));
    color = lerp(ground, color, smoothstep(-edge, edge, d.y));
    // Lamps on both sides, each a bright spot that runs back over the bodywork.
    float3 way = _CircuitWay.xyz;
    float2 q = float2(dot(d, way), dot(d, float3(way.z, 0, -way.x))) * k_LampHigh / max(d.y, 0.03);
    float2 off = float2((frac((q.x + _CircuitWay.w) / k_LampEvery) - 0.5) * k_LampEvery, abs(q.y) - k_LampSide * 0.8);
    float size = 1.2 + rough * 9.0;
    half lamp = exp(-dot(off, off) / (size * size)) * smoothstep(0.03, 0.10, d.y) / (1.0 + rough * 7.0);
    return color + half3(1.0, 0.95, 0.86) * lamp * 5.0 * _CircuitNight;
}

half3 CircuitFinish(half3 color, float3 p, float3 eye)
{
    float3 ray = p - eye;
    float range = length(ray);
    float3 d = ray / max(range, 0.01);
    float thick = lerp(lerp(0.00085, 0.0042, _CircuitWet), 0.0013, _CircuitNight);
    color = lerp(color, CircuitSky(float3(d.x, abs(d.y) * 0.5, d.z)), (1.0 - exp(-range * thick)) * 0.92);
    color *= lerp(0.80, 1.05, _CircuitNight);
    // A film's curve: bright things roll off instead of cutting out.
    color = saturate(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14));
    return color * (1.0 - _BBEnvDim);
}

// A texture read along the way it slides while a camera's shutter is open: the road streaks past, the distance stays sharp.
half4 CircuitTexture(float2 uv, float2 streak)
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
#endif
