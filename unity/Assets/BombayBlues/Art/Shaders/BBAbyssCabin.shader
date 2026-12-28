// Inside Jugnu: painted metal, rubber and brass lit by the sea through the glass, the instruments and one small lamp
// behind your head. uv0 is a dial's face (-1..1) when uv1.x > 0: 1 a needle dial, 2 the sonar; uv1.y is its reading.
Shader "BombayBlues/Abyss Cabin"
{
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
            #include "Abyss.hlsl"
            float4x4 _AbyssCabin; // world to cabin
            half4 _AbyssLevels;   // x = the cabin's own lamp, y = the instruments
            struct Attributes { float4 p : POSITION; float3 n : NORMAL; half4 color : COLOR; float2 a : TEXCOORD0; float2 b : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float4 what : TEXCOORD2; float3 c : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.p = TransformObjectToWorld(v.p.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color; o.what = float4(v.a, v.b);
                o.c = mul(_AbyssCabin, float4(o.p, 1)).xyz;
                return o;
            }
            half3 Dial(float2 q, float kind, float value, out half cover)
            {
                float r = length(q), w = fwidth(r) + 0.004;
                cover = 1.0;
                half3 ink = half3(0.10, 0.80, 0.66);
                half3 face = half3(0.004, 0.010, 0.012);
                if (kind > 1.5)
                {
                    float spin = frac(_AbyssTime * 0.22), turn = frac(atan2(q.x, q.y) / 6.2832 - spin);
                    face += ink * pow(1.0 - turn, 5.0) * 0.20 * step(r, 0.94);
                    float ring = abs(frac(r * 3.0 + 0.5) - 0.5) / 3.0;
                    face += ink * 0.22 * (1.0 - smoothstep(0.0, w * 1.3, ring)) + ink * 0.12 * (1.0 - smoothstep(0.0, w, min(abs(q.x), abs(q.y))));
                    // Echoes: walls either side, and something long ahead.
                    half4 g = AbyssTextureLow(q * 0.35 + value);
                    half echo = smoothstep(0.50, 0.62, g.a) * smoothstep(0.30, 0.55, abs(q.x + 0.25 * q.y)) * step(r, 0.93);
                    float bend = q.x - 0.16 * sin(q.y * 7.0) - 0.05;
                    half longOne = value > 0.5 ? (1.0 - smoothstep(0.018, 0.045, abs(bend))) * step(0.24, q.y) * step(q.y, 0.80) : 0.0;
                    face += (ink * echo * 0.55 + half3(1.0, 0.45, 0.12) * longOne * 1.6) * (0.25 + 0.75 * (1.0 - turn));
                    return face;
                }
                float angle = atan2(q.x, q.y) / 6.2832; // 0 at the top
                float s = angle / 0.76 + 0.5;
                half on = step(0.0, s) * step(s, 1.0);
                half band = smoothstep(0.70, 0.70 + w, r) * (1.0 - smoothstep(0.84, 0.84 + w, r)) * on;
                half3 tint = lerp(half3(1.0, 0.28, 0.10), ink, smoothstep(0.18, 0.34, value));
                face += band * (s < value ? tint * 0.95 : ink * 0.07);
                float tick = abs(frac(s * 10.0 + 0.5) - 0.5) / 10.0 * 4.8 * r;
                face += ink * 0.6 * (1.0 - smoothstep(0.010, 0.010 + w, tick)) * step(0.88, r) * step(r, 0.96) * on;
                return face;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 view = normalize(eye - i.p);
                float3 n = normalize(i.n);
                if (dot(n, view) < 0.0) n = -n;
                float3 side = abs(n);
                float2 uv = side.y > max(side.x, side.z) ? i.c.xz : side.x > side.z ? i.c.zy : i.c.xy;
                half4 near = AbyssTexture(uv * 2.7), wide = AbyssTexture(uv * 0.6);
                if (i.what.z < 0.5)
                {
                    float3 u = normalize(cross(n, abs(n.y) > 0.9 ? float3(1, 0, 0) : float3(0, 1, 0)));
                    n = normalize(n + (u * (near.r - 0.5) + cross(n, u) * (near.g - 0.5)) * 0.045);
                }
                float depth = -eye.y;
                half worn = smoothstep(0.80, 0.92, near.a * 0.55 + wide.a * 0.5) * step(0.15, i.color.a) * 0.35;
                half3 own = lerp(i.color.rgb * (0.90 + 0.12 * wide.a), half3(0.30, 0.27, 0.23), worn * 0.45);
                half gloss = i.color.a;
                // The sea lights what faces the glass.
                half ahead = saturate(i.c.z * 1.4 + 0.25);
                half3 light = AbyssSea(normalize(n + float3(0, 0.35, 0)), depth) * (0.8 + 1.7 * ahead) + AbyssDown(depth) * saturate(dot(n, k_AbyssSun)) * 0.35 * ahead;
                float3 c = i.c;
                float3 cn = mul((float3x3)_AbyssCabin, n);
                float3 toLamp = float3(0.10, 0.62, -0.25) - c;
                float lampFar = dot(toLamp, toLamp);
                toLamp /= sqrt(lampFar);
                half3 warm = half3(1.0, 0.52, 0.22) * _AbyssLevels.x / (0.25 + lampFar);
                light += warm * saturate(dot(cn, toLamp));
                float3 toDash = float3(0.0, -0.30, 0.50) - c;
                float dashFar = dot(toDash, toDash);
                light += half3(0.20, 0.80, 0.72) * _AbyssLevels.y * 0.030 / (0.02 + dashFar) * (0.3 + 0.7 * saturate(dot(cn, toDash / sqrt(dashFar))));
                float3 to;
                light += half3(0.9, 0.95, 0.9) * min(_AbyssLampAt.w, 3.0) * 0.012 * ahead;
                float3 back = reflect(-view, n);
                half fresnel = 0.05 + 0.95 * pow(1.0 - saturate(dot(n, view)), 5.0);
                half3 shine = AbyssSea(back, depth) * (fresnel + 0.25) * gloss * (0.9 + 0.2 * near.a) * 1.6;
                float3 cb = mul((float3x3)_AbyssCabin, back);
                shine += warm * pow(saturate(dot(cb, toLamp)), 40.0) * gloss * 1.4;
                half3 color = own * light + shine;
                if (i.what.z > 0.5)
                {
                    half cover;
                    color = Dial(i.what.xy, i.what.z, i.what.w, cover) * (0.22 + 0.42 * _AbyssLevels.y) + shine * 0.25;
                }
                return AbyssFinish(color);
            }
            ENDHLSL
        }
    }
}
