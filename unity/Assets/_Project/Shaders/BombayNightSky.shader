// Bombay Blues' signature home environment, "Bombay Night" (docs/design.md 4.2, tokens
// color.environment.bombayNight): a deep navy sky with stars, a soft glow along the horizon, a band of
// warm city lights far away, and a faint floor grid that grounds you and shows scale. Drawn on the
// inside of a large sphere around the viewer, all procedural: no textures, one pass, a few dozen
// instructions per pixel, so it costs little at 90-120 Hz in both eyes.
// Directions are from the camera, so the sky and city are infinitely far (no parallax); the floor
// grid is a real plane at _GroundY, so it moves correctly as the head moves in 6DoF.
Shader "BombayBlues/BombayNightSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.0235, 0.0275, 0.0549, 1)
        _Horizon ("Horizon", Color) = (0.0745, 0.0863, 0.1647, 1)
        _Glow ("Horizon Glow", Color) = (0.1020, 0.1451, 0.3216, 1)
        _City ("City Lights", Color) = (1, 0.7216, 0.4196, 1)
        _Ground ("Ground", Color) = (0.0118, 0.0137, 0.0235, 1)
        _GridColor ("Floor Grid", Color) = (0.24, 0.36, 0.78, 1)
        _GroundY ("Floor Height (world m)", Float) = -1.6
        _GridSpacing ("Grid Spacing (m)", Float) = 1
        _StarDensity ("Star Density", Range(0, 1)) = 0.09
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            // After the scene's opaque objects, so only pixels nothing else covered are shaded.
            "Queue" = "Geometry+500"
        }

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Glow, _City, _Ground, _GridColor;
                float _GroundY, _GridSpacing, _StarDensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.direction = positionWS - _WorldSpaceCameraPos;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Soft points scattered on a grid of cells: one candidate per cell, kept with probability
            // density, sized and brightened at random. Returns brightness.
            float Points(float2 uv, float density, float size)
            {
                float2 cell = floor(uv);
                float2 local = frac(uv) - 0.5;
                float h = Hash(cell);
                if (h > density)
                    return 0;
                float2 offset = float2(Hash(cell + 7.1), Hash(cell + 3.7)) - 0.5;
                float d = length(local - offset * 0.7);
                // Mostly faint, a few bright: real skies have far more dim stars than bright ones.
                float brightness = 0.15 + 0.85 * pow(Hash(cell + 1.3), 5);
                return brightness * saturate(1 - d / size);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float y = dir.y;
                // Azimuth 0..1 around the viewer, and elevation, as sky coordinates.
                float azimuth = atan2(dir.x, dir.z) * (0.5 / PI) + 0.5;

                half3 color;
                if (y >= 0)
                {
                    // Sky: navy horizon deepening to near-black overhead, with a glow hugging the horizon.
                    color = lerp(_Horizon.rgb, _Zenith.rgb, saturate(pow(max(y, 1e-5), 0.6)));
                    color += _Glow.rgb * exp(-y * 14) * 0.9;
                    // Stars, laid out by a stereographic projection of the direction (even across the
                    // sky, unlike azimuth/elevation, which crowds them overhead), fading into the haze.
                    float2 starUV = dir.xz / (y + 1) * 140;
                    float starSeed = Hash(floor(starUV) + 9.2);
                    float stars = Points(starUV, _StarDensity, 0.16);
                    // A hint of colour: some faintly blue, some faintly warm.
                    half3 starColor = lerp(half3(0.80, 0.87, 1.0), half3(1.0, 0.92, 0.82), starSeed);
                    color += starColor * stars * saturate(y * 5) * 0.9;
                    // The city: a thin band of warm lights at the horizon, densest at the bottom.
                    float band = saturate(1 - y / 0.035);
                    float2 cityUV = float2(azimuth * 900, y * 1400);
                    float lights = Points(cityUV, 0.35 * band, 0.35);
                    color += _City.rgb * lights * band * 1.4;
                    // And the warm haze the city throws up into the sky.
                    color += _City.rgb * exp(-y * 40) * 0.08;
                }
                else
                {
                    // Ground: dark, with the horizon glow reflected near the edge, and a floor grid
                    // that fades out with distance (so it never shimmers far away).
                    float t = (_GroundY - _WorldSpaceCameraPos.y) / y;
                    float3 p = _WorldSpaceCameraPos + dir * t;
                    color = lerp(_Ground.rgb, _Horizon.rgb * 0.6, exp(y * 12));
                    float2 g = p.xz / _GridSpacing;
                    float2 w = fwidth(g);
                    float2 line2 = 1 - saturate(abs(frac(g - 0.5) - 0.5) / max(w * 1.2, 1e-4));
                    float grid = max(line2.x, line2.y);
                    // Barely there: enough to ground you and show scale, never a "synthwave" floor.
                    float fade = saturate(1 - t / 9) * saturate(-y * 8);
                    color += _GridColor.rgb * grid * fade * 0.07;
                    // A soft pool of light where you stand, like a lamp on a rooftop at night.
                    float fromYou = length(p.xz - _WorldSpaceCameraPos.xz);
                    color += _Glow.rgb * exp(-fromYou / 2.2) * 0.35;
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
