// A waterfall, and the mist it throws up. Falls: uv0 = across 0..1, metres down; uv1 = height of the fall,
// seed. Mist (uv1.x = 0): uv0 = corner 0..1. White water torn into ropes that speed up as they drop.
Shader "BombayBlues/Nature Fall"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 fall : TEXCOORD1; float3 p : TEXCOORD2; half4 color : COLOR; };
            Varyings vert(float4 positionOS : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0, float2 fall : TEXCOORD1)
            {
                Varyings o;
                o.p = TransformObjectToWorld(positionOS.xyz);
                if (fall.x <= 0.0)
                    o.p += float3(sin(_EscapeTime * 0.11 + fall.y * 40.0) * 5.0, sin(_EscapeTime * 0.17 + fall.y * 20.0) * 1.2, 0);
                o.positionCS = TransformWorldToHClip(o.p);
                o.uv = uv;
                o.fall = fall;
                o.color = color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _EscapeTime;
                half3 white = i.color.rgb * NatLight(float3(0, 0.8, -0.6), i.p, 1.0);
                float alpha;
                if (i.fall.x > 0.0)
                {
                    float down = i.uv.y / i.fall.x;
                    // Speeding up: the pattern stretches as it falls.
                    float along = sqrt(down + 0.02) * 2.0;
                    float2 rope = float2(i.uv.x * 0.42 + i.fall.y, along * 0.55 - t * 0.33);
                    half a = NatDetail(rope).r, b = NatDetail(rope * float2(3.1, 1.7) - float2(0, t * 0.30)).g;
                    half c = NatDetail(float2(i.uv.x * 0.15 + i.fall.y * 3.0, along * 0.2 - t * 0.12)).r;
                    float body = a * 0.45 + b * 0.35 + c * 0.35;
                    float ragged = (a - 0.5) * 0.9 + (b - 0.5) * 0.7;
                    float side = 1.0 - abs(i.uv.x * 2.0 - 1.0) + ragged * (0.35 + 0.65 * down);
                    alpha = smoothstep(0.05, 0.60, side) * smoothstep(0.0, 0.05, down) * (1.0 - smoothstep(0.80, 1.0, down) * 0.8) * smoothstep(0.32 + 0.10 * down, 0.66, body + 0.20 * (1.0 - down)) * i.color.a;
                    white *= 0.72 + 0.55 * body;
                }
                else
                {
                    float2 q = i.uv * 2.0 - 1.0;
                    float2 roll = i.uv * 0.21 + float2(t * 0.006 + i.fall.y, -t * 0.009);
                    half n = NatDetail(roll).r * 0.6 + NatDetail(roll * 2.7 + 0.4).g * 0.4;
                    alpha = saturate(1.0 - dot(q, q)) * smoothstep(0.25, 0.75, n) * i.color.a;
                }
                return half4(NatHaze(white, i.p, GetCameraPositionWS()), alpha);
            }
            ENDHLSL
        }
    }
}
