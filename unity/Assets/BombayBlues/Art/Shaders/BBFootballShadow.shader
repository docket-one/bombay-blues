// The soft dark under each player and the ball. Darkens only.
Shader "BombayBlues/Football Shadow"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half dark : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv * 2.0 - 1.0;
                o.dark = color.a;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half away = saturate(1.0 - length(i.uv));
                return half4((1.0 - smoothstep(0.0, 0.75, away) * i.dark).xxx, 1);
            }
            ENDHLSL
        }
    }
}
