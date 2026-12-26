// The projector's light in the dusty air.
Shader "BombayBlues/Hunter Beam"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; half much : TEXCOORD0; float3 at : TEXCOORD1; };
            Varyings vert(float4 p : POSITION, half4 color : COLOR) { Varyings o; o.positionCS = TransformObjectToHClip(p.xyz); o.much = color.a; o.at = p.xyz; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                // The picture changes, and the light with it.
                half flicker = 0.80 + 0.20 * frac(sin(floor(_Time.y * 18.0) * 12.9898) * 43758.5);
                half dust = 0.75 + 0.25 * sin(i.at.x * 3.1 + _Time.y * 0.7) * sin(i.at.y * 4.3 - _Time.y * 0.5) * sin(i.at.z * 1.7);
                return half4(half3(0.62, 0.70, 0.78) * ((0.020 + 0.16 * i.much * i.much) * flicker * dust * (1.0 - _BBEnvDim) * (1.0 - _HunterView.x)), 0);
            }
            ENDHLSL
        }
    }
}
