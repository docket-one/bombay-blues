// The light, air and sky every Escape shares, so ground, leaves, rock and water always agree. Set once by
// EscapeLight. No real-time lights: one sun or moon, sky light from above and ground light from below, a
// fire if there is one, and haze that takes distant things into the sky behind them.
#ifndef BB_NATURE
#define BB_NATURE

float _EscapeTime;
float _BBEnvDim;
float4 _NatSun;        // direction to it, disc radius (radians; 0 for none)
half4 _NatSunColor;
half4 _NatZenith, _NatHorizon, _NatGlow, _NatBounce;
float4 _NatAir;        // haze per metre, haze per metre of height, stars and Milky Way 0..1, cloud 0..1
float4 _NatFire;       // position, reach (0 for none)
half4 _NatFireColor;
float4 _NatFog;        // a sea of mist: its top, how softly it begins, how far off it starts, 0..1
half4 _NatFogColor;
TEXTURE2D(_NatDetail); // slope RG, foam B, grain A (NatureKit)
SAMPLER(sampler_NatDetail);

half4 NatDetail(float2 uv) { return SAMPLE_TEXTURE2D(_NatDetail, sampler_NatDetail, uv); }

// The sky without its disc, stars or clouds: what the haze fades to and what water mirrors.
half3 NatSkyBase(float3 d)
{
    float up = saturate(d.y);
    half3 sky = lerp(_NatHorizon.rgb, _NatZenith.rgb, 1.0 - exp(-up * 4.2));
    float toward = saturate(dot(d, _NatSun.xyz));
    return sky + _NatGlow.rgb * (0.30 * pow(toward, 5.0) + 0.75 * pow(toward, 48.0)) * exp(-up * 1.5);
}

float NatFlicker() { return 0.82 + 0.10 * sin(_EscapeTime * 9.1) + 0.08 * sin(_EscapeTime * 15.7 + 1.3); }

half3 NatLight(float3 normal, float3 position, half shade)
{
    half3 light = lerp(_NatBounce.rgb, _NatZenith.rgb * 0.6 + _NatHorizon.rgb * 0.6, normal.y * 0.5 + 0.5);
    light += _NatSunColor.rgb * saturate(dot(normal, _NatSun.xyz)) * shade;
    float3 toFire = _NatFire.xyz - position;
    float far = length(toFire);
    float fall = saturate(1.0 - far / max(_NatFire.w, 0.001));
    light += _NatFireColor.rgb * (saturate(dot(normal, toFire / max(far, 0.01)) * 0.75 + 0.25) * fall * fall * NatFlicker() / (0.35 + far * far * 0.5));
    return light;
}

half3 NatHaze(half3 color, float3 position, float3 eye)
{
    float3 ray = position - eye;
    float range = length(ray);
    float haze = 1.0 - exp(-range * _NatAir.x * exp(-max(position.y, 0.0) * _NatAir.y));
    float3 d = ray / max(range, 0.001);
    color = lerp(color, NatSkyBase(float3(d.x, max(d.y, 0.0), d.z)), haze);
    float mist = smoothstep(_NatFog.x + _NatFog.y, _NatFog.x, position.y) * saturate((range - _NatFog.z) / (_NatFog.z + 1.0)) * _NatFog.w;
    half3 lit = _NatFogColor.rgb + _NatGlow.rgb * pow(saturate(dot(d, _NatSun.xyz)), 4.0) * 0.5;
    return lerp(color, lit, mist) * (1.0 - _BBEnvDim);
}
#endif
