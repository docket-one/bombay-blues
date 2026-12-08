// The penthouse's surfaces (Bible V3 BB-01: warm amber inside, cool blue hour outside), lit cheaply
// enough for a phone drawing two eyes at 60 Hz: no real-time lights, only
//   ambient, a cool fill from the window side (the sky) and a warm fill from above;
//   up to four lamps (global _BBLampPos[i] xyz + range, _BBLampColor[i]), soft quadratic falloff,
//     wrapped so they light round a curve;
//   for glossy surfaces (the floor, the bronze), the panorama reflected along the view, blurred by
//     roughness through its mips, so the city's lights shimmer on the floor;
//   _Emission for what glows (lamp shades, the cove light).
// The shell's global _BBEnvDim dims it with the view when the launcher is open.
Shader "BombayBlues/Warm"
{
    Properties
    {
        _Color ("Colour", Color) = (0.5, 0.4, 0.3, 1)
        [NoScaleOffset] _MainTex ("Texture (optional)", 2D) = "white" {}
        _Tiling ("Texture tiling (world metres)", Float) = 1
        _Emission ("Emission", Color) = (0, 0, 0, 1)
        _Gloss ("Reflection strength", Range(0, 1)) = 0
        _Roughness ("Reflection blur (mip)", Range(0, 10)) = 4
        [NoScaleOffset] _Reflection ("Panorama to reflect", 2D) = "black" {}
        _ReflectionYaw ("Panorama yaw", Float) = 0
        _SkyFill ("Cool window fill", Color) = (0.10, 0.14, 0.22, 1)
        _Ambient ("Ambient", Color) = (0.10, 0.08, 0.07, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Warm"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_Reflection);
            SAMPLER(sampler_Reflection);
            float4 _BBLampPos[4];
            half4 _BBLampColor[4];
            float _BBEnvDim;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Tiling;
                half4 _Emission;
                half _Gloss;
                half _Roughness;
                float _ReflectionYaw;
                half4 _SkyFill;
                half4 _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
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
                return output;
            }

            half3 Panorama(float3 d, half mip)
            {
                float yaw = atan2(d.x, d.z) + radians(_ReflectionYaw);
                float2 uv = float2(frac(yaw / (2.0 * PI) + 0.5), asin(clamp(d.y, -1.0, 1.0)) / PI + 0.5);
                return SAMPLE_TEXTURE2D_LOD(_Reflection, sampler_Reflection, uv, mip).rgb;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 p = input.positionWS;
                // Planar mapping by the dominant axis, in world metres.
                float3 an = abs(n);
                float2 uv = an.y > max(an.x, an.z) ? p.xz : (an.x > an.z ? p.zy : p.xy);
                half3 albedo = _Color.rgb * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * _Tiling).rgb;

                // Sky through the glass (ahead, +z, and the sides) cool; the ceiling's warmth from above.
                half3 light = _Ambient.rgb + _SkyFill.rgb * saturate(0.35 + 0.65 * n.z) + half3(0.05, 0.035, 0.02) * saturate(n.y);
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float3 toLamp = _BBLampPos[i].xyz - p;
                    float range = max(_BBLampPos[i].w, 1e-3);
                    float d2 = dot(toLamp, toLamp);
                    float falloff = saturate(1.0 - d2 / (range * range));
                    falloff *= falloff;
                    float wrap = saturate((dot(n, toLamp * rsqrt(max(d2, 1e-4))) + 0.4) / 1.4);
                    light += _BBLampColor[i].rgb * falloff * wrap;
                }
                half3 color = albedo * light;

                if (_Gloss > 0.001)
                {
                    float3 view = normalize(p - GetCameraPositionWS());
                    float3 r = reflect(view, n);
                    // Fresnel: grazing angles reflect more, as polished stone does.
                    half fresnel = 0.25 + 0.75 * pow(1.0 - saturate(dot(-view, n)), 4.0);
                    color += Panorama(r, _Roughness) * _Gloss * fresnel;
                }
                color += _Emission.rgb;
                color *= 1.0 - _BBEnvDim;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
