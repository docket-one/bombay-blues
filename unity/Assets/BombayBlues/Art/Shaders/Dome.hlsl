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
float _BBEnvDim;
static const float3 k_Sweet = float3(0, 13, -13);
static const float3 k_Middle = float3(0, 6, 0);
TEXTURE2D(_Detail);
SAMPLER(sampler_Detail);
float DomeHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
#endif
