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
                half4 _Fur, _Tips, _Bare, _Iris, _Seen; float4 _Lag; float _Glow, _Crack, _Long, _Fine, _Shell, _Pupil, _Own;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half4 skin : COLOR; float3 rest : TEXCOORD0; half3 normal : TEXCOORD1; float3 at : TEXCOORD2; float2 eye : TEXCOORD3; float3 world : TEXCOORD4; };
            Varyings vert(float4 p : POSITION, half3 n : NORMAL, half4 skin : COLOR, float2 eye : TEXCOORD0, float3 rest : TEXCOORD1)
            {
                Varyings o;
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
                o.rest = rest;
                o.eye = eye;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 grain = SAMPLE_TEXTURE3D(_Strands, sampler_Strands, i.rest * _Fine);
                half4 wide = SAMPLE_TEXTURE3D(_Strands, sampler_Strands, i.rest * _Fine * 0.13);
                half bare = smoothstep(0.35, 0.65, i.skin.g + (wide.g - 0.5) * 0.25);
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
                half shine = 0.10 * bare, gloss = 14.0, glow = 0;
                half kind = i.skin.a;
                if (kind > 0.1)
                {
                    bare = 1; furry = 0;
                    if (kind < 0.3)
                    {
                        // An eye: white, a wide dark pupil, and at the front only.
                        float r = length(i.eye);
                        half pupil = 1.0 - smoothstep(_Pupil - 0.03, _Pupil + 0.03, r);
                        base = lerp(_Iris.rgb, _Glow > 0 ? half3(1, 0.85, 0.6) : half3(0.006, 0.006, 0.007), _Glow > 0 ? pupil * 0.6 : pupil);
                        glow = _Glow * (_Glow > 0 ? 0.35 + 0.65 * smoothstep(1.0, 0.2, r) : 0);
                        shine = 1.0; gloss = 160.0; open = max(open, 0.9);
                    }
                    else if (kind < 0.5) { base = _Bare.rgb * 0.82; shine = 0.12; open = 1; }
                    else if (kind < 0.7) { base = half3(0.10, 0.012, 0.016); shine = 0.25; gloss = 40; open = min(open, 0.55); }
                    else if (kind < 0.9) { base = _Glow > 0 ? half3(0.62, 0.50, 0.28) : half3(0.86, 0.83, 0.74); shine = 0.5; gloss = 60; open = 0.8; }
                    else { base = half3(0.62, 0.13, 0.15); shine = 0.4; gloss = 40; open = 0.7; }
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
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
