// The inside of the Dome: one screen, drawn live for each pixel so it is sharp in both eyes. Either one of
// four scenes, or a film (BB_DOME_FILM) laid on it as DomeVideo works out. Pictures are drawn as seen from
// the middle of the seats, on a real surface 52 m round, so it has true depth from every seat.
Shader "BombayBlues/Dome Screen"
{
    Properties { _Film ("Film", 2D) = "black" {} _Detail ("Noise", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ BB_DOME_FILM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dome.hlsl"
            TEXTURE2D(_Film);
            SAMPLER(sampler_Film);
            float4 _FilmPart;   // the part of the frame that is picture: x, y, width, height
            float4 _FilmFit;    // half width, half height, how high (radians), spread
            float _FilmTop;     // the smallest useful mip

            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.at = positionOS.xyz;
                return o;
            }

            half3 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uv).rgb; }
            float2 Turn(float2 p, float a) { float s, c; sincos(a, s, c); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }

            // Small round stars, a different size and place in each cell, never less than a pixel across.
            half Dots(float2 q, float share)
            {
                float2 id = floor(q), c = frac(q) - 0.5;
                float h = DomeHash(id), k = DomeHash(id.yx + 3.7);
                c -= (float2(k, frac(h * 91.0)) - 0.5) * 0.7;
                float size = 0.05 + 0.07 * k * k, px = fwidth(q.x) + fwidth(q.y);
                return step(h, share) * smoothstep(size + px * 0.6, size * 0.3, length(c)) * (0.35 + 0.9 * k) * saturate(1.6 - px);
            }

            // I. The sea before sunrise; the sun comes up with the music.
            half3 Dawn(float3 d, float t)
            {
                float rise = saturate(t / 46.0);
                float3 sun = normalize(float3(0.0, lerp(-0.10, 0.34, rise * rise * (3.0 - 2.0 * rise)), 1.0));
                float3 up = d;
                up.y = abs(d.y - 0.02) + 0.004;
                bool sea = d.y < 0.02;
                float near = saturate(dot(normalize(up), sun));
                half3 low = lerp(half3(0.10, 0.05, 0.16), half3(1.0, 0.42, 0.16), rise), high = lerp(half3(0.008, 0.012, 0.05), half3(0.09, 0.26, 0.55), rise);
                half h = saturate(up.y * 1.5);
                half3 sky = lerp(low, high, sqrt(h));
                sky += half3(1.0, 0.36, 0.12) * pow(near, 6.0) * 0.55 * rise;
                // Two sheets of cloud, lit from beneath.
                float2 sheet = up.xz / (up.y + 0.16);
                half3 n = Noise(sheet * 0.045 + t * 0.0012), m = Noise(sheet * 0.12 - t * 0.002);
                half cloud = smoothstep(0.44, 0.72, n.r * 0.65 + m.g * 0.35) * smoothstep(0.0, 0.10, up.y);
                sky = lerp(sky, lerp(half3(0.05, 0.03, 0.09), half3(1.25, 0.50, 0.34), rise * (0.35 + 0.65 * near)) * (0.55 + m.r * 0.9), cloud * 0.8);
                sky += Dots(up.xz / (up.y + 0.4) * 34.0, 0.30) * (1.0 - rise) * (1.0 - rise) * saturate(h * 3.0) * (1.0 - cloud);
                half disc = smoothstep(0.99885, 0.99915, dot(d, sun));
                if (!sea)
                    return sky + disc * half3(6.0, 2.6, 0.9) * (0.4 + rise) + pow(near, 260.0) * half3(1.3, 0.6, 0.2) * rise;
                // The sea: the same sky, broken by waves, with the sun's road down the middle.
                float range = 0.10 / (0.022 - d.y);
                float2 swell = d.xz * range;
                half3 a = Noise(swell * 0.42 + t * float2(0.010, 0.016)), b = Noise(swell * 1.35 - t * float2(0.021, 0.012));
                half wave = a.r * 0.6 + b.g * 0.4;
                half road = exp(-abs(d.x / max(d.z, 0.05)) * (5.0 + 9.0 * saturate(1.0 - range * 0.4))) * smoothstep(0.42, 0.70, wave) * step(0.0, d.z);
                return lerp(sky * 0.42, high * 0.35, wave * 0.8) + half3(2.6, 1.05, 0.38) * road * rise * (1.0 + _DomeBeat.x * 0.6);
            }

            // II. Coloured powder, laid ring by ring round a point above the stage.
            half3 Rangoli(float3 d, float t)
            {
                float3 axis = normalize(float3(0, 0.86, 1.0)), side = float3(1, 0, 0), top = normalize(cross(axis, side));
                float3 p = float3(dot(d, side), dot(d, top), dot(d, axis));
                float r = max(acos(clamp(p.z, -1.0, 1.0)), 0.004);
                float turn = atan2(p.y, p.x) / 6.28318;
                // Rings grow as they move out, so the pattern is as full at the rim as at its heart.
                float ring = log(r) * 1.9 - t * 0.055;
                float id = floor(ring), f = frac(ring) - 0.5, style = id - 4.0 * floor(id * 0.25);
                float n = style < 0.5 ? 12.0 : style < 1.5 ? 24.0 : style < 2.5 ? 12.0 : 36.0;
                float spin = turn + (fmod(abs(id), 2.0) - 0.5) * t * 0.010;
                float wide = 0.5 * 1.9 * 6.28318 / n;
                float2 q = float2((frac(spin * n) * 2.0 - 1.0) * wide, f);
                float px = min(fwidth(p.x) + fwidth(p.y), 0.05) * 1.9 / r + 0.004;
                half3 c1 = 0.5 + 0.5 * cos(6.28318 * (id * 0.19 + t * 0.006 + half3(0.0, 0.34, 0.60)));
                half3 c2 = 0.5 + 0.5 * cos(6.28318 * (id * 0.19 + 0.45 + t * 0.006 + half3(0.0, 0.34, 0.60)));
                half3 c3 = 0.5 + 0.5 * cos(6.28318 * (id * 0.19 + 0.22 + t * 0.006 + half3(0.0, 0.34, 0.60)));
                half grain = 0.70 + 0.55 * Noise(p.xy * 2.7).r;
                half3 total = c2 * 0.10;
                half edge = 0.0;
                if (style < 0.5 || (style > 1.5 && style < 2.5))
                {
                    // Petals: two arcs meeting at a point, one inside another, and the same again between them.
                    float petal = length(float2(abs(q.x) + wide * 0.62, q.y)) - wide * 1.52;
                    float2 g = float2(wide - abs(q.x), q.y - 0.16);
                    float between = length(float2(g.x + wide * 0.5, g.y)) - wide * 0.94;
                    total = lerp(total, c3 * 0.55, smoothstep(px, -px, between));
                    edge += smoothstep(0.012 + px, 0.0, abs(between)) * 0.6;
                    total = lerp(total, c1 * 0.80, smoothstep(px, -px, petal));
                    total = lerp(total, c2 * 0.85, smoothstep(px, -px, petal + 0.11));
                    total = lerp(total, c1 * 0.45, smoothstep(px, -px, petal + 0.20));
                    edge += smoothstep(0.014 + px, 0.0, abs(petal)) + smoothstep(0.010 + px, 0.0, abs(petal + 0.11)) * 0.7;
                    edge += smoothstep(0.050 + px, 0.030, length(q)) * 1.2;
                }
                else if (style < 1.5)
                {
                    // Diamonds with dots at their hearts.
                    float gem = abs(q.x) / wide + abs(q.y) * 2.1 - 0.92;
                    total = lerp(total, c1 * 0.75, smoothstep(px * 4.0, -px * 4.0, gem));
                    total = lerp(total, c3 * 0.70, smoothstep(px * 4.0, -px * 4.0, gem + 0.42));
                    edge += smoothstep(0.05 + px * 4.0, 0.0, abs(gem)) * 0.9 + smoothstep(0.045 + px, 0.028, length(q)) * 1.3;
                }
                else
                {
                    // Two rows of beads and a wave between.
                    total = lerp(total, c3 * 0.60, step(abs(q.y), 0.30));
                    float wave = abs(q.y - 0.11 * cos(q.x / wide * 3.14159));
                    edge += smoothstep(0.030 + px, 0.006, wave) + smoothstep(0.062 + px, 0.045, length(float2(q.x, abs(q.y) - 0.38))) * 1.2;
                }
                edge += smoothstep(0.014 + px, 0.0, 0.5 - abs(f)) * 0.8;
                total *= grain * (0.75 + 0.5 * _DomeBeat.y);
                total += half3(1.0, 0.84, 0.58) * edge * (0.50 + 0.65 * _DomeBeat.x);
                // Light running outward through the whole pattern.
                half wavefront = pow(saturate(1.0 - abs(frac(r * 0.42 - t * 0.10) - 0.5) * 2.0), 6.0);
                total *= 0.42 + wavefront * 1.5;
                total += half3(1.0, 0.75, 0.4) * exp(-r * 7.0) * (0.7 + _DomeBeat.x);
                // It is laid from the middle outward.
                return total * smoothstep(0.0, 0.10, t * 0.16 - r);
            }

            // III. A river at night, steps down to it, and paper lanterns going up. The nearest leave the screen.
            half3 Lanterns(float3 d, float t)
            {
                float yaw = atan2(d.x, d.z), up = asin(clamp(d.y, -1.0, 1.0));
                bool water = up < 0.03;
                float el = water ? 0.06 - up : up;
                float shake = water ? (Noise(float2(yaw * 2.0, up * 14.0) + t * 0.02).r - 0.5) * 0.10 : 0.0;
                yaw += shake;
                half3 total = lerp(half3(0.055, 0.035, 0.12), half3(0.004, 0.006, 0.030), saturate(el * 1.6));
                total += half3(0.55, 0.20, 0.05) * exp(-el * 9.0) * 0.45;
                total += Dots(d.xz / (abs(d.y) + 0.4) * 34.0, 0.25) * 0.5 * saturate(el * 3.0);
                // Temples and steps along the far bank.
                float x = yaw * 9.0, block = floor(x), fx = frac(x) - 0.5;
                float tall = 0.045 + 0.10 * DomeHash(float2(block, 3.0));
                float spire = tall * (1.0 - 1.55 * abs(fx) * (0.6 + 0.4 * step(0.4, DomeHash(float2(block, 9.0))))) + 0.012 * step(abs(fx), 0.06);
                half wall = step(el - 0.03, spire);
                float2 pane = float2(frac(x * 5.0), frac(el * 75.0));
                half lit = step(0.72, DomeHash(floor(float2(x * 5.0, el * 75.0)))) * step(0.3, pane.x) * step(pane.x, 0.7) * step(0.3, pane.y) * step(pane.y, 0.75);
                total = lerp(total, half3(0.020, 0.012, 0.024) + half3(1.0, 0.50, 0.16) * lit * 0.8, wall);
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float scale = 5.0 + i * 4.2, slow = 0.050 / (1.0 + i * 0.55);
                    float2 q = float2(yaw + i * 0.37, el - t * slow) * scale;
                    float2 id = floor(q);
                    float h = DomeHash(id + i * 17.0), k = DomeHash(id.yx + i * 5.0);
                    // More of them as the music goes on.
                    half here = step(h, 0.16 + 0.44 * saturate(t / 50.0));
                    float2 c = frac(q) - 0.5 - float2((k - 0.5) * 0.5 + 0.05 * sin(t * 0.5 + h * 30.0), (h * 7.0 - floor(h * 7.0) - 0.5) * 0.4);
                    float body = max(abs(c.x) * (1.0 + c.y * 0.9), abs(c.y) * 0.74) - 0.115;
                    float edge = fwidth(q.y) + 0.004;
                    half paper = smoothstep(edge, -edge, body) * here;
                    half3 warm = lerp(half3(1.0, 0.34, 0.07), half3(1.0, 0.62, 0.20), k);
                    half dim = 1.0 / (1.0 + i * 0.6) * smoothstep(0.03, 0.10, el);
                    half flame = 0.75 + 0.25 * sin(t * (3.0 + h * 2.0) + k * 40.0) + _DomeBeat.x * 0.35;
                    total = lerp(total, warm * (0.65 + 1.5 * saturate(0.5 - c.y * 3.4)) * flame * dim * 1.35, paper);
                    total += warm * exp(-dot(c, c) * 26.0) * here * dim * 0.26 * flame;
                }
                return water ? total * half3(0.42, 0.44, 0.58) * (0.55 + 0.9 * saturate(0.5 + shake * 9.0)) : total;
            }

            // IV. Out past the stars, until a ringed world comes up over the hall.
            half3 Stars(float3 d, float t)
            {
                float3 ahead = normalize(float3(0, 0.42, 1.0)), side = float3(1, 0, 0), top = cross(ahead, side);
                float3 p = float3(dot(d, side), dot(d, top), dot(d, ahead));
                float a = atan2(p.y, p.x), r = acos(clamp(p.z, -1.0, 1.0));
                float2 flow = float2(p.x, p.y) / (1.15 + p.z);
                half3 n = Noise(Turn(flow, t * 0.006) * 0.55 + 0.1), m = Noise(Turn(flow, -t * 0.004) * 1.45 + n.rg * 0.18);
                half gas = smoothstep(0.50, 0.84, n.r * 0.6 + m.g * 0.5);
                half3 total = lerp(half3(0.004, 0.006, 0.020), lerp(half3(0.32, 0.06, 0.42), half3(0.05, 0.30, 0.52), m.r), gas * 0.75);
                total += half3(1.0, 0.44, 0.26) * pow(gas, 4.0) * 0.55 * (0.7 + 0.6 * _DomeBeat.y);
                total += Dots(flow * 60.0, 0.4) * 0.5 + Dots(flow * 27.0 + 5.0, 0.22) * 0.8;
                float rush = saturate(1.0 - t / 60.0);
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float lanes = 70.0 + 55.0 * i;
                    float lane = floor((a / 6.28318 + 0.5) * lanes), h = DomeHash(float2(lane, i * 7.0));
                    float across = abs(frac((a / 6.28318 + 0.5) * lanes) - 0.5) * 6.28318 * sin(max(r, 0.02)) / lanes;
                    float run = frac(log(max(r, 0.01)) * 0.32 - t * (0.035 + 0.13 * rush) + h * 9.0);
                    float size = 0.0006 + 0.0010 * r;
                    half streak = smoothstep(size + fwidth(r) * 0.8, 0.0, across) * smoothstep(0.90 - 0.22 * rush, 0.995, run) * step(run, 0.997);
                    total += streak * (0.6 + 1.1 * h) * lerp(half3(1.0, 0.86, 0.7), half3(0.65, 0.82, 1.0), h) * smoothstep(0.03, 0.4, r) * 1.7;
                }
                // The world, rising. Lit from the upper left, with its rings before and behind it.
                float come = smoothstep(18.0, 62.0, t);
                float3 w = normalize(float3(0.16, lerp(-0.62, 0.80, come), 1.0));
                float3 wx = normalize(cross(float3(0, 1, 0), w)), wy = cross(w, wx);
                float2 q = float2(dot(d, wx), dot(d, wy)) / max(dot(d, w), 0.02) / lerp(0.30, 0.50, come);
                if (dot(d, w) > 0.02)
                {
                    float rr = dot(q, q), px = fwidth(q.x) + 0.001;
                    float2 tilt = Turn(q, -0.42);
                    float ring = length(float2(tilt.x, tilt.y * 3.6));
                    half3 bands = Noise(float2(ring * 0.33, 0.37));
                    half dust = smoothstep(1.30, 1.36, ring) * smoothstep(2.35, 2.24, ring) * (0.35 + 0.95 * bands.r) * (1.0 - 0.75 * smoothstep(0.03, 0.0, abs(ring - 1.86)));
                    half3 ringed = half3(1.0, 0.80, 0.56) * dust * 0.85;
                    half front = step(tilt.y, 0.0);
                    half ball = smoothstep(1.0 + px, 1.0 - px, sqrt(rr));
                    float3 nrm = float3(q, sqrt(saturate(1.0 - rr)));
                    float2 lat = Turn(q, -0.42);
                    float bandy = lat.y * 1.05 + 0.05 * (Noise(float2(lat.x * 0.35 + t * 0.004, lat.y * 0.9)).r - 0.5);
                    half3 tone = Noise(float2(0.21, bandy * 0.62));
                    half3 land = lerp(half3(0.75, 0.38, 0.20), half3(1.0, 0.80, 0.58), smoothstep(0.35, 0.68, tone.r)) * (0.8 + 0.4 * tone.g);
                    half sunlit = saturate(dot(nrm, normalize(float3(-0.62, 0.52, 0.42))) * 1.25 + 0.03);
                    half3 world = land * sunlit + half3(1.0, 0.55, 0.30) * pow(1.0 - nrm.z, 3.0) * sunlit * 0.8;
                    // The rings' shadow across it.
                    world *= 1.0 - 0.55 * smoothstep(0.09, 0.03, abs(lat.y - 0.20 + lat.x * lat.x * 0.10));
                    total = lerp(total, ringed, saturate(dust * 1.3) * (1.0 - front));
                    total = lerp(total, world, ball);
                    total = lerp(total, ringed, saturate(dust * 1.3) * front);
                    total += half3(1.0, 0.55, 0.30) * exp(-max(sqrt(rr) - 1.0, 0.0) * 6.5) * (1.0 - ball) * 0.20;
                }
                return total;
            }

            half3 Scene(float which, float3 d, float t)
            {
                if (which < 0.5) return Dawn(d, t);
                if (which < 1.5) return Rangoli(d, t);
                if (which < 2.5) return Lanterns(d, t);
                return Stars(d, t);
            }

            half3 Film(float3 d)
            {
                float yaw = atan2(d.x, d.z), up = asin(clamp(d.y, -1.0, 1.0));
                float2 q = float2(yaw / _FilmFit.x, (up - _FilmFit.z) / _FilmFit.y);
                // Mips from the smooth direction, not from yaw, which jumps behind you.
                float2 grain = float2(length(fwidth(d)) / _FilmFit.x, length(fwidth(d)) / _FilmFit.y) * 0.5 * _FilmPart.zw;
                float2 past = max(abs(q) - 1.0, 0.0);
                float beyond = length(past * _FilmFit.xy);
                // Past its edge the film turns back on itself and melts, so its colours carry on without a seam.
                float2 back = 1.0 - abs(1.0 - frac((q * 0.5 + 0.5) * 0.5) * 2.0);
                float2 uv = _FilmPart.xy + clamp(back, 0.004, 0.996) * _FilmPart.zw;
                float melt = saturate(beyond * 3.4);
                half3 sharp = SAMPLE_TEXTURE2D_GRAD(_Film, sampler_Film, uv, float2(grain.x, 0), float2(0, grain.y)).rgb;
                if (beyond <= 0.0)
                    return sharp;
                float lod = lerp(1.0, _FilmTop, sqrt(melt));
                half3 soft = SAMPLE_TEXTURE2D_LOD(_Film, sampler_Film, uv, lod).rgb;
                // Four more looks round it, so the big soft pixels don't show.
                float2 wide = exp2(lod) * 0.0008 * float2(1.0, 1.78);
                soft += SAMPLE_TEXTURE2D_LOD(_Film, sampler_Film, uv + wide, lod).rgb + SAMPLE_TEXTURE2D_LOD(_Film, sampler_Film, uv - wide, lod).rgb;
                soft += SAMPLE_TEXTURE2D_LOD(_Film, sampler_Film, uv + float2(wide.x, -wide.y), lod).rgb + SAMPLE_TEXTURE2D_LOD(_Film, sampler_Film, uv + float2(-wide.x, wide.y), lod).rgb;
                return soft * 0.2 * exp(-beyond * 1.15) * saturate(_FilmFit.w - beyond * 0.12) * lerp(1.0, 0.8, melt);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.at - k_Sweet);
                half3 total;
