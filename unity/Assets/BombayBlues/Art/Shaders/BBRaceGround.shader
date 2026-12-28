// The wet street, and the sea past the shore (z < _Shore), laid over the city drawn upside down beneath
// it: where this is thin, the city shows through as its reflection. Lanes follow the city's 37 m blocks.
Shader "BombayBlues/Race Ground"
{
    Properties { [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {}  _Shore ("Sea begins (z)", Float) = -150  _Wild ("Overgrown, not paved", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ BB_RACE_DAY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Race.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Shore;
                float _Wild;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.p = RacePlace(world);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = RaceEye();
                float3 view = normalize(eye - i.p);
                float grazing = pow(1.0 - saturate(view.y), 3.0);
                float2 q = i.p.xz;
                float2 run = RaceSlide(i.p, float3(0, 1, 0), eye).xz;
                half4 g = RaceTexture(q * 0.043, run * 0.043);
                half4 fine = RaceTexture(q * 0.31, run * 0.31);
                half3 color;
                half solid;
                if (q.y < _Shore)
                {
                    // Sea: slow swell breaking the reflections into streaks, bright where it tips.
                    half4 a = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * float2(0.021, 0.055) + _RaceTime * float2(0.006, 0.013));
                    half4 b = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * float2(0.063, 0.131) - _RaceTime * float2(0.011, 0.009));
                    float slope = (a.r + b.g) - 1.0;
                    color = half3(0.004, 0.011, 0.020) + RaceSky(float3(-view.x, view.y, -view.z)) * (0.35 + slope);
                    solid = saturate(0.80 - 0.30 * grazing + slope * 1.1);
                    float wall = smoothstep(_Shore - 1.6, _Shore - 0.4, q.y);
                    color = lerp(color, half3(0.022, 0.022, 0.030), wall);
                    solid = max(solid, wall);
                }
                else
                {
                    // Distance from the nearest street's middle, along and across.
                    float2 m = float2(q.x, q.y - 4.5);
                    float2 off = abs(frac(m / 37.0 + 0.5) - 0.5) * 37.0;
                    float2 wide = fwidth(q) + 0.02;
                    float road = min(off.x, off.y);
                    half tar = 1.0 - smoothstep(6.4, 6.4 + wide.x + wide.y, road);
                    float along = off.x < off.y ? q.y : q.x;
                    half dash = (1.0 - smoothstep(0.10, 0.10 + wide.x + wide.y, road)) * step(frac(along / 7.0), 0.5) * step(8.0, max(off.x, off.y));
                    half kerb = smoothstep(6.3, 6.4, road) * (1.0 - smoothstep(6.6, 6.7 + wide.x, road));
                    half puddle = smoothstep(0.42, 0.62, g.b * 0.6 + g.a * 0.5);
                    half3 stone = lerp(half3(0.030, 0.028, 0.036), half3(0.010, 0.010, 0.015), tar) * (0.6 + 0.8 * fine.a);
                    color = stone + dash * half3(0.20, 0.17, 0.09) + kerb * 0.03;
                    // Rain rings, only where they can be seen.
                    float2 cell = floor(q * 1.6), f = frac(q * 1.6) - 0.5;
                    float beat = frac(_RaceTime * 1.7 + RaceHash(cell));
                    half ring = (1.0 - smoothstep(0.0, 0.05, abs(length(f) - beat * 0.42))) * (1.0 - beat) * saturate(1.0 - distance(eye, i.p) / 26.0);
                    solid = saturate(lerp(0.94, 0.80, tar) - 0.42 * puddle * tar - 0.30 * grazing + (fine.r - 0.5) * 0.45);
                    color += ring * 0.10 * _RaceRain;
                    solid = max(solid, dash);
                }
#ifdef BB_RACE_DAY
                {
                    half3 lit = half3(0, 0, 0);
                    half shade = RaceSunlit(i.p, float3(0, 1, 0));
                    if (q.y < _Shore)
                    {
                        half4 a = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * float2(0.021, 0.055) + _RaceTime * float2(0.006, 0.013));
                        half4 b = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * float2(0.093, 0.171) - _RaceTime * float2(0.021, 0.017));
                        float2 tip = float2(a.r + b.g - 1.0, a.g + b.r - 1.0) * 0.42;
                        float3 n = normalize(float3(tip.x, 1.0, tip.y));
                        float glance = 0.04 + 0.96 * pow(1.0 - saturate(dot(view, n)), 5.0);
                        lit = lerp(half3(0.010, 0.120, 0.150), RaceDaySky(reflect(-view, n)), glance);
                        lit += half3(1.0, 0.86, 0.6) * pow(saturate(dot(reflect(-view, n), k_Sun)), 260.0) * 1.6;
                        lit = lerp(lit, half3(0.42, 0.39, 0.34), smoothstep(_Shore - 1.6, _Shore - 0.4, q.y));
                    }
                    else
                    {
                        // Worn stone setts, with a paler promenade along the water.
                        float2 sett = abs(frac(q * 0.8 + float2(0.5 * step(0.5, frac(q.y * 0.4)), 0)) - 0.5);
                        half joint = smoothstep(0.44, 0.49, max(sett.x, sett.y)) * saturate(1.0 - fwidth(q.x) * 3.0 - length(run) * 1.4);
                        half3 stone = lerp(half3(0.27, 0.23, 0.19), half3(0.46, 0.41, 0.34), smoothstep(_Shore + 16.0, _Shore + 13.0, q.y));
                        stone *= (0.62 + 0.45 * g.a + 0.3 * fine.a) * (1.0 - 0.35 * joint);
                        if (_Wild > 0.5)
                        {
                            // Slabs broken up by grass, coal dust and puddles of weeds.
                            half big = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.0083).b;
                            half green = smoothstep(0.42, 0.60, big * 0.7 + g.a * 0.35);
                            half2 slab = abs(frac(q / 5.0) - 0.5);
                            half crack = smoothstep(0.478, 0.495, max(slab.x, slab.y));
                            half3 base = lerp(half3(0.25, 0.23, 0.21), half3(0.055, 0.050, 0.048), smoothstep(0.50, 0.66, g.g));
                            half3 grass = lerp(half3(0.13, 0.19, 0.05), half3(0.34, 0.27, 0.09), smoothstep(0.35, 0.7, fine.b));
                            stone = lerp(base * (0.55 + 0.9 * fine.a), grass * (0.45 + 1.1 * fine.a), max(green, crack * 0.8));
                        }
                        lit = stone * (shade * 0.61 * half3(1.42, 1.18, 0.86) + half3(0.17, 0.21, 0.27));
                    }
                    return half4(RaceHaze(lit, i.p, eye), 1);
                }
#endif
                float range = distance(eye, i.p);
                return half4(RaceHaze(color, i.p, eye), lerp(solid, 1.0, smoothstep(240.0, 620.0, range)));
            }
            ENDHLSL
        }
    }
}
