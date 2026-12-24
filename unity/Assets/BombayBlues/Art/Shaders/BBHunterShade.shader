// The soft dark under a body and under each hand.
Shader "BombayBlues/Hunter Shade"
{
    Properties { _Dark ("Dark", Range(0, 1)) = 0.6 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero ZWrite Off Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Dark;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 p : POSITION, float2 uv : TEXCOORD0) { Varyings o; o.positionCS = TransformObjectToHClip(p.xyz); o.uv = uv * 2 - 1; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0 - dot(i.uv, i.uv));
                return half4((1.0 - _Dark * (1.0 - _HunterGlass) * r * r).xxx, 1);
            }
            ENDHLSL
        }
    }
}
