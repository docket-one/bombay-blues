// Skyline Pop's balloons: glossy latex at dusk. A deep colour that thins toward the edges (where latex
// stretches and the sky shows through), a sharp highlight from the setting sun, a soft warm bounce from
// below (the city's lights) and a rim of sky. Per-instance colour through a property block. Opaque, cheap.
Shader "BombayBlues/Balloon"
{
    Properties
    {
        _Color ("Colour", Color) = (0.95, 0.4, 0.35, 1)
        _SunDir ("Sun direction", Vector) = (-0.5, 0.35, 0.8, 0)
        _Sky ("Sky rim", Color) = (0.55, 0.6, 0.85, 1)
        _Glow ("Glow", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ BB_PAPER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _SunDir;
                half4 _Sky;
                half _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #if defined(BB_PAPER)
                half4 paper : COLOR;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                #if defined(BB_PAPER)
                half3 tint : TEXCOORD2;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(BB_PAPER)
                half3 warm = half3(1.0, 0.69, 0.32);
                half3 brass = half3(0.82, 0.46, 0.15);
                half key = saturate(dot(output.normalWS, half3(-0.6, 0.8, 0))) * 0.32;
                output.tint = _Color.rgb * input.paper.r * (0.53 + key + _Glow * 0.8)
                            + warm * input.paper.g * (0.6 + _Glow)
                            + brass * input.paper.b * (0.65 + key);
                #endif
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                #if defined(BB_PAPER)
                return half4(input.tint, 1);
                #else
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetCameraPositionWS() - input.positionWS);
                float3 l = normalize(_SunDir.xyz);
                half ndl = saturate(dot(n, l) * 0.5 + 0.5);
                half facing = saturate(dot(n, v));
                half3 base = _Color.rgb * (0.35 + 0.75 * ndl);
                // Thinner, lighter latex at the edges.
                base = lerp(base * 1.25 + 0.05, base, facing);
                half3 h = normalize(l + v);
                half spec = pow(saturate(dot(n, h)), 90.0) * 1.4 + pow(saturate(dot(n, h)), 12.0) * 0.12;
                half bounce = saturate(-n.y) * 0.18;
                half rim = pow(1.0 - facing, 3.0);
                half3 color = base + spec + half3(0.9, 0.55, 0.3) * bounce + _Sky.rgb * rim * 0.35;
                color += _Color.rgb * _Glow;
                return half4(color, 1);
                #endif
            }
            ENDHLSL
        }
    }
}
