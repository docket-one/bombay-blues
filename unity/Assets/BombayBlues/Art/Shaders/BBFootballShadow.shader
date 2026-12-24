// Shadows in GFC: the body's simple shape pressed flat onto the grass, away from the floodlights. Darkens only, once.
// _Ground: the grass's height in the world. Round spots (uv, vertex alpha) for the ball.
Shader "BombayBlues/Football Shadow"
{
    Properties { _Flat ("A body, not a spot", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Stencil { Ref 5 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Flat;
            CBUFFER_END
            float _Ground;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half2 dark : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(positionOS.xyz);
                float high = max(0, at.y - _Ground);
                if (_Flat > 0.5)
                    at = float3(at.x - high * 0.42, _Ground + 0.015, at.z + high * 0.40);
                o.positionCS = TransformWorldToHClip(at);
                o.uv = uv * 2.0 - 1.0;
                o.dark = half2(color.a, 0.60 * saturate(1.15 - high * 0.42));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (_Flat > 0.5)
                    return half4(lerp(half3(1, 1, 1), half3(0.10, 0.16, 0.24), i.dark.y), 1);
                half away = saturate(1.0 - length(i.uv));
                clip(away - 0.02);
                return half4((1.0 - smoothstep(0.0, 0.75, away) * i.dark.x).xxx, 1);
            }
            ENDHLSL
        }
    }
}
