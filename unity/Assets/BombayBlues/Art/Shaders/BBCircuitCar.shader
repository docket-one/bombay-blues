// A car, yours and theirs. uv1.x = what (make_car.py): 0 paint, 1 carbon, 2 rubber, 3 metal, 4 cloth, 5 the wheel's face,
// 6 a light, 7 mirror glass, 8 rim cover, 9 the dash, 10 soft and 11 hard
// things out of the cockpit's picture (alpha there = how high it stands). Colour a = how open to the sky.
Shader "BombayBlues/Circuit Car"
{
    Properties { _Livery ("Paint", 2D) = "white" {}  _Face ("Steering wheel", 2D) = "black" {}  _Dash ("Dash", 2D) = "black" {}  _Digits ("Digits", 2D) = "black" {}  _Cockpit ("Gloves and cockpit", 2D) = "gray" {}  _Rear ("Behind you", 2D) = "gray" {}  [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            TEXTURE2D(_Livery); SAMPLER(sampler_Livery); TEXTURE2D(_Face); SAMPLER(sampler_Face); TEXTURE2D(_Dash); SAMPLER(sampler_Dash); TEXTURE2D(_Rear); SAMPLER(sampler_Rear); TEXTURE2D(_Digits); SAMPLER(sampler_Digits); TEXTURE2D(_Cockpit); SAMPLER(sampler_Cockpit); float4 _Cockpit_TexelSize;
            float4 _CarAt;      // metres round, metres across, wheel speed (turns a second), revs 0..1
            float4 _CarDash;    // km/h, gear, how whole the car is
            float4 _CarRace;    // place, lap, seconds to the car in front, laps in all
            float4 _CarParts;   // the three parts of the lap: 0 not driven, 1 slower, 2 your best, 3 the fastest
            float4 _CarTyres;   // front left, front right, back left, back right: how much rubber is left; -1 burst, -2 gone
            float4 _CarWheel;   // on a wheel only: how worn, how the brake glows, burst, which tyre + 1 (0: not a wheel)
            float _CarSun, _CarBrake, _CarHurt, _CarNumber;
            float Bump(float3 p) { return sin(p.x * 31.0 + sin(p.z * 23.0) * 2.0) * sin(p.z * 37.0 + p.y * 19.0); }
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float4 uv : TEXCOORD2; float3 local : TEXCOORD3; half4 color : COLOR; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv0 : TEXCOORD0, float2 uv1 : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o;
                if (_CarWheel.z > 0.5 && uv1.x > 2.0 && uv1.x < 3.0)
                {
                    // A burst tyre: torn strips round a bare rim.
                    float r = length(positionOS.yz), turn = floor((atan2(positionOS.y, positionOS.z) / 6.2832 + 0.5) * 19.0);
                    float left = lerp(0.245, 0.262 + 0.075 * pow(CircuitHash(float2(turn, 3.0)), 2.0), saturate((r - 0.25) / 0.10));
                    positionOS.yz *= left / max(r, 0.01);
                    positionOS.x *= 1.0 + 0.25 * CircuitHash(float2(turn, 7.0));
                }
                if (_CarHurt > 0.03 && uv1.x < 2.0)
                    positionOS.xyz += normalOS * Bump(positionOS.xyz) * 0.030 * _CarHurt * _CarHurt;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.p = CircuitPlace(world);
                o.n = CircuitTurn(TransformObjectToWorldNormal(normalOS));
                o.uv = float4(uv0, uv1);
                o.local = positionOS.xyz;
                o.color = color;
                return o;
            }
            // One live digit, or R for 10, its box in the dash's own pixels (1040 by 860, from the top left).
            half Digit(float2 at, float2 middle, float high, float value)
            {
                float2 q = (at - middle) / (high * float2(0.625, 1.0)) + 0.5;
                float2 uv = float2((q.x + value) / 11.0, 1.0 - q.y);
                half ink = SAMPLE_TEXTURE2D_GRAD(_Digits, sampler_Digits, uv, ddx(at) / (high * 6.875), ddy(at) / high).r;
                return all(q > 0.02) && all(q < 0.98) ? ink : 0.0;
            }
            bool Inside(float2 at, float2 from, float2 to) { return all(at > from) && all(at < to); }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = CircuitEye();
                float3 view = normalize(eye - i.p);
                float3 n = normalize(i.n);
                n = dot(n, view) < 0.0 ? normalize(n - 2.0 * dot(n, view) * view) : n;
                int kind = (int)floor(i.uv.z);
                half3 color = i.color.rgb;
                half open = kind == 2 && _CarWheel.w > 0.5 ? 0.86 : lerp(0.34, 1.0, i.color.a);   // a tyre turns, so its shade can't be painted on
                half rough = 0.5, shine = 0.04, metal = 0.0;
                half3 glow = 0;
                if (kind == 0)
                {
                    color = SAMPLE_TEXTURE2D(_Livery, sampler_Livery, i.uv.xy).rgb; rough = 0.03; shine = 0.05;
                    if (_CarNumber > 0.5)
                    {
                        // Its number on the nose, in the two digits' own box.
                        float2 at = (i.uv.xy - float2(0.281, 0.772)) / float2(0.038, 0.042) * float2(100, 80);
                        half ink = _CarNumber > 9.5 ? max(Digit(float2(at.x, 80 - at.y), float2(26, 40), 78, floor(_CarNumber / 10.0)), Digit(float2(at.x, 80 - at.y), float2(74, 40), 78, fmod(_CarNumber, 10.0))) : Digit(float2(at.x, 80 - at.y), float2(50, 40), 78, _CarNumber);
                        color = lerp(color, dot(color, 0.33) > 0.35 ? half3(0.03, 0.03, 0.05) : half3(0.88, 0.86, 0.80), ink * step(abs(at.x - 50.0), 60.0) * step(abs(at.y - 40.0), 44.0));
                    }
                    // Hit, the paint is scraped down to the weave.
                    half scrape = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.zy * float2(0.9, 2.6) + i.local.x).g * 0.6 + SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xz * 3.1).r * 0.4;
                    half gone = smoothstep(0.80 - 0.42 * _CarHurt, 0.86 - 0.42 * _CarHurt, scrape) * saturate(_CarHurt * 6.0);
                    color = lerp(color, 0.035, gone); rough = lerp(rough, 0.5, gone);
                }
                else if (kind == 1)
                {
                    // Woven the way the panel faces, so upright walls are not striped.
                    float3 flat = abs(cross(ddx(i.local), ddy(i.local)));
                    float2 w = (flat.x > max(flat.y, flat.z) ? i.local.yz : flat.y > flat.z ? i.local.xz : i.local.xy) * 260.0;
                    half weave = lerp(step(0.5, frac((floor(w.x) + floor(w.y)) * 0.25)), 0.5, saturate(max(fwidth(w.x), fwidth(w.y)) - 0.3));
                    bool plain = max(color.r, max(color.g, color.b)) > 0.12;       // coloured plastic, not weave
                    color = plain ? color : max(color, 0.042) * (0.70 + 0.7 * weave);
                    rough = plain ? 0.3 : 0.22;
                }
                else if (kind == 2 && color.r > 0.5 && _CarWheel.w > 0.5)
                {
                    // The band on its side says which tyre: soft red, hard white, rain blue.
                    color = _CarWheel.w < 1.5 ? half3(0.80, 0.045, 0.03) : _CarWheel.w < 2.5 ? half3(0.80, 0.80, 0.78) : half3(0.03, 0.20, 0.85);
                    rough = 0.6;
                }
                else if (kind == 2 && _CarWheel.w > 0.5)
                {
                    // Worn, it turns grey and grained, then shows its cords; a rain tyre has grooves.
                    float round1 = atan2(i.local.y, i.local.z) / 6.2832 + 0.5, side1 = abs(i.local.x) / 0.35;
                    half top1 = saturate(2.0 * i.local.y * i.local.y / max(dot(i.local.yz, i.local.yz), 0.01) - 0.5);
                    half grain = lerp(SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xy * 2.6).g, SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xz * 2.6).g, top1), tread = smoothstep(0.340, 0.352, length(i.local.yz));
                    rough = lerp(0.50, 0.85, _CarWheel.x);
                    color = lerp(0.040, 0.095 * (0.6 + 0.8 * grain), tread * saturate(_CarWheel.x * 1.2)) * (1.0 + 0.4 * grain);
                    color = lerp(color, half3(0.30, 0.28, 0.24), tread * smoothstep(0.82, 0.97, _CarWheel.x + 0.25 * (grain - 0.5)) * step(0.5, frac(i.local.x * 60.0)));
                    if (_CarWheel.w > 2.5)
                        color *= 1.0 - 0.85 * tread * (1.0 - _CarWheel.x) * max(step(frac(round1 * 26.0 + side1 * 3.0), 0.20), step(abs(side1 - 0.12), 0.012));
                }
                else if (kind == 2) { rough = 0.62; shine = 0.045; color = max(color, 0.042); color *= 1.0 + 0.5 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.xy * float2(3, 1)).g; }
                else if (kind == 3) { rough = 0.3; metal = 1.0; }
                else if (kind == 4) { rough = 1.0; shine = 0.015; color *= 0.75 + 0.5 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xy * 14.0).a; }
                else if (kind == 5) { color = SAMPLE_TEXTURE2D(_Face, sampler_Face, i.uv.xy).rgb; rough = 0.45; shine = 0.03; }
                else if (kind == 6)
                {
                    // Red at the back, and the rev lights: green, red, then blue at the top.
                    half3 rev = i.uv.x < 0.4 ? half3(0.05, 2.2, 0.25) : i.uv.x < 0.75 ? half3(2.6, 0.10, 0.05) : half3(0.25, 0.45, 3.2);
                    bool back = i.color.g < 0.5;
                    glow = back ? half3(3.4, 0.05, 0.03) * max(_CarBrake, step(0.5, frac(_CircuitTime * 4.0)) * max(_CircuitWet, _CircuitNight * 0.6)) : rev * step(i.uv.x, _CarAt.w);
                    color = back ? half3(0.20, 0.01, 0.01) : 0.02;
                }
                else if (kind == 7)
                {
                    glow = SAMPLE_TEXTURE2D(_Rear, sampler_Rear, float2(1.0 - i.uv.x, i.uv.y)).rgb;
                    return half4(glow * (1.0 - _BBEnvDim), 1);
                }
                else if (kind == 8) { rough = 0.2; float ring = frac(atan2(i.local.y, i.local.z) / 6.2832 * 5.0); color *= lerp(lerp(1.0, 2.6, step(ring, 0.18)), 1.3, saturate(_CarAt.z * 0.2)); }
                else if (kind == 9)
                {
                    float2 at = float2(i.uv.x, 1.0 - i.uv.y) * float2(1040, 860);
                    float now = floor(_CarDash.x + 0.5);
                    half ink = Digit(at, float2(520, 270), 400, _CarDash.y);
                    ink = max(ink, now >= 100.0 ? Digit(at, float2(82, 170), 142, floor(now / 100.0)) : 0.0);
                    ink = max(ink, now >= 10.0 ? Digit(at, float2(170, 170), 142, floor(fmod(now, 100.0) / 10.0)) : 0.0);
                    ink = max(ink, Digit(at, float2(258, 170), 142, fmod(now, 10.0)));
                    ink = max(ink, Digit(at, float2(64, 375), 90, _CarRace.y));
                    ink = max(ink, Digit(at, float2(152, 375), 90, _CarRace.w));
                    glow = SAMPLE_TEXTURE2D(_Dash, sampler_Dash, i.uv.xy).rgb + ink * half3(0.87, 0.89, 0.94) + max(Digit(at, float2(958, 170), 140, fmod(_CarRace.x, 10.0)), _CarRace.x > 9.5 ? Digit(at, float2(872, 170), 140, floor(_CarRace.x / 10.0)) : 0.0) * half3(0.91, 0.36, 0.03);
                    if (_CarRace.z >= 0.0)
                    {
                        float gap = min(floor(_CarRace.z * 10.0 + 0.5), 999.0);
                        half to = max(Digit(at, float2(976, 375), 90, fmod(gap, 10.0)), Digit(at, float2(904, 375), 90, floor(fmod(gap, 100.0) / 10.0)));
                        to = max(to, gap >= 100.0 ? Digit(at, float2(852, 375), 90, floor(gap / 100.0)) : 0.0);
                        to = max(to, step(length(at - float2(940, 402)), 7.0));
                        glow += to * half3(0.19, 0.79, 0.27);
                    }
                    // How whole the car is, its fuel, the three parts of the lap, and its tyres.
                    half3 good = half3(0.03, 0.55, 0.15), warn = half3(0.90, 0.36, 0.03), bad = half3(0.85, 0.05, 0.03);
                    if (Inside(at, float2(150, 500), float2(lerp(150.0, 494.0, _CarDash.z), 564)))
                        glow = _CarDash.z > 0.6 ? good : _CarDash.z > 0.35 ? warn : bad;
                    if (Inside(at, float2(666, 500), float2(lerp(666.0, 1000.0, _CarDash.w), 564)))
                        glow = _CarDash.w > 0.25 ? half3(0.10, 0.36, 0.75) : _CarDash.w > 0.12 ? warn : bad;
                    float tyre = floor((at.x - 216.0) / 200.0);
                    float left = tyre < 0.5 ? _CarTyres.x : tyre < 1.5 ? _CarTyres.y : tyre < 2.5 ? _CarTyres.z : _CarTyres.w, from = 216.0 + tyre * 200.0;
                    if (tyre > -0.5 && tyre < 3.5 && Inside(at, float2(from + 6, 742), float2(from + 178, 830)))
                        glow = left < -1.5 ? 0.0 : left < 0.0 ? bad * step(0.5, frac(_CircuitTime * 3.0)) : at.y > lerp(830.0, 742.0, left) ? (left > 0.45 ? good : left > 0.2 ? warn : bad) : glow;
                    float cell = floor((at.x - 30.0) / 326.7);
                    if (Inside(at, float2(30, 612), float2(1010, 699)) && abs(frac((at.x - 30.0) / 326.7) - 0.5) < 0.465)
                    {
                        float mark = cell < 0.5 ? _CarParts.x : cell < 1.5 ? _CarParts.y : _CarParts.z;
                        glow = max(glow, mark > 2.5 ? half3(0.40, 0.07, 0.85) : mark > 1.5 ? half3(0.03, 0.45, 0.13) : mark > 0.5 ? half3(0.55, 0.33, 0.02) : 0.0);
                    }
                    glow *= 1.15;
                    color = 0.01; rough = 0.08; shine = 0.03;
                }
                else if (kind >= 10)
                {
                    half4 made = SAMPLE_TEXTURE2D(_Cockpit, sampler_Cockpit, i.uv.xy);
                    color = made.rgb;
                    rough = kind == 10 ? 0.95 : 0.4;
                    shine = kind == 10 ? 0.02 : 0.04;
                    // Seams, creases and weave stand up by a millimetre or so and catch the light.
                    float2 t = _Cockpit_TexelSize.xy;
                    float2 rise = float2(SAMPLE_TEXTURE2D(_Cockpit, sampler_Cockpit, i.uv.xy + float2(t.x, 0)).a - made.a, SAMPLE_TEXTURE2D(_Cockpit, sampler_Cockpit, i.uv.xy + float2(0, t.y)).a - made.a) / t;
                    float3 px = ddx(i.local), py = ddy(i.local), face = normalize(cross(px, py) + 1e-12);
                    float2 ux = ddx(i.uv.xy), uy = ddy(i.uv.xy);
                    float3 a = cross(py, face), b = cross(face, px);
                    float3 slope = ((a * ux.x + b * uy.x) * rise.x + (a * ux.y + b * uy.y) * rise.y) / (dot(px, a) + 1e-12) * 0.0011;
                    slope *= min(1.0, 1.4 / max(length(slope), 1e-4));
                    n = normalize(n - CircuitTurn(TransformObjectToWorldDir(slope, false)));
                    // Cloth glows a little where you see it edge on.
                    glow = kind == 10 ? color * 0.16 * pow(1.0 - saturate(dot(n, view)), 3.0) * CircuitLight(n, _CarSun, 0) * open : 0;
                }
                if (_CarWheel.y > 0.0 && (kind == 1 || kind == 8))
                {
                    // Hot brakes shine through the wheel.
                    float r = length(i.local.yz), gaps = kind == 1 ? 1.0 : step(0.22, frac(atan2(i.local.y, i.local.z) / 6.2832 * 10.0));
                    glow += lerp(half3(1.6, 0.10, 0.01), half3(4.5, 1.7, 0.30), _CarWheel.y) * _CarWheel.y * smoothstep(0.09, 0.13, r) * (1.0 - smoothstep(0.185, 0.215, r)) * lerp(gaps, 0.8, saturate(_CarAt.z * 0.2));
                }
                half lamp = CircuitPool(_CarAt.x + dot(i.p - eye, _CircuitWay.xyz) * 0.0, _CarAt.y);
                half3 light = CircuitLight(n, _CarSun, lamp) * open;
                // Water beads on the paint and softens it.
                float3 nn = n;
                if (kind == 0 || kind == 1)
                {
                    half2 bead = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xz * 5.0 + i.local.y).rg - 0.5;
                    nn = normalize(n + float3(bead.x, 0, bead.y) * 0.22 * _CircuitWet);
                }
                half glance = pow(1.0 - saturate(dot(nn, view)), 5.0);
                half3 mirror = CircuitMirror(reflect(-view, nn), rough) * saturate(open * 1.5);
                half3 tint = lerp(shine.xxx, color, metal);
                half3 lit = color * (1.0 - metal) * light + mirror * (tint + (1.0 - rough) * (0.75 - tint * 0.75) * glance + (kind == 2 ? 0.05 : 0.0) * glance) * (1.0 - rough * 0.6);
                float gleam = saturate(dot(reflect(-view, nn), k_Sun));
                lit += half3(1.0, 0.9, 0.72) * (pow(gleam, lerp(900.0, 14.0, sqrt(rough))) * lerp(5.0, 0.12, sqrt(rough)) + (kind == 0 ? 0.10 * pow(gleam, 24.0) : 0.0)) * _CarSun * CircuitDay() * saturate(open * 1.6);
                return half4(CircuitFinish(lit + glow, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
