// The tracked hand's look (docs/design.md 6.2): a soft translucent hand, brighter at its silhouette,
// fading out up the wrist, like a headset's own system hands rather than joints and lines. The first
// pass writes depth only, so the hand's overlapping fingers blend once, not on top of each other.
// _Pinch (0 to 1) warms the rim toward the accent while the fingers pinch. BBHandLook sets _WristPos
// and _Pinch per hand.
Shader "BombayBlues/Hand"
{
    Properties
    {
        _Fill ("Fill", Color) = (0.97, 0.95, 0.93, 0.22)
        _Rim ("Rim", Color) = (1, 1, 1, 0.95)
        _PinchRim ("Pinch rim", Color) = (0.96, 0.75, 0.48, 1)
        _RimPower ("Rim power", Range(0.5, 8)) = 2.2
        _WristFade ("Wrist fade length (m)", Float) = 0.07
        _WristPos ("Wrist position", Vector) = (0, 0, 0, 0)
        _WristDir ("Toward the fingers", Vector) = (0, 0, 1, 0)
        _Pinch ("Pinch", Range(0, 1)) = 0
        _Alpha ("Overall alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "HandDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "HandColor"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Fill;
                half4 _Rim;
                half4 _PinchRim;
                half _RimPower;
                float _WristFade;
                float4 _WristPos;
                float4 _WristDir;
                half _Pinch;
                half _Alpha;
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
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0h - saturate(abs(dot(n, v))), _RimPower);
                half3 rimColor = lerp(_Rim.rgb, _PinchRim.rgb, _Pinch);
                half3 color = lerp(_Fill.rgb, rimColor, rim);
                half alpha = lerp(_Fill.a, _Rim.a, rim);
                // Fades out from the wrist back up the forearm.
                float along = dot(input.positionWS - _WristPos.xyz, normalize(_WristDir.xyz));
                alpha *= saturate((along + _WristFade) / _WristFade);
                return half4(color, alpha * _Alpha);
            }
            ENDHLSL
        }
    }
}
