// Living glass: the Long One's bells. Only edges, mouths and fine canals catch light; everything behind shows through.
// Added over the picture, and only where the animal is. uv1.x is light of its own.
Shader "BombayBlues/Abyss Glass"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Abyss.hlsl"
            struct Attributes { float4 p : POSITION; float3 n : NORMAL; half4 color : COLOR; float2 a : TEXCOORD0; float2 b : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; half own : TEXCOORD2; float3 o : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.p = TransformObjectToWorld(v.p.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color; o.own = v.b.x; o.o = v.p.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float far = distance(eye, i.p);
                float3 view = (eye - i.p) / far;
                half rim = pow(1.0 - saturate(abs(dot(normalize(i.n), view))), 3.0);
                float3 to;
                half3 lit = AbyssLamp(i.p, to);
                half3 color = i.color.rgb * (0.012 + rim * 0.42 + i.own) + lit * (0.01 + rim * 0.35);
                return half4(color * exp(-far * _AbyssWater.rgb) * (1.0 - _BBEnvDim), 0);
            }
            ENDHLSL
        }
    }
}
