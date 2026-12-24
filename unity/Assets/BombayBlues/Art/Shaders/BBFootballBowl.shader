// GFC's stadium and the sky over it. uv1.x = what: 0 lit by the floodlights, 1 crowd, 2 a band of light,
// 3 a running board, 4 sky, 5 goal net.
Shader "BombayBlues/Football Bowl"
{
    Properties
    {
        _Home ("Home colour", Color) = (1, 0.4, 0.1, 1)
        _Away ("Away colour", Color) = (0.1, 0.7, 0.6, 1)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Home, _Away; float4 _Planet;
            CBUFFER_END
            float _PulseTime;
            half _BBEnvDim, _Cheer;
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
            half Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 4375.5453); }
            half Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }
            half3 Sky(float3 d)
            {
                half3 color = lerp(half3(0.10, 0.17, 0.42), half3(0.02, 0.03, 0.13), saturate(d.y * 1.3));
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
                return color;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 color = i.color;
                if (i.kind > 4.5)
                {
                    float2 g = abs(frac(i.uv) - 0.5);
                    // Too fine to draw from far away: thinned to a mist of dots there instead of shimmering.
                    float thin = fwidth(i.uv.x) + fwidth(i.uv.y);
                    half net = max(g.x, g.y) + min(0.05, thin * 0.05);
                    float2 dot2 = fmod(floor(i.positionCS.xy), 2.0);
                    clip(thin > 0.55 ? 0.5 - dot2.x - dot2.y : net - 0.47);
                    color = half3(0.62, 0.72, 0.85);
                }
                else if (i.kind > 3.5)
                    color = Sky(normalize(i.at));
                else if (i.kind > 2.5)
                {
                    float x = i.uv.x - _PulseTime * 1.4;
                    half chevron = step(0.5, frac(x * 0.5 + abs(i.uv.y - 0.5) * 0.8));
                    half team = step(0.5, frac(x / 24.0));
                    color = lerp(_Home.rgb, _Away.rgb, team) * (0.25 + 0.95 * chevron) + 0.05;
                }
                else if (i.kind > 1.5)
                    color = i.color * (1.0 + 0.25 * _Cheer);
                else if (i.kind > 0.5)
                {
                    // People as an animated film draws a crowd: rows of heads and shirts, some up and waving.
                    float2 c = i.uv; c.x += 0.5 * step(0.5, frac(c.y * 0.5));
                    float2 id = floor(c), f = frac(c) - 0.5;
                    half who = Hash(id), hop = saturate(sin(_PulseTime * (5.0 + who * 3.0) + who * 40.0)) * (0.06 + 0.22 * _Cheer);
                    f.y -= hop;
                    half small = saturate(fwidth(i.uv.x) * 1.5);
                    half head = step(length((f - float2(0, 0.20)) * float2(1.0, 0.85)), 0.15);
                    half shirt = step(length((f - float2(0, -0.26)) * float2(0.85, 0.75)), 0.29);
                    half3 cloth = who < 0.42 ? _Home.rgb : who < 0.72 ? _Away.rgb : who < 0.86 ? half3(0.85, 0.88, 0.95) : half3(0.28, 0.30, 0.45);
                    half3 face = lerp(half3(0.36, 0.22, 0.16), half3(0.86, 0.62, 0.48), Hash(id + 3.0));
                    half3 person = lerp(lerp(half3(0.05, 0.06, 0.11), cloth * 0.62, shirt), face * 0.8, head);
                    color = lerp(person, cloth * 0.40 + 0.04, small);
                    color = lerp(color, half3(0.05, 0.06, 0.11), step(Hash(id + 11.0), 0.06) * 0.8);
                    // The stands sit in half dark and cool, so the pitch and the light on it are what you look at.
                    color = lerp(dot(color, half3(0.3, 0.6, 0.1)).xxx, color, 0.75) * half3(0.40, 0.44, 0.58) * i.color;
                    // Phones held up, twinkling.
                    color += step(0.988, Hash(id + 21.0 + floor(_PulseTime * 1.5))) * step(length(f), 0.12) * 1.3;
                }
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
