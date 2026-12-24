// Cinema's screen (Bible V3: a curved IMAX-style screen in a theatre). Two passes' worth of looks in one
// shader, picked per material:
//   Picture: the video, a rectangle of it (_UVRect: offset xy, scale zw) so each eye can show its half of
//     a side-by-side or top-bottom 3D film; edges feathered by a pixel or two so the curve's rim doesn't
//     shimmer; _Brightness fades it in and out (lights down, lights up).
//   Glow (_Glow 1): a band just outside the screen, drawn additively, sampling the picture's blurred
//     edges (a high mip, clamped), so colour spills past the frame onto the dark like light off a real
//     screen.
Shader "BombayBlues/Screen"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Video", 2D) = "black" {}
        [NoScaleOffset] _StereoDepth ("Depth, how much of it to use", 2D) = "black" {}
        _EyeShift ("Signed stereo displacement", Float) = 0
        _UVRect ("UV rect (offset xy, scale zw)", Vector) = (0, 0, 1, 1)
        _Brightness ("Brightness", Range(0, 1.5)) = 1
        _Glow ("Glow band", Float) = 0
        _GlowMip ("Glow blur (mip)", Float) = 6
        _GlowStrength ("Glow strength", Range(0, 1)) = 0.35
        _Inset ("Glow band inset (0..0.5 of the band)", Float) = 0.12
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+50" "RenderPipeline" = "UniversalPipeline" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite On
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_StereoDepth);
        SAMPLER(sampler_StereoDepth);

        CBUFFER_START(UnityPerMaterial)
            float4 _UVRect;
            float _EyeShift;
            half _Brightness;
            half _Glow;
            half _GlowMip;
            half _GlowStrength;
            half _Inset;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "BBImmersive.hlsl"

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
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_Glow > 0.5)
                {
                    // The band's uv runs -inset..1+inset around the picture; outside 0..1 is glow.
                    float2 uv = input.uv;
                    float2 picture = saturate(uv);
                    float2 outside = abs(uv - picture);
                    float d = length(outside) / _Inset;
                    half fade = saturate(1.0 - d);
                    fade *= fade;
                    half3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, picture * _UVRect.zw + _UVRect.xy, _GlowMip).rgb;
                    return half4(c * fade * _GlowStrength * _Brightness, 1);
                }
                float2 st = input.uv * _UVRect.zw + _UVRect.xy;
                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, st).rgb;
                if (abs(_EyeShift) > 0.000001)
                {
                    color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, ImmersiveUV(st, _EyeShift)).rgb;
                }
                float2 edge = min(input.uv, 1.0 - input.uv) / max(fwidth(input.uv), 1e-5);
                half feather = saturate(min(edge.x, edge.y) * 0.5);
                return half4(color * _Brightness * feather, 1);
            }
            ENDHLSL
        }

        // Immersive only, run by ImmersiveDepth, never drawn as part of a scene.
        Pass
        {
            Name "CoarseMotion"
            Tags { "LightMode" = "BBImmersive" }
            Blend One Zero ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex FollowVert
            #pragma fragment CoarseMotion
            #include "BBImmersiveFollow.hlsl"
            ENDHLSL
        }

        // Immersive only, run by ImmersiveDepth, never drawn as part of a scene.
        Pass
        {
            Name "FineMotion"
            Tags { "LightMode" = "BBImmersive" }
            Blend One Zero ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex FollowVert
            #pragma fragment FineMotion
            #include "BBImmersiveFollow.hlsl"
            ENDHLSL
        }

        // Immersive only, run by ImmersiveDepth, never drawn as part of a scene.
        Pass
        {
            Name "FindWords"
            Tags { "LightMode" = "BBImmersive" }
            Blend One Zero ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex FollowVert
            #pragma fragment FindWords
            #include "BBImmersiveFollow.hlsl"
            ENDHLSL
        }

        // Immersive only, run by ImmersiveDepth, never drawn as part of a scene.
        Pass
        {
            Name "Settle"
            Tags { "LightMode" = "BBImmersive" }
            Blend One Zero ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex FollowVert
            #pragma fragment Settle
            #include "BBImmersiveFollow.hlsl"
            ENDHLSL
        }

        // Immersive only, run by ImmersiveDepth, never drawn as part of a scene.
        Pass
        {
            Name "Carry"
            Tags { "LightMode" = "BBImmersive" }
            Blend One Zero ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex FollowVert
            #pragma fragment Carry
            #include "BBImmersiveFollow.hlsl"
            ENDHLSL
        }
    }
}
