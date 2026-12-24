#ifndef BB_IMMERSIVE_FOLLOW
#define BB_IMMERSIVE_FOLLOW

// Depth estimates arrive late: each belongs to a picture (the key) shown a fraction of a second ago. These passes
// find where everything has moved since, and carry the depth along with it. All work on 256-wide copies.
TEXTURE2D(_Now);        // the picture on screen, small, with mips
TEXTURE2D(_Key);        // the picture the depth was estimated from
TEXTURE2D(_KeyDepth);   // its depth: r, valid: b
TEXTURE2D(_Coarse);     // motion: xy where this spot was in the key, z how badly it matches, w how detailed it is there
TEXTURE2D(_Motion);
TEXTURE2D(_Before);     // the last result: depth, use
TEXTURE2D(_Words);
float4 _Follow;         // seconds since the last pass, unused, 1 to start afresh

struct FollowIn { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
struct FollowOut { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
FollowOut FollowVert(FollowIn input)
{
    FollowOut output;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.uv = input.uv;
    return output;
}

half3 Seen(TEXTURE2D(map), float2 uv, float mip) { return sqrt(SAMPLE_TEXTURE2D_LOD(map, sampler_LinearClamp, uv, mip).rgb); }

static const float2 k_Around[5] = { float2(0,0), float2(1,0), float2(-1,0), float2(0,1), float2(0,-1) };

float Match(half3 now[5], float2 uv, float2 move, float apart, float mip)
{
    float wrong = 0;
    [unroll] for (int k = 0; k < 5; k++)
        wrong += dot(abs(now[k]-Seen(_Key, uv+move+k_Around[k]*apart, mip)), .0667);
    return wrong;
}

// Widest search: an eighth of the picture's width either way, in steps of 1/64. Staying still wins a tie.
float4 CoarseMotion(FollowOut input) : SV_Target
{
    half3 now[5];
    [unroll] for (int k = 0; k < 5; k++) now[k] = Seen(_Now, input.uv+k_Around[k]/64, 2);
    float2 best = 0;
    float least = Match(now, input.uv, 0, 1.0/64, 2)-.006;
    for (int y = -2; y <= 2; y++)
        for (int x = -8; x <= 8; x++)
        {
            float2 move = float2(x, y)/64;
            float wrong = Match(now, input.uv, move, 1.0/64, 2)+.0008*length(float2(x, y));
            if (wrong < least) { least = wrong; best = move; }
        }
    return float4(best, least, 1);
}

// Takes the best of its neighbours' answers, then tunes it. This is what keeps outlines sharp.
float4 FineMotion(FollowOut input) : SV_Target
{
    half3 now[5];
    [unroll] for (int k = 0; k < 5; k++) now[k] = Seen(_Now, input.uv+k_Around[k]/128, 1);
    float2 best = 0;
    float least = Match(now, input.uv, 0, 1.0/128, 1)-.006;
    for (int i = 0; i < 9; i++)
    {
        float2 move = SAMPLE_TEXTURE2D_LOD(_Coarse, sampler_PointClamp, input.uv+float2(i%3-1, i/3-1)/64, 0).xy;
        float wrong = Match(now, input.uv, move, 1.0/128, 1);
        if (wrong < least) { least = wrong; best = move; }
    }
    [unroll] for (float size = 1.0/128; size > .003; size *= .5)
    {
        float2 from = best;
        for (int j = 1; j < 5; j++)
        {
            float2 move = from+k_Around[j]*size;
            float wrong = Match(now, input.uv, move, 1.0/128, 1)+.0004;
            if (wrong < least) { least = wrong; best = move; }
        }
    }
    // How much this picture differs from itself a little way off: what a poor match has to be judged against.
    float detail = 0;
    [unroll] for (int n = 1; n < 5; n++) detail += dot(abs(now[0]-Seen(_Now, input.uv+k_Around[n]*6/128, 1)), .0833);
    return float4(best, least+.006, detail);
}

// Subtitles: near-white strokes packed against near-black, in the lower third.
float4 FindWords(FollowOut input) : SV_Target
{
    if (input.uv.y > .34) return 0;
    float white = 0, black = 0;
    for (int i = 0; i < 36; i++)
    {
        half3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, input.uv+(float2(i%6, i/6)-2.5)/6/64, 0).rgb;
        white += step(.6, min(c.r, min(c.g, c.b)));
        black += step(max(c.r, max(c.g, c.b)), .02);
    }
    return step(2.5, white)*step(2.5, black);
}

// 1 when the whole picture has nothing to do with the key: a cut. Following a pan leaves far less mismatch.
float Lost()
{
    float2 all = SAMPLE_TEXTURE2D_LOD(_Motion, sampler_PointClamp, float2(.5,.5), 7).zw;
    return smoothstep(.32, .42, all.x/(all.y+.01));
}

// A new key's depth, steadied by what the last key said about the same things unless the shot changed.
float4 Settle(FollowOut input) : SV_Target
{
    float4 match = SAMPLE_TEXTURE2D_LOD(_Motion, sampler_PointClamp, input.uv, 0);
    float lost = Lost();
    float4 fresh = SAMPLE_TEXTURE2D_LOD(_KeyDepth, sampler_PointClamp, input.uv, 0);
    float old = SAMPLE_TEXTURE2D_LOD(_Before, sampler_LinearClamp, input.uv+match.xy, 0).r;
    float keep = .6*(1-_Follow.z)*(1-lost)*step(match.z, .08)*exp(-60*(fresh.r-old)*(fresh.r-old));
    return float4(lerp(fresh.r, old, keep), 0, fresh.b, 1);
}

// The depth of the picture on screen, snapped to its own outlines.
float4 Carry(FollowOut input) : SV_Target
{
    float2 uv = input.uv;
    float lost = Lost();
    float valid = SAMPLE_TEXTURE2D_LOD(_KeyDepth, sampler_PointClamp, float2(.5,.5), 0).b;
    half3 now = Seen(_Now, uv, 0);
    // Motion is known on a coarser grid. Take whichever nearby answer fits this very spot, or limbs get stair edges.
    half3 spot[5];
    [unroll] for (int k = 0; k < 5; k++) spot[k] = Seen(_Now, uv+k_Around[k]/256, 0);
    float2 move = 0;
    float least = 9;
    for (int m = 0; m < 5; m++)
    {
        float2 candidate = SAMPLE_TEXTURE2D_LOD(_Motion, sampler_PointClamp, uv+k_Around[m]/128, 0).xy;
        float wrong = Match(spot, uv, candidate, 1.0/256, 0)+(m > 0 ? .002 : 0);
        if (wrong < least) { least = wrong; move = candidate; }
    }
    float sum = 0, weight = 0, far = 1;
    for (int y = -2; y <= 2; y++)
        for (int x = -2; x <= 2; x++)
        {
            float2 at = uv+move+float2(x, y)*1.5/256;
            float z = SAMPLE_TEXTURE2D_LOD(_KeyDepth, sampler_LinearClamp, at, 0).r;
            half3 off = now-Seen(_Key, at, 0);
            float w = exp(-160*dot(off, off)-.10*(x*x+y*y));
            sum += w*z; weight += w; far = min(far, z);
        }
    // Nothing like it nearby in the key: something has just been uncovered, so it belongs to what is behind.
    float z = (sum+.04*far)/(weight+.04);
    float use = valid*(1-lost);
    float2 before = SAMPLE_TEXTURE2D_LOD(_Before, sampler_LinearClamp, uv, 0).rg;
    float words = 0;
    for (int i = -3; i <= 3; i++)
        words += SAMPLE_TEXTURE2D_LOD(_Words, sampler_LinearClamp, uv+float2(i*1.5, 0)/64, 0).r
               + SAMPLE_TEXTURE2D_LOD(_Words, sampler_LinearClamp, uv+float2(i*1.5, 1)/64, 0).r
               + SAMPLE_TEXTURE2D_LOD(_Words, sampler_LinearClamp, uv+float2(i*1.5, -1)/64, 0).r;
    z = lerp(z, .5, smoothstep(.5, 4, words));
    // Depth leaves at once when a shot ends and returns gently.
    float last = _Follow.z > .5 ? 0 : before.g;
    return float4(z, use < last ? use : min(use, last+_Follow.x*3), 0, 1);
}
#endif
