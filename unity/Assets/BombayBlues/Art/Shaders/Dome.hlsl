// What the Dome's screen, hall and beams share. DomeShow sets these every frame.
#ifndef BB_DOME
#define BB_DOME
float4 _DomeScene;    // the scene on now, the one coming in, how far in it is, seconds into the show
float4 _DomeBeat;     // bass, middle, treble (0..1, smoothed), and a slow pulse
float4 _DomeWindow;   // the open part of the screen: half width, half height (radians), how high, softness
float4 _DomeLight;    // the colour the screen throws into the hall
float4 _DomeTouch;    // where you point (from the sweet spot), and how strongly
float4 _DomeTouched;  // x: seconds since the last pinch
float4 _DomePinch;    // where the last pinch was
float _DomeLevel;     // the whole screen's brightness
float4 _DomeShine;    // how strong beams, lanterns, lasers and sparks are
float4 _DomeBurst;    // seconds since the last burst, how strong, from: 0 the screen ahead, 1 the last pinch
float _BBEnvDim;
static const float3 k_Sweet = float3(0, 13, -13);
static const float3 k_Middle = float3(0, 6, 0);
TEXTURE2D(_Detail);
SAMPLER(sampler_Detail);
// The screen as it is now, small and unrolled (DomeShow draws it every frame): what lights the hall.
TEXTURE2D(_DomeMap);
SAMPLER(sampler_DomeMap);
half3 DomeSeen(float3 way, float lod)
{
    float2 uv = float2(atan2(way.x, way.z) / 6.28318 + 0.5, asin(clamp(way.y, -0.999, 0.999)) / 3.14159 + 0.5);
    return SAMPLE_TEXTURE2D_LOD(_DomeMap, sampler_DomeMap, uv, lod).rgb;
}
float DomeHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
#endif
