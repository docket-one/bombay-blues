// A small wood fire: flames that lick upward from noise, on a card that turns to face you.
Shader "BombayBlues/Nature Fire"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            // The card: x across, y up, in metres, from the fire's foot.
            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(float3(0, 0, 0));
                // Turned to the head, not to each eye, so both eyes see one flame.
                float3 away = normalize(float3(foot.x, 0, foot.z));
                float3 right = float3(away.z, 0, -away.x);
                o.positionCS = TransformWorldToHClip(foot + right * positionOS.x + float3(0, positionOS.y, 0));
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _EscapeTime;
                half a = NatDetail(float2(uv.x * 0.22, uv.y * 0.16 - t * 0.21)).r;
                half b = NatDetail(float2(uv.x * 0.47 + 0.3, uv.y * 0.30 - t * 0.37)).g;
                float x = (uv.x - 0.5) * 2.0 + ((a - 0.5) * 1.5 + (b - 0.5) * 0.8) * uv.y;
                float width = 0.62 * pow(saturate(1.0 - uv.y), 0.75) * saturate(uv.y * 7.0 + 0.45);
                float tongue = saturate(1.0 - abs(x) / max(width, 0.001));
                float heat = tongue * (0.55 + 1.3 * saturate(a * 0.6 + b * 0.6 - uv.y * 0.42)) * saturate(uv.y * 9.0);
                half3 color = half3(1.5, 0.34, 0.04) * smoothstep(0.12, 0.6, heat) + half3(0.6, 0.62, 0.16) * smoothstep(0.5, 1.05, heat);
                float halo = exp(-dot(float2((uv.x - 0.5) * 2.3, (uv.y - 0.28) * 2.6), float2((uv.x - 0.5) * 2.3, (uv.y - 0.28) * 2.6)) * 3.2);
                float2 edge = min(uv, 1.0 - uv);
                halo *= saturate(min(edge.x, edge.y) * 8.0);
                color += half3(0.16, 0.055, 0.014) * halo * NatFlicker();
                return half4(color * (1.0 - _BBEnvDim), smoothstep(0.1, 0.8, heat) * 0.5);
            }
            ENDHLSL
        }
    }
}