#ifdef BB_DOME_FILM
                total = Film(d);
#else
                total = Scene(_DomeScene.x, d, _DomeScene.w);
                if (_DomeScene.z > 0.0)
                    total = lerp(total, Scene(_DomeScene.y, d, 0.0), _DomeScene.z);
                total *= 1.0 + _DomeBeat.w * 0.10;
#endif
                // The window it opens through.
                float2 open = abs(float2(atan2(d.x, d.z), asin(clamp(d.y, -1.0, 1.0)) - _DomeWindow.z)) - _DomeWindow.xy;
                total *= 1.0 - smoothstep(0.0, _DomeWindow.w, max(open.x, open.y));
                // Your light on it: a soft pool where you point, and a ring that runs out from a pinch.
                float near = acos(clamp(dot(d, _DomeTouch.xyz), -1.0, 1.0));
                total += (total * 0.8 + _DomeLight.rgb * 0.25 + 0.03) * exp(-near * near * 60.0) * _DomeTouch.w;
                float from = acos(clamp(dot(d, _DomePinch.xyz), -1.0, 1.0)), age = _DomeTouched.x;
                total += (total + _DomeLight.rgb * 0.5) * exp(-abs(from - age * 0.9) * 22.0) * saturate(1.0 - age * 0.5) * 1.1;
                total *= _DomeLevel * (1.0 - _BBEnvDim * 0.8);
                // Bright parts roll off instead of clipping, which keeps their colour. A film is shown as made.
#ifndef BB_DOME_FILM
                total = total / (1.0 + max(max(total.r, total.g), total.b) * 0.32) * 1.18;
#endif
                return half4(total, 1);
            }
            ENDHLSL
        }
    }
}
