#ifndef BB_IMMERSIVE
#define BB_IMMERSIVE

// Where one eye looks in a flat picture that has been given estimated depth (_StereoDepth: depth, how much of it
// to use). BBScreen draws with it and ImmersiveEdges measures it, so the test always checks the code that ships.
float2 ImmersiveUV(float2 st, float shift)
{
    float border = smoothstep(0, .025, min(st.x, 1.0-st.x));
    float2 guide = SAMPLE_TEXTURE2D_LOD(_StereoDepth, sampler_StereoDepth, st, 0).rg;
    float push = shift*border*guide.g;
    // Once more from where it lands, so a near edge carries its own depth with it.
    float z = SAMPLE_TEXTURE2D_LOD(_StereoDepth, sampler_StereoDepth, st+float2(push*(guide.r-.5), 0), 0).r;
    return st+float2(push*(z-.5), 0);
}
#endif
