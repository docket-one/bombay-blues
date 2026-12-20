// The penthouse's surfaces (Bible V3 BB-01: warm amber inside, cool blue hour outside), lit cheaply
// enough for a phone drawing two eyes at 60 Hz: no real-time lights, only
//   ambient, a cool fill from the window side (the sky) and a warm fill from above;
//   up to six lamps (global _BBLampPos[i] xyz + range, _BBLampColor[i]), soft quadratic falloff,
//     wrapped so they light round a curve;
//   for glossy surfaces (the floor, the bronze), the panorama reflected along the view, blurred by
//     roughness through its mips, so the city's lights shimmer on the floor;
//   _Emission for what glows (lamp shades, the cove light).
// Furniture and plants (CC0 props, Art/Props) use their own UVs (_MeshUV), leaves cut out by the
// texture's alpha (_Cutoff, two-sided with _Cull 0) and sway gently with height (_Sway, metres).
// Props are lit per vertex (_VertexLit): their meshes are dense enough that it looks the same, and it
// spares the phone's GPU the lamp loop per pixel (Home's GPU time doubled with per-pixel props).
// The shell's global _BBEnvDim dims it with the view when the launcher is open.
// Shadows: the geometry casts into the main light's map from the ShadowCaster pass at the end, and this
// pass samples that map once per pixel. Only the six lamps' light is dimmed by it: the lamps are the
// room's direct light, while ambient, the sky and ceiling fills, the reflection and _Emission are not
// the key light's and keep their brightness. At full light the shadow term is 1 and nothing is subtracted.
Shader "BombayBlues/Warm"
{
    Properties
    {
        _Color ("Colour", Color) = (0.5, 0.4, 0.3, 1)
        [NoScaleOffset] _MainTex ("Texture (optional)", 2D) = "white" {}
        _Tiling ("Texture tiling (world metres)", Float) = 1
        [Toggle] _MeshUV ("Use the mesh's UVs (props)", Float) = 0
        _Cutoff ("Alpha cut-off (0: off)", Range(0, 1)) = 0
        _Sway ("Sway per metre of height", Range(0, 0.05)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _VertexLit ("Lamps per vertex (dense meshes)", Float) = 0
        _Emission ("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _InteriorKind ("Interior receiver", Float) = 0
        [NoScaleOffset] _InteriorLight ("Baked contact and cove", 2D) = "white" {}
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ BB_INTERIOR
            #pragma multi_compile_instancing
            // The main light's shadow map, and its soft filter, as URP 17's Lit shader declares them. With no
            // _MAIN_LIGHT_SHADOWS variant the shadow term is the constant 1 and the sample compiles out.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // TransformWorldToShadowCoord, and GetMainLight with its shadowAttenuation.
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_InteriorLight);
            SAMPLER(sampler_InteriorLight);
            TEXTURE2D(_Reflection);
            SAMPLER(sampler_Reflection);
            float4 _BBLampPos[6];
            half4 _BBLampColor[6];
            float _BBEnvDim;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Tiling;
                half _MeshUV;
                half _Cutoff;
                half _Sway;
                half _VertexLit;
                half4 _Emission;
                half _InteriorKind;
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 light : TEXCOORD3;
                half3 direct : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Ambient, the sky's cool fill, the ceiling's warmth and the six lamps at p, facing n. `direct`
            // is the lamps' share alone, which is the only part the main light's shadow may dim.
            // Not called Light: URP's Lighting.hlsl already has a struct of that name.
            half3 RoomLight(float3 p, float3 n, out half3 direct)
            {
                half3 light = _Ambient.rgb + _SkyFill.rgb * saturate(0.35 + 0.65 * n.z) + half3(0.05, 0.035, 0.02) * saturate(n.y);
                direct = half3(0, 0, 0);
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float3 toLamp = _BBLampPos[i].xyz - p;
                    float range = max(_BBLampPos[i].w, 1e-3);
                    float d2 = dot(toLamp, toLamp);
                    float falloff = saturate(1.0 - d2 / (range * range));
                    falloff *= falloff;
                    float wrap = saturate((dot(n, toLamp * rsqrt(max(d2, 1e-4))) + 0.4) / 1.4);
                    // Float, not half: light rounds once, exactly as it did before there was a second sum.
                    float3 lamp = _BBLampColor[i].rgb * falloff * wrap;
                    direct += lamp;
                    light += lamp;
                }
                return light;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Sway > 0)
                {
                    // Leaves drift in a slow, uneven breeze, more the higher they are above the pot.
                    float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                    float height = max(0.0, output.positionWS.y - origin.y);
                    float t = _Time.y;
                    float2 drift = float2(sin(t * 0.9 + origin.x * 3.1 + output.positionWS.y * 2.0),
                                          sin(t * 0.7 + origin.z * 2.3 + output.positionWS.x * 1.7));
                    output.positionWS.xz += drift * _Sway * height;
                }
                output.uv = input.uv;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                half3 direct = half3(0, 0, 0);
                output.light = half3(0, 0, 0);
                if (_VertexLit > 0.5)
                    output.light = RoomLight(output.positionWS, normalize(output.normalWS), direct);
                output.direct = direct;
                // Where this vertex falls in the main light's map, sampled per pixel below. After the sway,
                // so a leaf's shadow moves with it.
                output.shadowCoord = TransformWorldToShadowCoord(output.positionWS);
                return output;
            }

            half3 Panorama(float3 d, half mip)
            {
                float yaw = atan2(d.x, d.z) + radians(_ReflectionYaw);
                float2 uv = float2(frac(yaw / (2.0 * PI) + 0.5), asin(clamp(d.y, -1.0, 1.0)) / PI + 0.5);
                return SAMPLE_TEXTURE2D_LOD(_Reflection, sampler_Reflection, uv, mip).rgb;
            }

            half4 frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                float3 p = input.positionWS;
                // Planar mapping by the dominant axis, in world metres.
                float3 an = abs(n);
                float2 uv = an.y > max(an.x, an.z) ? p.xz : (an.x > an.z ? p.zy : p.xy);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _MeshUV > 0.5 ? input.uv : uv * _Tiling);
                if (_Cutoff > 0)
                    clip(tex.a - _Cutoff);
                half3 albedo = _Color.rgb * tex.rgb;

                // Sky through the glass (ahead, +z, and the sides) cool; the ceiling's warmth from above.
                // Two-sided leaves lit per vertex take the front's light on both faces.
                half3 direct = input.direct;
                half3 light = input.light;
                if (_VertexLit <= 0.5)
                    light = RoomLight(p, n, direct);
                // The key light's shadow dims the lamps and nothing else: the ambient, the sky and ceiling
                // fills, the reflection and _Emission are not its light. At attenuation 1 this subtracts
                // zero, so an unshadowed or shadowless frame is exactly what it was.
                half shadow = GetMainLight(input.shadowCoord).shadowAttenuation;
                light -= direct * (1.0 - shadow);
                half3 color = albedo * light;

                if (_Gloss > 0.001)
                {
                    float3 view = normalize(p - GetCameraPositionWS());
                    float3 r = reflect(view, n);
                    // Fresnel: grazing angles reflect more, as polished stone does.
                    half fresnel = 0.25 + 0.75 * pow(1.0 - saturate(dot(-view, n)), 4.0);
                    color += Panorama(r, _Roughness) * _Gloss * fresnel;
                }
                #if defined(BB_INTERIOR)
                if (_InteriorKind < 1.5)
                {
                    half contact = SAMPLE_TEXTURE2D(_InteriorLight, sampler_InteriorLight, p.xz / 8.6 + .5).r;
                    color *= contact;
                    color += half3(.008,.016,.033) * saturate(p.z*.5) * contact;
                }
                else if (_InteriorKind < 2.5)
                {
                    half wash = SAMPLE_TEXTURE2D(_InteriorLight, sampler_InteriorLight, p.xz / 8.6 + .5).g;
                    color += half3(.52,.29,.12) * wash * saturate(.68 - .32*n.y);
                }
                else if (_InteriorKind < 3.5)
                {
                    // Fade woven shades at both rims and preserve the lamp switch.
                    half height = saturate(1 - abs(p.y - .15) * 6.66);
                    color = color * .38 + _Emission.rgb * (.34 + .83 * height);
                }
                else if (_InteriorKind < 4.5)
                {
                    half rim = saturate(1 - abs(dot(n, normalize(p - GetCameraPositionWS()))));
                    color = color * half3(.42,.51,.66) + half3(.08,.115,.18)*rim*rim;
                }
                else if (_InteriorKind > 5.5)
                {
                    half edge = 1 - saturate(dot(n, normalize(GetCameraPositionWS() - p)));
                    half top = saturate(.45 + .55*n.y);
                    color = color * 1.75 + half3(.021,.014,.013)*top
                        + half3(.12,.11,.10) * (edge*edge*edge) * top;
                }
                else
                {
                    half h = saturate((p.y+1.35)/3);
                    color *= .5 + .5*h;
                    half spill = SAMPLE_TEXTURE2D(_InteriorLight, sampler_InteriorLight, p.xz / 8.6 + .5).b;
                    half offset = p.y - .70;
                    color += half3(.009,.014,.026)*h + half3(.46,.20,.065)*spill/(1+5*offset*offset);
                }
                if (abs(_InteriorKind-3) > .1) color += _Emission.rgb;
                #else
                color += _Emission.rgb;
                #endif
                color *= 1.0 - _BBEnvDim;
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Puts the geometry in the main light's shadow map (StereoBuilder turns that light's shadows on).
        // This shader lights itself from the lamps and never samples the map, so this pass only makes the
        // surfaces able to cast; what shows a shadow is a shader that samples the map, like
        // CardboardXR/ShadowCatcher on detected AR surfaces. Leaves and labels keep their cut-out, so
        // they don't cast as solid quads.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // The shadow-casting light's direction, set by URP for each light it draws into the map.
            float3 _LightDirection;
            float3 _LightPosition;

            // The same as the Warm pass's, so the SRP batcher sees one material layout.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Tiling;
                half _MeshUV;
                half _Cutoff;
                half _Sway;
                half _VertexLit;
                half4 _Emission;
                half _InteriorKind;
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
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                // Cut-outs are props, which sample their own texture's UVs in the Warm pass too.
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_Cutoff > 0)
                    clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a - _Cutoff);
                return half4(0, 0, 0, 0);
            }
            ENDHLSL
        }
    }
}
