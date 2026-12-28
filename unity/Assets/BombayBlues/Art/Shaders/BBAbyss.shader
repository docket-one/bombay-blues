// Everything solid out in the water. Vertex colour is its own colour, alpha how open it is to light. uv0.x sways it,
// uv0.y is how metal it is; uv1.x is light of its own, uv1.y how thin (light comes through it).
Shader "BombayBlues/Abyss"
{
    Properties { _Grain ("Grain size", Float) = 0.21  _Rust ("Rust", Range(0, 1)) = 0  _Plates ("Hull plates", Range(0, 1)) = 0  _Life ("Living crust", Range(0, 1)) = 0  [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2 }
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
            #include "Abyss.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Grain, _Rust, _Plates, _Life, _Cull;
            CBUFFER_END
            struct Attributes { float4 p : POSITION; float3 n : NORMAL; half4 color : COLOR; float2 a : TEXCOORD0; float2 b : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; half4 what : TEXCOORD2; float3 o : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.p.xyz);
                world = AbyssSway(world, v.a.x);
                o.positionCS = TransformWorldToHClip(world);
                o.p = world; o.o = v.p.xyz;
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color;
                o.what = half4(v.a, v.b);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 view = normalize(eye - i.p);
                float3 n = normalize(i.n) * (front ? 1.0 : -1.0);
                // The grain, laid on from whichever side the surface faces most.
                float3 side = abs(TransformWorldToObjectNormal(n));
                float2 uv = side.y > lerp(max(side.x, side.z), 0.86, _Rust) ? i.o.xz : side.x > side.z ? i.o.zy : i.o.xy;
                half4 near = AbyssTexture(uv * _Grain), wide = AbyssTexture(uv * _Grain * 0.17 + 0.31);
                half crust = _Life * saturate(-i.what.y);
                half4 lump = AbyssTexture(uv * 0.62 + 0.17);
                float2 tip = (near.rg - 0.5) * (0.9 + 0.5 * crust) + (wide.rg - 0.5) * 0.8 + (lump.rg - 0.5) * 1.3 * crust;
                float3 u = normalize(cross(n, abs(n.y) > 0.9 ? float3(1, 0, 0) : float3(0, 1, 0)));
                n = normalize(n + u * tip.x + cross(n, u) * tip.y);
                half open = i.color.a;
                half3 own = i.color.rgb * (0.45 + 0.75 * near.a) * (0.70 + 0.6 * wide.a);
                // Rust runs down plates, growth settles on what faces up.
                half streak = AbyssTexture(uv * float2(0.23, 0.035)).a * 0.6 + wide.b * 0.7;
                half rust = _Rust * smoothstep(0.42, 0.75, streak);
                own = lerp(own, half3(0.30, 0.105, 0.035) * (0.4 + near.a), rust);
                own = lerp(own, half3(0.085, 0.10, 0.055) * (0.5 + near.a), _Rust * smoothstep(0.35, 0.9, n.y) * 0.8);
                // Riveted plates, each a little lighter or darker than the next.
                float2 plate = uv * float2(1.0 / 7.4, 1.0 / 2.3);
                plate.x += 0.5 * fmod(abs(floor(plate.y)), 2.0);
                float2 edge = (0.5 - abs(frac(plate) - 0.5)) * float2(7.4, 2.3);
                float seam = min(edge.x, edge.y), soft = fwidth(uv.x) + fwidth(uv.y) + 0.01;
                half tone = frac(sin(dot(floor(plate), float2(12.99, 78.23))) * 437.5);
                own *= lerp(1.0, (0.86 + 0.28 * tone) * (0.62 + 0.38 * smoothstep(0.015, 0.015 + soft, seam)), _Plates);
                float2 rivet = frac(uv * 6.0) - 0.5;
                own *= 1.0 + _Plates * 0.7 * (1.0 - smoothstep(0.10, 0.10 + soft * 6.0, length(rivet))) * step(seam, 0.16) * step(0.03, seam) * saturate(1.0 - soft * 9.0);
                // Everything a reef grows: turf in the hollows, crusts of pink, ochre and violet on what stands proud.
                half where = wide.a * 0.55 + lump.a * 0.45;
                half3 crusts = lerp(half3(0.135, 0.115, 0.045), half3(0.30, 0.175, 0.055), smoothstep(0.42, 0.62, where));
                crusts = lerp(crusts, half3(0.46, 0.13, 0.15), smoothstep(0.55, 0.62, lump.b * 0.5 + wide.r * 0.5));
                crusts = lerp(crusts, half3(0.34, 0.09, 0.27), smoothstep(0.55, 0.63, lump.r * 0.4 + wide.g * 0.6));
                crusts = lerp(crusts, half3(0.55, 0.50, 0.38), smoothstep(0.70, 0.86, near.a) * 0.22);
                own = lerp(own, crusts * (0.62 + 0.6 * near.a) * (0.55 + 0.75 * lump.a), crust * smoothstep(0.30, 0.46, where + 0.12 * n.y));
                float depth = -i.p.y;
                half3 down = AbyssDown(depth);
                half web = min(AbyssTexture(i.p.xz * 0.115 + _AbyssTime * float2(0.011, 0.006)).b, AbyssTexture(i.p.xz * 0.092 - _AbyssTime * float2(0.008, 0.012)).b);
                half caustic = smoothstep(0.10, 0.75, web) * exp(-depth * 0.030);
                half sun = saturate(dot(n, k_AbyssSun));
                half3 light = down * ((0.10 + 0.42 * saturate(n.y * 0.5 + 0.5)) * half3(0.60, 0.95, 1.0) + sun * (1.05 + 4.6 * caustic)) * open;
                light += down * pow(saturate(dot(-view, k_AbyssSun)), 2.0) * i.what.w * 1.2;
                float3 to;
                half3 lamp = AbyssLamp(i.p, to) * AbyssClear(i.p, 0.10 + 0.006 * distance(i.p, _AbyssLampAt.xyz));
                light += lamp * (saturate(dot(n, to)) + 0.25 * i.what.w) * lerp(0.6, 1.0, open);
                light += AbyssGlow(i.p, n);
                half gloss = lerp(0.05, 0.6, saturate(i.what.y)) * (1.0 - rust * 0.8) * (0.4 + near.a);
                half3 shine = min(lamp, 1.2) * pow(saturate(dot(n, normalize(to + view))), 34.0) * gloss * 2.2
                    + AbyssSea(reflect(-view, n), depth) * gloss * (0.12 + 0.88 * pow(1.0 - saturate(dot(n, view)), 4.0));
                half rim = pow(1.0 - saturate(abs(dot(n, view))), 2.6);
                half3 self = i.color.rgb * i.what.z * (0.07 + 4.6 * rim) * (0.6 + 0.8 * near.a);
                return AbyssThrough(own * light + shine + self, i.p, eye);
            }
            ENDHLSL
        }
    }
}
