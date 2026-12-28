// Growth painted on cards: kelp fronds, sea fans, turf, branching coral. Vertex colour is its own colour, uv0.x sways it,
// uv1 is where on the picture (R shade, A shape). Light comes through it, so it glows gold against the sun.
Shader "BombayBlues/Abyss Cards"
{
    Properties { [NoScaleOffset] _Shape ("Shape", 2D) = "white" {}  _Through ("Light through it", Range(0, 2)) = 1 }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Abyss.hlsl"
            TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
            CBUFFER_START(UnityPerMaterial)
                float _Through;
            CBUFFER_END
            struct Attributes { float4 p : POSITION; float3 n : NORMAL; half4 color : COLOR; float2 a : TEXCOORD0; float2 b : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float2 uv : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.p = AbyssSway(TransformObjectToWorld(v.p.xyz), v.a.x);
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color; o.uv = v.b;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 s = SAMPLE_TEXTURE2D(_Shape, sampler_Shape, i.uv);
                half edge = saturate((s.a - 0.42) / max(fwidth(s.a), 0.05) + 0.5);
                clip(edge - 0.02);
                float3 eye = _WorldSpaceCameraPos, view = normalize(eye - i.p), n = normalize(i.n);
                half3 down = AbyssDown(-i.p.y);
                half behind = pow(saturate(dot(-view, k_AbyssSun)), 1.6);
                half3 light = down * (half3(0.30, 0.46, 0.46) * (0.6 + 0.4 * n.y) + 0.85 * saturate(dot(n, k_AbyssSun)) + _Through * half3(1.9, 1.35, 0.55) * (0.10 + 1.5 * behind)) * i.color.a;
                float3 to;
                light += AbyssLamp(i.p, to) * (0.35 + 0.65 * abs(dot(n, to))) + AbyssGlow(i.p, n);
                half4 color = AbyssThrough(i.color.rgb * (0.10 + 1.25 * s.r) * light, i.p, eye);
                color.a = edge;
                return color;
            }
            ENDHLSL
        }
    }
}
