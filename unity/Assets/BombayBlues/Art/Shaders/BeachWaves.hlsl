// Starlit Beach's waves, shared by its water and its sand so the wet edge and the foam always agree.
// Each point knows its distance out from the foam line (offshore, metres, negative on the sand), so waves
// run square to the shore all round the bay. The clock and Period match Scripts/Experiences/BeachShore.cs.
#ifndef BB_BEACH_WAVES
#define BB_BEACH_WAVES

#define BEACH_PERIOD 8.0
#define BEACH_LENGTH 9.0
#define BEACH_RUNUP 0.85

// Include Nature.hlsl first: it has the clock.
float _EscapeSwell;

// This point's place in the wave: whole part counts waves, fraction 0 as one arrives. Bent along the shore
// so a wave never lands everywhere at once.
float BeachBeat(float2 ground)
{
    float lag = 0.55 * sin(ground.x * 0.55 + 1.0) + 0.45 * sin(ground.y * 0.7 + ground.x * 0.3);
    return (_EscapeTime + lag) / BEACH_PERIOD;
}

// How far up the sand the water has run, in metres.
float BeachRunup(float2 ground, float beat, float reach)
{
    float s = frac(beat) * BEACH_PERIOD;
    float up = 1.0 - saturate(1.0 - s / 2.2) * saturate(1.0 - s / 2.2);
    float down = 1.0 - smoothstep(2.0, BEACH_PERIOD - 0.6, s);
    float each = 0.72 + 0.28 * sin(floor(beat) * 2.4);
    float lobes = 0.86 + 0.09 * sin(ground.x * 3.1 + floor(beat)) + 0.05 * sin(ground.y * 5.3 + ground.x * 4.1);
    return BEACH_RUNUP * up * down * each * lobes * reach * lerp(0.6, 1.0, _EscapeSwell);
}

// Metres to the nearest crest: negative in front of it (toward the shore), positive behind.
float BeachCrest(float offshore, float beat)
{
    float u = frac(offshore / BEACH_LENGTH + beat);
    return (u < 0.5 ? u : u - 1.0) * BEACH_LENGTH;
}

// A crest's height: it rises over the shallows and is gone by the sand.
float BeachHeight(float offshore, float crest)
{
    float grows = 0.035 + 0.17 * exp(-pow(max(offshore - 3.6, 0.0) / 3.2, 2.0));
    float width = crest < 0.0 ? 0.42 : 1.1;
    return grows * smoothstep(0.1, 2.6, offshore) * _EscapeSwell * exp(-crest * crest / (width * width));
}
#endif
