// How far each thing is from the lamp: drawn from the lamp into a small picture, for its shadows.
Shader "Hidden/BombayBlues/Abyss Lamp Depth"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Abyss.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; };
            Varyings vert(float4 p : POSITION, float2 a : TEXCOORD0)
            {
                Varyings o;
                o.p = AbyssSway(TransformObjectToWorld(p.xyz), a.x);
                o.positionCS = TransformWorldToHClip(o.p);
                return o;
            }
            float4 frag(Varyings i) : SV_Target { return distance(i.p, _AbyssLampAt.xyz); }
            ENDHLSL
        }
    }
}
