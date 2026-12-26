// A map's walls and things. Its artwork is one stack of pictures, its light was worked out beforehand: on the walls as one
// picture, on small things at their corners. Glossy floors borrow the light of the air above them.
Shader "BombayBlues/Hunter Map"
{
    Properties
    {
        [NoScaleOffset] _Art ("Artwork", 2DArray) = "" {}
        [NoScaleOffset] _Lit ("Baked light", 2D) = "gray" {}
        [Toggle] _Film ("Its last picture is a film", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            TEXTURE2D_ARRAY(_Art); SAMPLER(sampler_Art);
            TEXTURE2D(_Lit); SAMPLER(sampler_Lit);
            CBUFFER_START(UnityPerMaterial)
            float _Film;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float4 art : TEXCOORD0; float2 lit : TEXCOORD1; half4 light : TEXCOORD2;
                float3 at : TEXCOORD3; half3 normal : TEXCOORD4; float3 world : TEXCOORD5;
            };
            Varyings vert(float4 p : POSITION, half3 n : NORMAL, float4 art : TEXCOORD0, float2 lit : TEXCOORD1, float3 light : TEXCOORD2)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.at = HunterPlace(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                o.art = art;
                o.lit = lit;
                o.light = half4(light, lit.x < 0.0 ? 1.0 : 0.0);
                // The film: sixteen pictures, eight a second.
                if (_Film > 0.5 && art.z > 14.5)
                {
                    float shot = floor(fmod(_Time.y * 6.0, 16.0));
                    o.art.xy = (art.xy * 0.985 + 0.0075 + float2(fmod(shot, 4.0), 3.0 - floor(shot / 4.0))) * 0.25;
                }
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half2 seen = HunterSeen(i.at);
                float3 to = GetCameraPositionWS() - i.world;
                float range = length(to);
                float3 g = abs(frac(i.at + 0.5) - 0.5) / max(fwidth(i.at), 1e-4) + abs(n) * 99.0;
                half lines = saturate(1.6 - min(g.x, min(g.y, g.z)));
                if (seen.x > 0.5)
                    clip(max(lines, seen.y) - 0.35);
                half layer = floor(i.art.z + 0.5);
                half3 art = SAMPLE_TEXTURE2D_ARRAY(_Art, sampler_Art, i.art.xy, layer).rgb;
                half3 lit = SAMPLE_TEXTURE2D(_Lit, sampler_Lit, max(i.lit, 0.0)).rgb;
                half3 light = lerp(lit * lit * 8.0, i.light.rgb, i.light.a);
                half3 color = art * light;
                // Polished stone, boards and brass: the room's own light, thrown back.
                half shine = layer < 1.5 ? 0.30 : layer == 3.0 ? 0.20 : layer == 13.0 ? 0.10 : 0.03;
                half3 view = to / range, away = reflect(-view, n);
                half edge = 1.0 - saturate(dot(view, n));
                shine *= 0.25 + 1.6 * edge * edge * edge;
                float3 u = (i.at + away * 2.6 - _HunterLightLow.xyz) * _HunterLightSize.xyz;
                color += SAMPLE_TEXTURE3D_LOD(_HunterLight, sampler_HunterLight, u, 0).rgb * shine;
                // Lamps shine by themselves; the film flickers.
                half glow = i.art.w * (_Film > 0.5 && layer == 15.0 ? 0.42 + 0.05 * sin(_Time.y * 31.0) * sin(_Time.y * 17.0) : 0.55);
                // The street doors: night outside, rain running down the glass, a lamp and a passing car behind it.
                if (_Film > 0.5 && layer == 13.0 && abs(i.art.w - 3.0) < 0.05)
                {
                    float2 pane = i.at.xy * float2(9.0, 1.3);
                    half drop = frac(sin(floor(pane.x) * 91.7) * 437.5);
                    half run = frac(pane.y + _Time.y * (0.35 + drop * 0.6) + drop * 7.0), side = abs(frac(pane.x) - 0.5 + 0.14 * sin(i.at.y * 14.0 + drop * 20.0));
                    half wet = saturate(1.0 - side * 7.0) * run * run * run;
                    half car = exp(-abs(i.at.x + 26.0 - frac(_Time.y * 0.09) * 52.0) * 0.55) * exp(-abs(i.at.y - 0.9) * 1.8);
                    half street = exp(-distance(i.at.xy + side * 0.12, float2(2.4, 2.7)) * 1.1);
                    art = half3(0.010, 0.030, 0.055) + half3(0.05, 0.10, 0.15) * saturate(i.at.y * 0.3) + half3(0.9, 0.42, 0.10) * street + half3(1.0, 0.82, 0.55) * car + (half3(0.10, 0.20, 0.26) + street + car) * wet;
                    color *= 0.15;
                    glow = 1.0;
                }
                color += art * glow;
                color = lerp(color, half3(0.05, 0.75, 1.0) * lines * 0.8, seen.x) + half3(0.2, 0.9, 1.0) * seen.y * 1.4;
                return HunterFinish(color, range);
            }
            ENDHLSL
        }
    }
}
