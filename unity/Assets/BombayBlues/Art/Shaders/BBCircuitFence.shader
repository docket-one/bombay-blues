// The wire fence: diamonds near you, an even veil further off.
Shader "BombayBlues/Circuit Fence"
{
    Properties {  }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float2 uv : TEXCOORD1; half2 lit : TEXCOORD2; };
            Varyings vert(float4 positionOS : POSITION, float2 uv0 : TEXCOORD0, float2 uv1 : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.p = CircuitPlace(world);
                o.uv = uv0;
                o.lit = half2(color.a, uv1.y);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 q = float2(i.uv.x + i.uv.y, i.uv.x - i.uv.y) / 0.16;
                float2 soft = fwidth(q) + float2(length(_CircuitVelocity.xyz) * 0.010 / max(distance(CircuitEye(), i.p) * 0.2, 1.0), 0);
                float2 off = abs(frac(q) - 0.5);
                float2 wire = smoothstep(0.5 - 0.09 - soft, 0.5 - 0.02, off);
                half cover = lerp(max(wire.x, wire.y), 0.11, saturate(max(soft.x, soft.y) * 1.6 - 0.25));
                half cable = 1.0 - smoothstep(0.012, 0.03 + fwidth(i.uv.y), abs(frac(i.uv.y / 1.0 + 0.5) - 0.5));
                cover = max(cover * 0.7, cable * 0.5);
                half3 lit = half3(0.24, 0.25, 0.27) * CircuitLight(float3(0, 0.8, 0.6), i.lit.x, i.lit.y);
                return half4(CircuitFinish(lit, i.p, CircuitEye()), cover);
            }
            ENDHLSL
        }
    }
}
