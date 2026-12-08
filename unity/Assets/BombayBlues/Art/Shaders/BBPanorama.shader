// A 360 panorama (equirectangular) drawn by view direction on the inside of a big sphere: the room's view
// out of the window in Home, and every Escape and game backdrop. Exact per pixel, so there's no mesh seam;
// the mip level is taken from a coordinate that doesn't jump where the image wraps.
// _Dim darkens it behind the launcher (docs/design.md 3.3: the environment dims 35%); _Yaw turns it so
// the view's hero (Marine Drive's curve) sits ahead. Global _BBEnvDim is the shell's dim, multiplied in.
Shader "BombayBlues/Panorama"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panorama (equirectangular)", 2D) = "black" {}
        _Exposure ("Exposure", Range(0, 2)) = 1
        _Yaw ("Yaw offset (degrees)", Range(-180, 180)) = 0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Dim ("Dim", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+100" "RenderPipeline" = "UniversalPipeline" }
        Cull Front
        ZWrite Off

        Pass
        {
            Name "Panorama"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _BBEnvDim;

            CBUFFER_START(UnityPerMaterial)
                half _Exposure;
                float _Yaw;
                half4 _Tint;
                half _Dim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float yaw = atan2(d.x, d.z) + radians(_Yaw);
                float u = yaw / (2.0 * PI) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) / PI + 0.5;
                // Derivatives from whichever of u and u+0.5 doesn't wrap here.
                float u2 = frac(u + 0.5);
                float2 du = float2(ddx(u), ddy(u));
                float2 du2 = float2(ddx(u2), ddy(u2));
                float2 dx = float2(abs(du.x) < abs(du2.x) ? du.x : du2.x, ddx(v));
                float2 dy = float2(abs(du.y) < abs(du2.y) ? du.y : du2.y, ddy(v));
                half3 color = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, float2(frac(u), v), dx, dy).rgb;
                color *= _Tint.rgb * _Exposure * (1.0 - _Dim) * (1.0 - _BBEnvDim);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
