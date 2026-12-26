// A monkey's or a monster's skin and fur, eyes, teeth and all. Fur is the same body drawn again a little further out,
// each time with thinner strands (_Shell 0..1); it hangs with gravity and trails behind what the body does.
Shader "BombayBlues/Hunter Fur"
{
    Properties
    {
        _Fur ("Fur", Color) = (0.04, 0.62, 0.05, 1)
        _Tips ("Fur at its tips", Color) = (0.25, 0.9, 0.2, 1)
        _Bare ("Bare skin", Color) = (0.27, 0.25, 0.235, 1)
        _Iris ("Eyes", Color) = (0.94, 0.94, 0.9, 1)
        _Glow ("Eyes glow", Float) = 0
        _Crack ("Cracked skin", Range(0, 1)) = 0
        _Long ("Fur length, metres", Float) = 0.022
        _Fine ("Blocks of fur per metre", Float) = 8.5
        _Shell ("Shell", Range(0, 1)) = 0
        _Seen ("Colour when seen through", Color) = (0.1, 0.8, 1, 1)
        [NoScaleOffset] _Strands ("Strands", 3D) = "" {}
        _Lag ("Trails", Vector) = (0, 0, 0, 0)
        _Pupil ("Pupil", Float) = 0.5
        _Own ("Own body", Float) = 0
        _Stone ("No fur at all: marble", Range(0, 1)) = 0
        _Cells ("Pieces still there, a bit each", Float) = 1023
        _Feel ("Tears, red eyes, size", Vector) = (0, 0, 1, 0)
        _EyeAt ("Right eye at rest", Vector) = (0, 0, 0, 0)
        _Fade ("How far gone", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            TEXTURE3D(_Strands); SAMPLER(sampler_Strands);
            CBUFFER_START(UnityPerMaterial)
                half4 _Fur, _Tips, _Bare, _Iris, _Seen; float4 _Lag; float _Glow, _Crack, _Long, _Fine, _Shell, _Pupil, _Own, _Cells, _Stone; float4 _Feel, _EyeAt; float _Fade;
            CBUFFER_END
            // Marks: where at rest and how wide; how bloody, how deep, how bruised, how far the blood has run.
            float4 _Wound[12], _Deep[12];
            // A piece is drawn while it is there; a raw end only while its own piece is there and the next one isn't.
            bool Gone(float cell)
            {
                int c = (int)(cell + 0.5), all = (int)(_Cells + 0.5), own = c & 15, next = c >> 4;
                return ((all >> own) & 1) == 0 || next < 15 && ((all >> next) & 1) == 1;
            }
            struct Varyings { float4 positionCS : SV_POSITION; half4 skin : COLOR; float3 rest : TEXCOORD0; half3 normal : TEXCOORD1; float3 at : TEXCOORD2; float2 eye : TEXCOORD3; float3 world : TEXCOORD4; half3 hurt : TEXCOORD5; nointerpolation half kind : TEXCOORD6; };
            Varyings vert(float4 p : POSITION, half3 n : NORMAL, half4 skin : COLOR, float2 eye : TEXCOORD0, float4 rest : TEXCOORD1)
            {
                Varyings o = (Varyings)0;
                if (Gone(rest.w))
                    return o;
                float3 world = TransformObjectToWorld(p.xyz);
                half3 normal = normalize(TransformObjectToWorldNormal(n));
                float grown = _Shell * _Long * skin.b * (1.0 - skin.g);
                // Combed down, and late: the further out, the more it hangs and trails.
                float3 comb = float3(0, -0.55, 0) + _Lag.xyz * 1.6;
                float3 way = normalize(normal + (comb - normal * dot(comb, normal)) * _Shell * 0.9);
                o.world = world + way * grown;
                o.positionCS = TransformWorldToHClip(o.world);
                o.at = HunterPlace(o.world);
                o.normal = normal;
                o.skin = skin;
                o.kind = skin.a;
                o.rest = rest.xyz;
                // Worked out at the corners: twelve marks cost a phone next to nothing here.
                for (int m = 0; m < 12; m++)
                {
                    if (_Wound[m].w <= 0.0)
                        continue;
                    float3 off = rest.xyz - _Wound[m].xyz;
                    half spot = saturate(1.5 - length(off) / _Wound[m].w);
                    // Blood runs down from it, in time.
                    float3 down = float3(off.x * 1.5, off.y > 0.0 ? off.y : off.y / (1.0 + 3.0 * _Deep[m].w), off.z * 1.5);
                    half wet = saturate(1.5 - length(down) / (_Wound[m].w * 1.35));
                    o.hurt = max(o.hurt, half3(wet * _Deep[m].x, spot * _Deep[m].y, spot * _Deep[m].z));
                }
                o.eye = eye;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Grains of it go missing, not a mist: a phone draws that for nothing. Seen through, it shows whole.
                if (_Fade > 0.0)
                    clip(frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(0.06711056, 0.00583715)))) - _Fade * (1.0 - HunterSeen(i.at).x));
                half4 grain = SAMPLE_TEXTURE3D(_Strands, sampler_Strands, i.rest * _Fine);
                half4 wide = SAMPLE_TEXTURE3D(_Strands, sampler_Strands, i.rest * _Fine * 0.13);
                half bare = max(_Stone, smoothstep(0.35, 0.65, i.skin.g + (wide.g - 0.5) * 0.25));
                half furry = 1.0 - bare;
                if (_Shell > 0.001)
                    clip(grain.r * furry * saturate(i.skin.b * 1.4) - _Shell * 0.92 - 0.02);
                half3 n = normalize(i.normal);
                float3 to = GetCameraPositionWS() - i.world;
                float range = length(to);
                half3 eye = to / max(range, 1e-3);
                half open = i.skin.r;
                // Locks: patches a little lighter and darker, tips caught by the light, roots in shade.
                half3 fur = lerp(_Fur.rgb * 0.75, _Tips.rgb, saturate(wide.g * 2.0 - 0.75) * 0.55 + 0.35 * _Shell * grain.b);
                fur *= lerp(0.30, 1.25, _Shell) * (0.62 + 0.76 * grain.b);
                half3 skin = _Bare.rgb * (0.90 + 0.20 * wide.g);
                half crack = smoothstep(0.02, 0.07, abs(wide.a - 0.5)) ;
                skin *= lerp(1.0, 0.22 + 0.78 * crack, _Crack);
                half3 base = lerp(fur, skin, bare);
                half wetness = 0;
                // Bruise, blood, cut, bone: ragged at the edges.
                half ragged = (wide.b - 0.5) * 0.55 + (grain.g - 0.5) * 0.35;
                half bruise = smoothstep(0.15, 0.9, i.hurt.z + ragged * 0.4) * (1.0 - 0.6 * furry);
                bruise *= 0.8 * (1.0 - _HunterToys);
                base = lerp(base, half3(0.17, 0.035, 0.12) * (0.7 + 0.6 * wide.b), bruise);
                half blood = smoothstep(0.30, 0.44, i.hurt.x * (1.0 + 0.9 * ragged) + ragged * 1.5 * saturate(i.hurt.x * 5.0));
                base = lerp(base, half3(0.075, 0.002, 0.003) * (0.45 + 1.1 * wide.b), blood * 0.95 * (1.0 - _HunterToys));
                wetness = blood * (1.0 - _HunterToys);
                half cut = smoothstep(0.42, 0.52, i.hurt.y + ragged * saturate(i.hurt.y * 5.0));
                base = lerp(base, HunterFlesh(0.4, wide.b, 1), cut);
                base = lerp(base, half3(0.80, 0.74, 0.60), smoothstep(0.98, 1.06, i.hurt.y + ragged * 0.6) * (1.0 - _HunterToys));
                half shine = 0.10 * bare + 0.30 * wetness, gloss = lerp(14.0, 70.0, wetness), glow = 0;
                // Where skin runs into the mouth the numbers between the two mean nothing: it is one or the other.
                half kind = abs(i.skin.a - i.kind) < 0.01 ? i.skin.a : i.skin.a > 0.3 ? 0.6 : 0.0;
                if (kind > 0.1)
                {
                    bare = 1; furry = 0;
                    if (kind < 0.3)
                    {
                        // An eye: white, a wide dark pupil, and at the front only.
                        float r = length(i.eye);
                        half pupil = 1.0 - smoothstep(_Pupil - 0.03, _Pupil + 0.03, r);
                        half3 white = _Iris.rgb;
                        if (_Glow <= 0)
                            white = lerp(white, half3(0.72, 0.10, 0.07), _Feel.y * saturate(r * 1.1 - 0.25) * (0.35 + 0.9 * smoothstep(0.42, 0.62, wide.b)));
                        base = lerp(white, _Glow > 0 ? half3(1, 0.85, 0.6) : half3(0.006, 0.006, 0.007), _Glow > 0 ? pupil * 0.6 : pupil);
                        // A painted spark in the pupil: with it an eye is alive.
                        if (_Glow <= 0)
                            base = lerp(base, 0.95, smoothstep(0.30, 0.20, length(i.eye / max(_Pupil, 0.1) - float2(0.30, 0.36))));
                        glow = _Glow * (_Glow > 0 ? 0.35 + 0.65 * smoothstep(1.0, 0.2, r) : 0);
                        shine = 1.0; gloss = 160.0; open = max(open, 0.9);
                    }
                    else if (kind < 0.5) { base = lerp(_Bare.rgb * 0.82, half3(0.17, 0.035, 0.12), bruise); shine = 0.12; open = 1; }
                    else if (kind < 0.7) { base = half3(0.10, 0.012, 0.016); shine = 0.25; gloss = 40; open = min(open, 0.55); }
                    else if (kind < 0.85) { base = _Glow > 0 ? half3(0.62, 0.50, 0.28) : half3(0.86, 0.83, 0.74) * (1.0 - 0.55 * smoothstep(0.42, 0.49, abs(frac(i.rest.x / 0.0178 + 0.5) - 0.5))); shine = 0.5; gloss = 60; open = 0.8; base = lerp(base, half3(0.20, 0.006, 0.006), blood * 0.8 * (1.0 - _HunterToys)); }
                    else if (kind < 0.95)
                    {
                        // A raw end: bone in the middle, flesh in rings, skin at the rim.
                        float r = length(i.eye);
                        base = lerp(HunterFlesh(r, wide.b * 0.6 + grain.b * 0.5, 1), half3(0.82, 0.76, 0.62), smoothstep(0.24, 0.17, r + ragged * 0.12) * (1.0 - _HunterToys));
                        shine = 0.7 * (1.0 - _HunterToys); gloss = 45; open = 0.85; n = normalize(n + (half3(grain.b, wide.b, grain.g) - 0.5) * 0.7);
                    }
                    else { base = half3(0.62, 0.13, 0.15); shine = 0.4; gloss = 40; open = 0.7; }
                }
                // Tears: two wet lines down the cheeks, with a drop that slides.
                if (_Feel.x > 0.01 && kind < 0.1)
                {
                    float2 q = float2(abs(i.rest.x) - abs(_EyeAt.x) - 0.010 * sin(i.rest.y * 60.0), _EyeAt.y - i.rest.y) / _Feel.z;
                    half line_ = saturate(1.6 - 1.6 * abs(q.x) / (0.024 + 0.006 * sin(q.y * 80.0 - _Time.y * 9.0))) * smoothstep(0.03, 0.06, q.y) * smoothstep(0.06 + 0.20 * _Feel.x, 0.02 + 0.16 * _Feel.x, q.y) * step(0.0, i.rest.z);
                    half drop = saturate(1.0 - length(float2(q.x, q.y - 0.05 - 0.17 * frac(_Time.y * 0.55 + (i.rest.x > 0.0 ? 0.4 : 0.0)))) / 0.022) * step(0.0, i.rest.z);
                    half wet = saturate(line_ + 1.4 * drop) * _Feel.x;
                    base = lerp(base, base * 0.35 + half3(0.34, 0.52, 0.66), wet * 0.85);
                    shine += wet * 1.3; gloss = lerp(gloss, 110.0, wet);
                }
                half3 light = HunterLight(i.at, normalize(n + eye * 0.15 * furry));
                half3 color = base * light * lerp(0.25, 1.0, open);
                half3 h = normalize(eye + normalize(_HunterSun.xyz + half3(0, 0.6, 0)));
                color += light * shine * pow(saturate(dot(n, h)), gloss) * open;
                // Light through the ends of the fur along the edge.
                half edge = pow(1.0 - saturate(dot(n, eye)), 3.0);
                color += _Tips.rgb * light * edge * furry * (0.20 + 0.5 * _Shell) * open;
                color += _Iris.rgb * glow;
                half2 seen = HunterSeen(i.at);
                if (seen.x > 0.01)
                {
                    half3 glass = _Seen.rgb * (0.10 + 1.6 * pow(1.0 - saturate(dot(n, eye)), 2.0)) + (kind > 0.1 && kind < 0.3 ? 0.8 : 0);
                    color = lerp(color, glass, seen.x);
                }
                return HunterFinish(color, range);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Cells;
            float4 vert(float4 p : POSITION, float4 rest : TEXCOORD1) : SV_POSITION
            {
                int c = (int)(rest.w + 0.5), all = (int)(_Cells + 0.5), next = c >> 4;
                return ((all >> (c & 15)) & 1) == 0 || next < 15 && ((all >> next) & 1) == 1 ? float4(0, 0, 0, 0) : TransformObjectToHClip(p.xyz);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
