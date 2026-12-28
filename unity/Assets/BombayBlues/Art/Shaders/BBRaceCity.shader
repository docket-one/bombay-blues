// Everything solid in Drone Racer: towers, viaduct, bridge, tunnel, gates and craft, in one shader.
// uv1.x says what a surface is: 0 plain, 1 a tower's front (uv0 in metres), 2 its own light, 3 a gate
// (uv1.y its number), 4 a screen on a wall (uv0 0..1), 5 running light (uv0.x metres),
// 6 shopfronts (uv0 in metres), 7 cloth that moves in the wind (uv0.x = how freely),
// 8 old stained concrete (uv1.y 1: with rows of broken windows), 9 rusted steel, 10 leaves. uv1.y = seed.
// Drawn a second time upside down under the wet street, it is the street's true reflection.
Shader "BombayBlues/Race City"
{
    Properties
    {
        [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ BB_RACE_DAY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Race.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Cull;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 n : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float2 kind : TEXCOORD3;
                half4 color : COLOR;
            };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 at = i.positionOS.xyz;
                if (i.kind.x > 6.5 && i.kind.x < 7.5)
                    at += float3(sin(_RaceTime * 1.9 + i.kind.y * 40.0 + at.y * 0.8), 0.6 * sin(_RaceTime * 2.6 + i.kind.y * 70.0 + at.x), cos(_RaceTime * 2.2 + i.kind.y * 55.0 + at.y)) * i.uv.x * 0.22;
                float3 world = TransformObjectToWorld(at);
                o.positionCS = TransformWorldToHClip(world);
                o.p = RacePlace(world);
                o.n = mul((float3x3)_RaceFrom, TransformObjectToWorldDir(i.normalOS));
                o.uv = i.uv;
                o.kind = i.kind;
                o.color = i.color * _Tint;
                return o;
            }

            half3 Front(float2 uv, float seed, half3 wall, float3 normal, float3 view, bool wet, float2 smear)
            {
                // A grid of rooms; each has a lamp or not, seen a little way in behind the glass.
                float2 size = seed < 0.35 ? float2(3.1, 3.5) : seed < 0.7 ? float2(1.9, 3.3) : float2(5.2, 3.7);
                float2 q = uv / size;
                float2 cell = floor(q), f = frac(q);
                float2 wide = fwidth(q) + smear / size * 0.6;
                float sharp = saturate(1.4 - max(wide.x, wide.y) * 1.6);
                // Water never gives back a crisp window.
                sharp *= wet ? 0.55 : 1.0;
                float2 edge = smoothstep(0.10, 0.10 + wide + 0.02, f) * smoothstep(0.10, 0.10 + wide + 0.02, 1.0 - f);
                half glass = edge.x * edge.y;
                float roll = RaceHash(cell + seed * 91.0);
                float floorRoll = RaceHash(float2(cell.y, seed * 57.0));
                half lit = step(0.60 - 0.22 * step(0.82, floorRoll), roll);
                half3 lamp = lerp(half3(1.0, 0.66, 0.32), half3(0.62, 0.82, 1.0), step(0.76, frac(roll * 13.7)));
                // Behind the glass: a ceiling line and something standing about.
                float room = 0.45 + 0.55 * smoothstep(0.15, 0.75, f.y) + 0.35 * step(0.5, RaceHash(cell * 3.1 + floor(f.x * 4.0) + seed)) * step(f.y, 0.55);
                half3 inside = lamp * lit * room * (0.35 + 0.65 * frac(roll * 7.3));
                float mean = 0.27;
                half3 sheen = RaceSky(reflect(-view, normal)) * (0.35 + 1.4 * pow(1.0 - saturate(dot(normal, view)), 3.0));
                half3 near = lerp(wall, inside * inside * 0.85 + inside * 0.10 + sheen, glass);
                half3 far = wall * 0.4 + half3(0.80, 0.62, 0.42) * mean * 0.26 + sheen * 0.5;
                return lerp(far, near, sharp);
            }

            // A street of shops: each its own width of light, some shuttered, a lit sign over every one.
            half3 Shops(float2 uv, float seed, half3 tint, half grain)
            {
                float2 q = float2(uv.x / 4.6, uv.y / 3.0);
                float shop = floor(q.x), fx = frac(q.x);
                float roll = RaceHash(float2(shop, seed * 71.0));
                half post = smoothstep(0.02, 0.05, fx) * smoothstep(0.02, 0.05, 1.0 - fx);
                half3 lamp = lerp(half3(0.85, 0.46, 0.18), half3(0.42, 0.62, 0.72), step(0.7, frac(roll * 5.3)));
                // Shelves and stock, as blocks of light and dark in front of a glowing back wall.
                float2 shelf = float2(floor(fx * 11.0), floor(q.y * 7.0));
                half stock = 0.6 + 0.4 * RaceHash(shelf + shop * 7.0 + seed);
                half3 inside = lamp * stock * (0.25 + 0.75 * q.y) * lerp(half3(1, 1, 1), 0.5 + 0.5 * cos(6.283 * (RaceHash(shelf + shop) + half3(0.0, 0.33, 0.67))), 0.14);
                half3 shutter = half3(0.035, 0.036, 0.044) * (0.6 + 0.4 * sin(uv.y * 38.0) * saturate(1.0 - fwidth(uv.y) * 12.0)) * (0.5 + grain);
                half3 room = lerp(shutter, inside * 0.55, step(0.30, roll));
                // The sign: blocks of letters on a dark board.
                float2 letter = float2(floor(fx * 9.0), 0.0);
                half mark = step(0.28, RaceHash(letter + shop * 3.0 + seed)) * step(1.5, letter.x) * step(letter.x, 6.5) * step(0.18, frac(fx * 9.0)) * step(0.80, q.y) * step(q.y, 0.94);
                half3 neon = lerp(tint, 0.5 + 0.5 * cos(6.283 * (roll + half3(0.0, 0.33, 0.67))), 0.6);
                half3 sign = half3(0.012, 0.012, 0.018) + neon * mark * 1.1;
                half3 color = lerp(half3(0.02, 0.02, 0.026), lerp(room, sign, step(0.74, q.y)), post);
                return lerp(color, lamp * 0.16 + neon * 0.05, saturate(fwidth(q.x) * 5.0));
            }

            // An old town house: plaster, framed windows with coloured shutters, a darker foot. rgb is what the
            // light falls on; glass comes back separately because it mirrors the sky.
            half3 House(float2 uv, float seed, half3 plaster, half grain, float2 smear, out half glass)
            {
                float2 q = uv / float2(2.9, 3.3), cell = floor(q), f = frac(q);
                float2 wide = fwidth(q) + smear / float2(2.9, 3.3) * 0.6;
                float sharp = saturate(1.5 - max(wide.x, wide.y) * 2.2);
                float2 soft = wide * 0.8 + 0.004;
                float roll = RaceHash(cell + seed * 83.0);
                half open = step(0.16, roll);
                float2 mid = abs(f - float2(0.5, 0.52));
                half frame = smoothstep(0.215 + soft.x, 0.215 - soft.x, mid.x) * smoothstep(0.305 + soft.y, 0.305 - soft.y, mid.y);
                half pane = smoothstep(0.180 + soft.x, 0.180 - soft.x, mid.x) * smoothstep(0.270 + soft.y, 0.270 - soft.y, mid.y);
                half bar = 1.0 - smoothstep(0.012, 0.012 + soft.x, mid.x);
                half shutter = smoothstep(0.215 - soft.x, 0.215 + soft.x, mid.x) * smoothstep(0.370 + soft.x, 0.370 - soft.x, mid.x) * smoothstep(0.300 + soft.y, 0.300 - soft.y, mid.y);
                half sill = step(f.y, 0.215) * step(0.180, f.y) * step(mid.x, 0.27);
                half under = saturate(1.0 - (0.180 - f.y) * 9.0) * step(f.y, 0.180) * step(mid.x, 0.26);
                half3 paint = lerp(half3(0.05, 0.22, 0.24), half3(0.34, 0.12, 0.05), step(0.5, frac(seed * 7.7)));
                paint = lerp(paint, half3(0.10, 0.26, 0.12), step(0.7, frac(seed * 13.1)));
                half3 wall = plaster * (0.70 + 0.55 * grain) * (0.72 + 0.28 * saturate(uv.y / 2.2));
                wall *= 1.0 - 0.18 * step(frac(q.y), 0.035) - 0.35 * under;
                half slats = 0.75 + 0.25 * sin(uv.y * 55.0) * saturate(1.0 - fwidth(uv.y) * 16.0);
                half3 near = lerp(wall, paint * slats, shutter);
                near = lerp(near, half3(0.55, 0.52, 0.46), max(frame, sill));
                // Shut ones show their shutters; the rest a dark room, now and then a curtain.
                half3 room = lerp(half3(0.018, 0.020, 0.024), half3(0.30, 0.25, 0.17), step(0.72, frac(roll * 9.1)) * step(f.x, 0.44));
                near = lerp(near, lerp(paint * slats, room, open), pane * (1.0 - bar * open));
                glass = pane * open * (1.0 - bar) * sharp;
                half3 far = plaster * 0.82 + (paint - plaster) * 0.10;
                return lerp(far, near, sharp);
            }

            half3 Daylight(half3 albedo, float3 p, float3 n)
            {
                half sun = saturate(dot(n, k_Sun)) * RaceSunlit(p, n) * (1.0 - 0.30 * _RaceAir);
                // Down in the lanes there is less sky, but more light off warm walls.
                half open = lerp(0.42, 1.0, saturate(p.y / 17.0));
                half3 sky = half3(0.30, 0.42, 0.60) * (0.68 + 0.32 * n.y) * open + half3(0.20, 0.13, 0.08) * (1.0 - 0.5 * n.y);
                return albedo * (sun * half3(1.42, 1.18, 0.86) + sky);
            }

            half3 Day(Varyings i, float3 n, float3 view, float3 eye)
            {
                float3 slide = RaceSlide(i.p, n, eye);
                float2 smear = float2(length(slide.xz), abs(slide.y));
                float2 run = abs(n.y) > 0.6 ? slide.xz : float2(slide.x + slide.z, slide.y);
                float2 g = abs(n.y) > 0.6 ? i.p.xz : float2(i.p.x + i.p.z, i.p.y);
                half grain = RaceTexture(g * 0.19, run * 0.19).a * 0.45 + RaceTexture(g * 0.031, run * 0.031).b * 0.55;
                half glass = 0.0;
                half3 albedo = i.color.rgb * (i.kind.x > 6.5 && i.kind.x < 7.5 ? 1.0 : 0.62 + 0.70 * grain);
                if (i.kind.x > 0.5 && i.kind.x < 1.5)
                    albedo = House(i.uv, i.kind.y, i.color.rgb, grain, smear, glass);
                if (i.kind.x > 9.5)
                {
                    half leaf = RaceTexture(float2(g.x, i.p.y + i.p.z * 0.7) * 0.42, run * 0.42).a, mass = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, g * 0.09).b;
                    albedo = i.color.rgb * (0.25 + 1.9 * leaf * leaf + 0.5 * mass);
                }
                else if (i.kind.x > 7.5)
                {
                    // Old concrete and rust: rain has run down it for forty years, and moss has the foot of it.
                    half runs = RaceTexture(float2(g.x * 0.23, g.y * 0.012), float2(run.x * 0.23, run.y * 0.012)).a;
                    half patch = RaceTexture(g * 0.047 + 0.3, run * 0.047).g;
                    half rust = step(8.5, i.kind.x);
                    half inside = 0.0;
                    albedo *= lerp(0.55 + 0.75 * runs, 0.6 + 0.8 * patch, rust);
                    albedo = lerp(albedo, half3(0.22, 0.10, 0.05), smoothstep(0.55, 0.75, patch) * lerp(0.35, 0.85, rust));
                    albedo = lerp(albedo, half3(0.13, 0.17, 0.06), saturate(1.0 - i.p.y * 0.35 + (patch - 0.5) * 2.0) * 0.65 * (1.0 - rust));
                    if (rust < 0.5 && abs(n.y) < 0.5)
                    {
                        if (i.kind.y > 0.9)
                        {
                            // Steel windows, most of the glass gone: small panes, some still whole.
                            float2 q = i.uv / float2(4.2, 4.4), f = frac(q), wide = fwidth(q) + smear / float2(4.2, 4.4) * 0.6 + 0.004;
                            float2 mid = abs(f - float2(0.5, 0.56));
                            inside = smoothstep(0.38 + wide.x, 0.38 - wide.x, mid.x) * smoothstep(0.30 + wide.y, 0.30 - wide.y, mid.y);
                            float2 pane = f * float2(7.0, 8.0);
                            half whole = step(0.62, RaceHash(floor(pane) + floor(q) * 9.0 + i.color.r * 50.0));
                            half2 edge = abs(frac(pane) - 0.5);
                            half bars = smoothstep(0.40, 0.46, max(edge.x, edge.y)) * saturate(1.0 - max(wide.x, wide.y) * 9.0);
                            half3 hole = lerp(half3(0.012, 0.012, 0.014), half3(0.17, 0.20, 0.21), whole);
                            albedo = lerp(albedo, lerp(hole, half3(0.10, 0.06, 0.04), bars), inside);
                        }
                        // Painted names and shapes, as high as an arm reaches.
                        float2 tag = float2(g.x * 0.23, (i.p.y - 0.3) * 0.42);
                        float who = RaceHash(float2(floor(tag.x), floor(n.x * 2.0 + n.z * 5.0)));
                        float2 at = float2(frac(tag.x) - 0.5, tag.y - 0.5);
                        float scrawl = length(at * float2(1.0, 0.8)) + 0.10 * sin(at.x * 26.0 + who * 40.0) + 0.09 * sin(at.y * 21.0 - who * 60.0 + at.x * 13.0);
                        half fill = smoothstep(0.33, 0.30, scrawl), line2 = smoothstep(0.045, 0.02, abs(scrawl - 0.31));
                        half3 spray = 0.5 + 0.5 * cos(6.283 * (who * 3.0 + half3(0.0, 0.33, 0.67)));
                        half here = step(0.45, who) * step(0.0, tag.y) * step(tag.y, 1.0) * (1.0 - inside) * saturate(1.0 - length(smear) * 0.35);
                        albedo = lerp(albedo, lerp(spray * 0.55, half3(0.03, 0.03, 0.04), line2) * (0.6 + 0.6 * runs), max(fill, line2) * here * 0.85);
                    }
                }
                half3 color = Daylight(albedo, i.p, n);
                // Sun through cloth.
                if (i.kind.x > 6.5 && i.kind.x < 7.5)
                    color = max(color, i.color.rgb * 0.62);
                float rim = pow(1.0 - saturate(dot(n, view)), 4.0);
                color = lerp(color, RaceDaySky(reflect(-view, n)), glass * (0.22 + 0.6 * rim));
                return color;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = RaceEye();
                float3 view = normalize(eye - i.p);
                float3 n = normalize(i.n);
                half3 color;
#ifndef BB_RACE_DAY
                float3 slide = RaceSlide(i.p, n, eye);
                float2 smear = float2(length(slide.xz), abs(slide.y)), run = abs(n.y) > 0.6 ? slide.xz : float2(slide.x + slide.z, slide.y);
#else
                float2 smear = 0, run = 0;
#endif
#ifdef BB_RACE_DAY
                if (i.kind.x < 1.5 || i.kind.x > 6.5)
                    return half4(RaceHaze(Day(i, n, view, eye), i.p, eye), 1);
#endif
                if (i.kind.x < 1.5)
                {
                    float2 g = abs(n.y) > 0.6 ? i.p.xz : float2(i.p.x + i.p.z, i.p.y);
                    half grain = RaceTexture(g * 0.11, run * 0.11).a * 0.4 + SAMPLE_TEXTURE2D(_Detail, sampler_Detail, g * 0.013).b * 0.6;
                    // Light: cloud glow above, the street's colours below, stronger near the ground.
                    half3 street = lerp(half3(0.40, 0.10, 0.27), half3(0.06, 0.27, 0.36), saturate(0.5 + 0.5 * sin(i.p.x * 0.021 + i.p.z * 0.034)));
                    half3 light = half3(0.085, 0.075, 0.125) * (0.6 + 0.4 * n.y) + street * exp(-abs(i.p.y) * 0.055) * (0.75 - 0.35 * n.y);
                    half3 wall = i.color.rgb * light * (0.55 + 0.9 * grain);
                    color = i.kind.x > 0.5 ? Front(i.uv, i.kind.y, wall, n, view, i.p.y < -0.6, smear) : wall + RaceSky(reflect(-view, n)) * pow(1.0 - saturate(dot(n, view)), 4.0) * 0.8;
                }
                else if (i.kind.x < 2.5)
                    color = i.color.rgb;
                else if (i.kind.x > 5.5)
                    color = Shops(i.uv, i.kind.y, i.color.rgb, SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv * 0.21).a);
                else if (i.kind.x < 3.5)
                {
                    // The next gate burns; the one after is waiting; the rest are embers.
                    float ahead = i.kind.y - _RaceNext;
                    half pulse = 0.82 + 0.18 * sin(_RaceTime * 9.0);
                    half3 hot = half3(1.0, 0.40, 0.07) * pulse, soon = half3(0.10, 0.62, 0.72), cold = half3(0.05, 0.13, 0.17);
                    // The next few show as a trail, as they do in a real pilot's view.
                    half3 trail = lerp(soon, cold, saturate((ahead - 1.0) / 5.0));
                    color = abs(ahead) < 0.5 ? hot : ahead > 0.5 ? trail : cold * 0.6;
                    // Violet: do a stunt through this one.
                    if (i.color.r < 0.5)
                        color = abs(ahead) < 0.5 ? half3(0.95, 0.10, 1.0) * pulse : ahead > 0.5 ? lerp(half3(0.50, 0.08, 0.75), half3(0.16, 0.05, 0.25), saturate((ahead - 1.0) / 5.0)) : cold * 0.6;
                    // Light runs round the ring in dashes, so near ones aren't one flat colour.
                    float run = frac(i.uv.x * 20.0 + _RaceTime * 1.6);
                    color *= i.color.a * lerp(0.30, 1.25, smoothstep(0.0, 0.08, run) * smoothstep(0.0, 0.08, 0.72 - run));
                }
                else if (i.kind.x < 4.5)
                {
                    // A screen: slow scenes, never stripes or flicker, which are hard on the eyes in a headset.
                    float t = _RaceTime * 0.12 + i.kind.y * 17.0;
                    float scene = floor(t), k = RaceHash(float2(scene, i.kind.y * 9.0));
                    float2 q = i.uv;
                    half3 a = 0.5 + 0.5 * cos(6.283 * (k + half3(0.0, 0.30, 0.55))), b = 0.5 + 0.5 * cos(6.283 * (k + 0.38 + half3(0.0, 0.30, 0.55)));
                    // Evening colour, a sun going down behind three ridges of a moving sea, a line of title.
                    color = lerp(a * a * 0.75, b * 0.10, smoothstep(0.1, 1.0, q.y));
                    float2 sun = (q - float2(0.32 + 0.36 * k, 0.60 - 0.10 * frac(t))) * float2(1.25, 1.0);
                    color = lerp(color, lerp(b, half3(1.0, 0.85, 0.55), 0.6), smoothstep(0.215, 0.205, length(sun)));
                    color += b * 0.22 * saturate(1.0 - length(sun) * 1.9);
                    for (int r = 0; r < 3; r++)
                    {
                        float ridge = 0.46 - r * 0.115 + 0.035 * sin(q.x * (7.0 + r * 3.0) + _RaceTime * (0.35 + r * 0.22) + r * 2.0 + k * 9.0) + 0.018 * sin(q.x * 17.0 - _RaceTime * 0.6 + r);
                        color = lerp(color, lerp(a, b, r * 0.4) * (0.26 - r * 0.085), smoothstep(ridge + 0.006, ridge - 0.006, q.y));
                    }
                    float2 type = float2(q.x * 13.0, (q.y - 0.075) / 0.075);
                    half word = step(1.0, type.x) * step(type.x, 9.0) * step(0.0, type.y) * step(type.y, 1.0) * step(0.22, frac(type.x)) * step(0.2, RaceHash(float2(floor(type.x), scene)));
                    color = lerp(color, half3(0.9, 0.9, 0.85), word * 0.85);
                    color *= smoothstep(0.0, 0.06, frac(t)) * smoothstep(0.0, 0.06, 1.0 - frac(t)) * i.color.a * 0.85 + 0.02;
                }
                else
                    color = i.color.rgb * (0.35 + 1.2 * pow(saturate(0.5 + 0.5 * sin(i.uv.x * 0.42 - _RaceTime * 7.0)), 5.0));
                // In the street's reflection, what is higher comes back fainter.
                color *= i.p.y < -0.6 ? 0.75 * exp((i.p.y + 0.6) * 0.022) : 1.0;
                return half4(RaceHaze(color, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
