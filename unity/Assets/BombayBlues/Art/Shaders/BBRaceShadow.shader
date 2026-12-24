// Draws Kite Day from the sun, once, into _RaceSunMap: the nearest surface to the sun wins.
Shader "BombayBlues/Race Shadow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            BlendOp Max
            Blend One One
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Race.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float depth : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 s = RaceSunSpace(positionOS.xyz);
#if UNITY_UV_STARTS_AT_TOP
                s.y = -s.y;
#endif
                o.positionCS = float4(s.xy, 0.5, 1);
                o.depth = s.z;
                return o;
            }
            float4 frag(Varyings i) : SV_Target { return i.depth; }
            ENDHLSL
        }
    }
}
