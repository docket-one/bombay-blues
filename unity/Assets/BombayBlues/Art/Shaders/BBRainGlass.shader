// Monsoon rain on the penthouse's glass (Bible V3 BB-01), procedural so it costs no textures: the glass
// itself, a faint warm sheen of the room on it; beads of water that sit still, catching the lamps; and
// drops that run down, leaving a short trail. Drawn on the inside of the window band, blended over the
// panorama. _Rain 0..1 is how hard it rains (Escape's rain level drives it too). UVs: u around the band,
// v up it; _Cells sets the drop size, in drops per metre.
Shader "BombayBlues/RainGlass"
{
    Properties
    {
        _Rain ("Rain", Range(0, 1)) = 0.7
        _Cells ("Drops per metre", Float) = 9
        _Width ("Band length (m)", Float) = 12
        _Height ("Band height (m)", Float) = 3
        _Sheen ("Glass sheen", Color) = (0.95, 0.70, 0.45, 0.05)
        _DropColor ("Drop highlight", Color) = (0.95, 0.85, 0.75, 0.55)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "RainGlass"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _BBEnvDim;

            CBUFFER_START(UnityPerMaterial)
                half _Rain;
                float _Cells;
                float _Width;
                float _Height;
                half4 _Sheen;
                half4 _DropColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * float2(_Width, _Height);
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Beads that sit on the glass: one per cell, some missing, a highlight up and to the left.
            half StaticDrops(float2 p, float density)
            {
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float h = Hash(cell);
                if (h > density)
                    return 0;
                float2 centre = (float2(Hash(cell + 7.1), Hash(cell + 3.7)) - 0.5) * 0.6;
                float radius = lerp(0.05, 0.14, Hash(cell + 1.3));
                float d = length((f - centre) * float2(1.0, 0.85));
                half body = smoothstep(radius, radius * 0.6, d);
                half rim = smoothstep(radius * 0.55, 0.0, length(f - centre + float2(0.3, -0.35) * radius));
                return body * 0.35 + rim * 0.65;
            }

            // Drops running down columns, each with its own speed and a fading trail above it.
            half RunningDrops(float2 p, float t)
            {
                float column = floor(p.x);
                float h = Hash(float2(column, 17.0));
                if (h > _Rain * 0.55)
                    return 0;
                float speed = lerp(0.35, 0.9, Hash(float2(column, 3.0)));
                float x = frac(p.x) - 0.5 - (Hash(float2(column, 9.0)) - 0.5) * 0.5;
                float y = frac(p.y / 4.0 + t * speed * 0.25 + h) * 4.0;
                // y runs 0..4 down the cell, the head near the bottom of its trail.
                float head = smoothstep(0.12, 0.04, length(float2(x * 1.2, y - 3.5)));
                float trail = smoothstep(0.035, 0.0, abs(x + sin(y * 3.0 + column) * 0.02)) * saturate((y - 1.5) / 2.0) * step(y, 3.5);
                return head + trail * 0.35;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * _Cells;
                half drops = StaticDrops(p, _Rain * 0.75) + StaticDrops(p * 1.9 + 11.0, _Rain * 0.6) * 0.7;
                drops += RunningDrops(p * float2(0.5, 0.5), _Time.y);
                // Fewer drops near the floor, where the glass meets the sill out of the rain.
                drops *= saturate(input.uv.y / 0.4);
                half alpha = saturate(_Sheen.a + drops * _DropColor.a);
                half3 color = lerp(_Sheen.rgb, _DropColor.rgb, saturate(drops * 2.0)) * (1.0 - _BBEnvDim);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
