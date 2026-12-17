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
        [NoScaleOffset] _StereoDepth ("Depth, source luminance, validity", 2D) = "black" {}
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

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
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
                    float3 guide = SAMPLE_TEXTURE2D(_StereoDepth, sampler_StereoDepth, st).rgb;
                    half3 gammaColor = color;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        gammaColor = LinearToSRGB(color);
                    #endif
                    float luma = dot(gammaColor, float3(.2126,.7152,.0722));
                    float trust = guide.b * (1.0-smoothstep(.065,.21,abs(luma-guide.g)));
                    float border = smoothstep(0,.025,min(st.x,1.0-st.x));
                    float2 displaced = st + float2(_EyeShift*(guide.r-.5)*border,0);
                    float z = SAMPLE_TEXTURE2D(_StereoDepth, sampler_StereoDepth, displaced).r;
                    trust *= 1.0-smoothstep(.035,.18,abs(z-guide.r));
                    color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, lerp(st,displaced,trust)).rgb;
                }
                float2 edge = min(input.uv, 1.0 - input.uv) / max(fwidth(input.uv), 1e-5);
                half feather = saturate(min(edge.x, edge.y) * 0.5);
                return half4(color * _Brightness * feather, 1);
            }
            ENDHLSL
        }
    }
}
