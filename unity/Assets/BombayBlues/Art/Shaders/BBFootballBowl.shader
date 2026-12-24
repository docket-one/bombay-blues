// GFC's stadium and the sky over it. uv1.x = what: 0 lit by the floodlights, 1 crowd, 2 a band of light,
// 3 a running board, 4 sky, 5 goal net, 6 a screen, 7 a tower (colour: its light, uv in metres), 8 a sign on one.
Shader "BombayBlues/Football Bowl"
{
    Properties
    {
        _Home ("Home colour", Color) = (1, 0.4, 0.1, 1)
        _Away ("Away colour", Color) = (0.1, 0.7, 0.6, 1)
        _Crowd ("People", 2D) = "black" {}
        _Screens ("Screens", 2D) = "black" {}
        _Planet ("Planet direction", Vector) = (0.35, 0.62, 0.75, 0.42)
    }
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
            #include "BBFootball.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Home, _Away; float4 _Planet;
            CBUFFER_END
            half _Cheer;
            TEXTURE2D(_Crowd); SAMPLER(sampler_Crowd);
            TEXTURE2D(_Screens); SAMPLER(sampler_Screens);
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : COLOR; float2 uv : TEXCOORD0; float kind : TEXCOORD1; float3 at : TEXCOORD2; };
            Varyings vert(float4 positionOS : POSITION, half3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                half lit = 0.35 + 0.65 * saturate(dot(normal, half3(0, 0.8, 0)) + 0.3) ;
                o.color = kind.x < 0.5 ? color.rgb * lit : color.rgb;
                o.uv = uv;
                o.kind = kind.x;
                o.at = positionOS.xyz;
                return o;
            }
            half3 City(float3 d)
            {
                // Haze lit from the streets below, and low cloud.
                half up = saturate(d.y);
                half3 color = lerp(half3(0.17, 0.03, 0.21), half3(0.006, 0.010, 0.040), pow(up, 0.40));
                color += half3(0.0, 0.17, 0.26) * pow(1.0 - up, 5.0) * saturate(d.x * 0.7 + 0.35);
                half cloud = Noise(d.xz / (up + 0.25) * 1.6 + _PulseTime * 0.01) * 0.6 + Noise(d.xz / (up + 0.25) * 4.1) * 0.4;
                return color + half3(0.17, 0.05, 0.22) * smoothstep(0.45, 0.9, cloud) * (0.35 + 0.5 * max(_Rain, _Snow));
            }
            half3 Sky(float3 d)
            {
                if (_Neon > 0.5)
                    return City(d);
                half3 color = lerp(half3(0.05, 0.09, 0.28), half3(0.008, 0.014, 0.07), saturate(d.y * 1.3));
                half cloud = Noise(d.xz / (abs(d.y) + 0.35) * 2.2) * 0.6 + Noise(d.xz / (abs(d.y) + 0.35) * 5.3) * 0.4;
                color += lerp(half3(0.45, 0.12, 0.50), half3(0.05, 0.42, 0.55), Noise(d.xz * 1.7 + 4.0)) * smoothstep(0.42, 0.95, cloud) * 0.75;
                float2 star = d.xz / (abs(d.y) + 0.35) * 60.0;
                half on = step(0.985, Hash(floor(star)));
                color += on * saturate(1.0 - length(frac(star) - 0.5) * 3.2) * (0.5 + 0.5 * Hash(floor(star) + 7.0));
                // A ringed planet, lit from the side.
                float3 to = normalize(_Planet.xyz), right = normalize(cross(float3(0, 1, 0), to)), up = cross(to, right);
                float2 q = float2(dot(d, right), dot(d, up)) / _Planet.w;
                if (dot(d, to) > 0)
                {
                    float r = length(q);
                    float2 tilt = float2(q.x * 0.94 + q.y * 0.34, -q.x * 0.34 + q.y * 0.94);
                    float ringAt = length(tilt * float2(1, 4.2));
                    half ring = smoothstep(1.25, 1.32, ringAt) * smoothstep(2.05, 1.95, ringAt) * (0.55 + 0.45 * Noise(float2(ringAt * 22.0, 3.0)));
                    if (r < 1.0)
                    {
                        float3 n = float3(q, sqrt(1.0 - r * r));
                        half band = Noise(float2(tilt.x * 1.1 + 9.0, tilt.y * 7.0 + Noise(tilt * 3.0) * 1.3));
                        half3 land = lerp(half3(1.0, 0.62, 0.38), half3(0.98, 0.86, 0.66), band);
                        half day = smoothstep(-0.15, 0.75, dot(n, normalize(float3(-0.7, 0.45, 0.45))));
                        color = land * (day * 0.95 + 0.04) + half3(0.35, 0.65, 1.0) * pow(1.0 - n.z, 3.0) * day * 0.7;
                        ring *= step(tilt.y, 0.0);
                    }
                    else
                        color += half3(0.35, 0.65, 1.0) * exp((1.0 - r) * 9.0) * 0.18;
                    color = lerp(color, half3(0.95, 0.80, 0.66), ring * 0.75);
                }
                // Cloud over it in bad weather, the planet still faint behind.
                color = lerp(color, half3(0.055, 0.070, 0.130) * (0.7 + cloud * 0.8), max(_Rain, _Snow) * 0.82);
                return color;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 color = i.color;
                if (i.kind < 0.5)
                {
                    half seam = step(0.03, abs(frac(i.uv.x / 2.6) - 0.5) * 2.0 - 0.94 + 0.5) ;
                    color *= 0.75 + 0.35 * seam + 0.25 * Hash(floor(i.uv.x / 2.6));
                    color += PulseLight(TransformObjectToWorld(i.at), half3(0, 1, 0), 1.0) * 0.12;
                }
                if (i.kind > 7.5)
                {
                    // Signs: tall letters of nobody's alphabet, stroke by stroke, with one that flickers.
                    float2 cell = float2(i.uv.x * 5.0, frac(i.uv.y) * 6.0);
                    half letter = floor(i.uv.y), on = step(0.44, Hash(floor(cell) + letter * 13.0 + floor(i.color.r * 9.0 + 0.5) * 7.0));
                    float2 f = abs(frac(cell) - 0.5);
                    half inside_ = step(0.5, cell.x) * step(cell.x, 4.5) * step(0.5, cell.y) * step(cell.y, 5.5);
                    half frame_ = step(0.47, abs(i.uv.x - 0.5));
                    half alive = max(step(0.12, Hash(float2(letter + 3.0, floor(_PulseTime * 9.0)))), step(Hash(float2(letter + 5.0, floor(i.color.b * 9.0 + 0.5))), 0.85));
                    color = i.color * (0.05 + on * inside_ * alive * saturate(1.25 - max(f.x, f.y)) * 2.0 + frame_ * 1.6);
                }
                else if (i.kind > 6.5)
                {
                    // Towers: floors of windows, some lit, sinking into the haze.
                    float2 w = float2(i.uv.x / 1.35, i.uv.y / 2.5), id = floor(w), f = frac(w);
                    float fine = saturate(1.4 - (fwidth(w.x) + fwidth(w.y)));
                    half on = step(0.66, Hash(id + floor(i.color.rg * 31.0 + 0.5))) * step(0.14, f.x) * step(f.x, 0.86) * step(0.25, f.y) * step(f.y, 0.80);
                    half3 warm = Hash(id + 5.0) < 0.55 ? half3(1.0, 0.72, 0.42) : i.color;
                    half floor_ = step(0.9, Hash(float2(id.y, floor(i.color.b * 31.0 + 0.5))));
                    color = half3(0.010, 0.012, 0.030) + lerp(warm * 0.09, warm * on * (0.25 + 0.6 * Hash(id + 9.0)), fine) + i.color * floor_ * 0.5 * step(0.8, f.y);
                    float3 to = i.at; half haze = saturate(length(to.xz) / 260.0) * saturate(1.0 - to.y / 170.0);
                    color = lerp(color, City(normalize(float3(to.x, 4.0, to.z))), haze * (0.60 + 0.25 * max(_Rain, _Snow)));
                }
                else if (i.kind > 5.5)
                {
                    // Screens run round the arena, made of dots you can see up close.
                    half3 show = SAMPLE_TEXTURE2D(_Screens, sampler_Screens, float2(i.uv.x / 44.0 + _PulseTime * 0.02, i.uv.y)).rgb;
                    color = show * 1.5 + half3(0.004, 0.010, 0.03);
                    color *= 0.86 + 0.14 * step(0.25, frac(i.uv.y * 22.0));
                }
                else if (i.kind > 4.5)
                {
                    float2 g = abs(frac(i.uv) - 0.5);
                    // Too fine to draw from far away: thinned to a mist of dots there instead of shimmering.
                    float thin = fwidth(i.uv.x) + fwidth(i.uv.y);
                    half net = max(g.x, g.y) + min(0.05, thin * 0.05);
                    float2 dot2 = fmod(floor(i.positionCS.xy), 2.0);
                    clip(thin > 0.55 ? 0.5 - dot2.x - dot2.y : net - 0.47);
                    color = half3(0.50, 0.60, 0.74);
                }
                else if (i.kind > 3.5)
                    color = Sky(normalize(i.at));
                else if (i.kind > 2.5)
                {
                    float x = i.uv.x - _PulseTime * 1.4;
                    half chevron = step(0.5, frac(x * 0.5 + abs(i.uv.y - 0.5) * 0.8));
                    half team = step(0.5, frac(x / 24.0));
                    color = lerp(_Home.rgb, _Away.rgb, team) * (0.05 + 0.85 * chevron) + 0.01;
                }
                else if (i.kind > 1.5)
                {
                    // Bars of white light with dark between, a few in the teams' colours.
                    float bar = i.uv.x / 3.4;
                    half n = Hash(floor(bar) + 3.0), on = step(0.05, frac(bar)) * step(frac(bar), 0.95);
                    half3 hue = n < 0.10 ? _Home.rgb * 1.3 : n < 0.20 ? half3(0.15, 0.45, 1.3) : n < 0.26 ? half3(1.2, 0.12, 0.25) : half3(1, 1, 1);
                    if (_Neon > 0.5) hue = n < 0.45 ? half3(0.05, 0.75, 1.1) : n < 0.88 ? half3(1.15, 0.06, 0.70) : half3(0.9, 0.9, 1.0);
                    color = i.color * hue * on * (0.95 + 0.3 * _Cheer) + 0.01;
                }
                else if (i.kind > 0.5)
                {
                    // People standing in their rows, in the dark: rimmed by the roof, washed by any Pulse.
                    float2 id = float2(floor(i.uv.x), i.color.g * 255.0);
                    half who = Hash(id), other = Hash(id + 5.0);
                    float2 f = frac(i.uv);
                    half jump = abs(sin(_PulseTime * (4.0 + who * 2.5) + who * 40.0)) * (0.03 + 0.15 * _Cheer * step(0.35, other));
                    f.y -= jump;
                    float2 cell = float2(floor(who * 3.999), floor(other * 3.999));
                    if (frac(who * 7.0) > 0.5) f.x = 1.0 - f.x;
                    float2 size = fwidth(i.uv) * 0.25;
                    half4 person = SAMPLE_TEXTURE2D_GRAD(_Crowd, sampler_Crowd, (cell + saturate(f)) * 0.25, float2(size.x, 0), float2(0, size.y));
                    clip(min(person.a - 0.35, min(f.y, 1.0 - f.y)) - 0.01 + (Hash(id + 11.0) < 0.05 ? -2.0 : 0.0));
                    half3 cloth = who < 0.40 ? _Home.rgb : who < 0.70 ? _Away.rgb : who < 0.84 ? half3(0.80, 0.86, 1.0) : half3(0.16, 0.18, 0.34);
                    half white = saturate(1.0 - (max(person.r, max(person.g, person.b)) - min(person.r, min(person.g, person.b))) * 7.0);
                    color = person.rgb * lerp(1.0, cloth, white * 0.92);
                    color *= half3(0.30, 0.34, 0.50) * i.color.r;
                    color += PulseLight(TransformObjectToWorld(i.at), half3(0, 1, 0), 1.0) * (person.rgb + 0.1) * 0.5;
                    // Phones held up, twinkling.
                    color += step(0.975, Hash(id + 21.0 + floor(_PulseTime * 1.5))) * step(length((f - float2(0.5, 0.72)) * float2(1.0, 1.0)), 0.07) * 2.2;
                }
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
