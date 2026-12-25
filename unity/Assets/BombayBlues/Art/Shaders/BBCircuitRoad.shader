// The road and the ground beside it. uv0 = metres round the circuit and across it (right +); uv1.x = where the racing
// line runs, uv1.y = which edge has a kerb; colour r = sun let through, g = gravel, b = plain ground far from the track,
// a = 0 where it is paved from wall to wall (streets, the pits).
Shader "BombayBlues/Circuit Road"
{
    Properties { [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {}  _Length ("Once round (m)", Float) = 4000  _Pits ("The pits: from, how long, how far out", Vector) = (0,0,12.5,0) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Length;
                float4 _Pits;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float4 at : TEXCOORD1; half4 mark : TEXCOORD2; };
            Varyings vert(float4 positionOS : POSITION, float2 uv0 : TEXCOORD0, float2 uv1 : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.p = CircuitPlace(world);
                o.at = float4(uv0, uv1);
                o.mark = color;
                return o;
            }
            half Band(float x, float from, float to, float soft) { return smoothstep(from - soft, from + soft, x) * (1.0 - smoothstep(to - soft, to + soft, x)); }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = CircuitEye();
                float3 view = normalize(eye - i.p);
                float range = distance(eye, i.p);
                float2 q = i.p.xz;
                float2 slide = _CircuitVelocity.xz / 75.0;
                half4 big = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.011);
                half4 mid = CircuitTexture(q * 0.09, slide * 0.09);
                half4 fine = CircuitTexture(q * 0.55, slide * 0.55);
                float s = i.at.x, x = i.at.y, a = abs(x);
                float wide = fwidth(x) * 0.7 + 0.01;
                float run = fwidth(s) * 0.7 + abs(dot(_CircuitVelocity.xyz, _CircuitWay.xyz)) / 150.0 + 0.01;
                half road = (1.0 - smoothstep(6.5 - wide, 6.5 + wide, a)) * (1.0 - i.mark.b);
                // Grass, mown in stripes, with worn edges; gravel in the traps.
                half stripe = smoothstep(0.48, 0.52, abs(frac(s / 22.0) - 0.5) * 2.0) * (1.0 - i.mark.b);
                half3 grass = lerp(_CircuitGround.rgb, _CircuitDry.rgb, saturate(big.b * 0.9 + mid.r * 0.5 - 0.35)) * (0.55 + 0.9 * fine.a) * (0.88 + 0.24 * stripe);
                half3 stones = _CircuitStones.rgb * (0.50 + 0.95 * fine.r) * (0.85 + 0.3 * mid.g);
                half trap = smoothstep(0.42, 0.58, i.mark.g + (mid.b - 0.5) * 0.2);
                half3 color = lerp(grass, stones, trap);
                half street = 1.0 - i.mark.a;
                color = lerp(color, half3(0.135, 0.132, 0.130) * (0.74 + 0.50 * fine.a) * (0.80 + 0.40 * mid.g), street);
                // Kerbs: red and cream blocks, worn grey by tyres; then a strip of painted tarmac.
                half edge = i.at.w * sign(x) > 0.25 ? 1.0 : 0.0;
                half kerb = Band(a, 6.5, 7.75, wide) * edge * (1.0 - i.mark.b);
                half block = smoothstep(-run, run, abs(frac(s / 3.2) - 0.5) * 3.2 - 0.8);
                half3 paint = lerp(half3(0.62, 0.050, 0.030), half3(0.78, 0.76, 0.70), lerp(block, 0.5, saturate(run * 0.8 - 0.2)));
                half strip = Band(a, 7.75, 9.6, wide) * edge * (1.0 - i.mark.b);
                color = lerp(color, half3(0.035, 0.17, 0.105) * (0.7 + 0.6 * mid.a), strip);
                color = lerp(color, paint * (0.62 + 0.55 * mid.a), kerb);
                // Tarmac: patches laid at different times, grain, and the black groove of the racing line.
                half patch1 = CircuitHash(floor(float2(s / 74.0, x > 0.0 ? 1.0 : 0.0)));
                half3 tar = half3(0.118, 0.116, 0.118) * (0.80 + 0.26 * patch1) * (0.70 + 0.62 * fine.a) * (0.84 + 0.34 * mid.g);
                float line1 = x - i.at.z;
                half groove = exp(-line1 * line1 / 3.4) * (0.72 + 0.28 * mid.b) + 0.35 * exp(-line1 * line1 / 12.0);
                tar *= 1.0 - 0.52 * saturate(groove);
                // Rubber laid down along the way cars go, the join between two strips of tarmac, and where it was cut and relaid.
                half4 streak = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2(s * 0.004, x * 0.31));
                half4 scuff = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2(s * 0.017, line1 * 0.85));
                tar *= 0.78 + 0.44 * streak.g;
                tar *= 1.0 - 0.55 * smoothstep(0.56, 0.74, scuff.r) * exp(-line1 * line1 / 7.0);
                tar *= 1.0 - 0.45 * (1.0 - smoothstep(0.03, 0.05 + wide, abs(x + 0.4)));
                tar *= 1.0 - 0.40 * (1.0 - smoothstep(0.04, 0.06 + run, abs(frac(s / 74.0) - 0.5) * 74.0 - 0.0));
                half white = Band(a, 6.18, 6.34, wide);
                // The start: a chequered line and the boxes behind it.
                float back = _Length - s;
                float row = back / 8.0, box = frac(row) * 8.0, side = fmod(floor(row), 2.0) < 0.5 ? 3.1 : -3.1;
                half grid = step(back, 178.0) * step(2.0, back) * saturate(Band(box, 0.9, 1.08, run) * Band(x - side, -1.3, 1.3, wide) + Band(box, 0.9, 2.6, run) * (Band(x - side, -1.36, -1.20, wide) + Band(x - side, 1.20, 1.36, wide)));
                half2 square = frac(float2(s, x) / 1.0) - 0.5;
                half flag = step(s, 1.0) * step(0.0, square.x * square.y);
                white = saturate(max(white, max(grid, flag * road)));
                tar = lerp(tar, half3(0.74, 0.73, 0.70) * (0.75 + 0.35 * mid.a), white * 0.92);
                color = lerp(color, tar, road);

                // The pits: a line between the lane and the boxes, each box's outline and the line to stop on, and where 80 begins and ends.
                float along1 = frac((s - _Pits.x) / _Length + 1.0) * _Length, out1 = -x - _Pits.z;
                if (along1 < _Pits.y && out1 > 0.0)
                {
                    float box1 = (frac((along1 - _Pits.y * 0.5) / 12.0 + 0.5) - 0.5) * 12.0, which = abs(along1 - _Pits.y * 0.5);
                    half boxes = step(which, 66.0);
                    float in1 = out1 - 7.8;
                    half lines = boxes * saturate(Band(abs(box1), 3.45, 3.62, run) * Band(in1, -1.45, 1.45, wide) + Band(abs(in1), 1.30, 1.45, wide) * Band(box1, -3.6, 3.6, run) + Band(out1, 5.55, 5.70, wide));
                    half stop = boxes * Band(box1, 2.55, 2.95, run) * Band(in1, -1.3, 1.3, wide);
                    half limit = Band(abs(which - (_Pits.y * 0.5 - 55.0)), -1.0, 0.25, run) * step(out1, 11.4);
                    color = lerp(color, half3(0.74, 0.73, 0.70) * (0.75 + 0.35 * mid.a), saturate(lines + limit) * 0.9);
                    color = lerp(color, half3(0.80, 0.42, 0.03) * (0.75 + 0.35 * mid.a), stop * 0.95);
                }
                half paved = saturate(road + kerb + strip + street);
                half lamp = i.mark.b > 0.5 ? 0.05 : CircuitPool(s, x) * (1.0 - smoothstep(14.0, 34.0, a));
                float3 n = float3(0, 1, 0);
                half sun = saturate(i.mark.r + (mid.r - 0.5) * 1.1 * i.mark.r * (1.0 - i.mark.r) * 4.0);
                half wet = _CircuitWet;
                // Wet, everything goes darker, and water lies in the low places and off the line the cars have dried.
                half pool = smoothstep(0.42, 0.66, big.g * 0.55 + mid.a * 0.45 + 0.12 * (1.0 - groove)) * paved;
                color *= lerp(1.0, lerp(0.62, 0.40, paved), wet);
                half3 lit = color * CircuitLight(n, sun, lamp);
                half gloss = lerp(0.05 * paved, paved * (0.45 + 0.55 * pool), wet);
                if (gloss > 0.01)
                {
                    float2 ripple = (fine.rg - 0.5) * lerp(0.10, 0.035, pool) + (mid.rg - 0.5) * 0.05;
                    float3 nn = normalize(float3(ripple.x, 1.0, ripple.y));
                    float glance = pow(1.0 - saturate(dot(view, nn)), 4.0);
                    float3 r = reflect(-view, nn);
                    r.y = abs(r.y);
                    half3 seen = CircuitMirror(r, lerp(0.75, 0.35, wet));
                    lit = lerp(lit, seen, saturate((0.03 + 0.92 * glance) * gloss));
                    // Lamps smear towards you on a wet road.
                    float near = (frac((s + 9.0) / k_LampEvery) - 0.5) * k_LampEvery;
                    half smear = exp(-pow((x - k_LampSide * 0.52) / 1.3, 2.0)) * exp(-near * near / 190.0) + exp(-pow((x + k_LampSide * 0.52) / 1.3, 2.0)) * exp(-near * near / 190.0);
                    lit += half3(1.0, 0.93, 0.80) * smear * wet * _CircuitNight * (0.5 + pool) * 0.9;
                }
                // The sun's glare off dry tarmac ahead of you.
                lit += half3(1.0, 0.85, 0.62) * pow(saturate(dot(reflect(-view, n), k_Sun)), 14.0) * 0.20 * sun * road * CircuitDay();
                return half4(CircuitFinish(lit, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
