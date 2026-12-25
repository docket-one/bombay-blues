// What CircuitDust raises: clouds of smoke and dust, stones and clods that streak as they fly, sparks.
Shader "BombayBlues/Circuit Dust"
{
    Properties { [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+9" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; half4 tint : COLOR; float4 corner : TEXCOORD0; half3 sunny : TEXCOORD1; };
            Varyings vert(float4 place : POSITION, half4 tint : COLOR, float4 corner : TEXCOORD0, float4 stretch : TEXCOORD1)
            {
                Varyings o;
                float3 eye = CircuitEye(), to = eye - place.xyz;
                float far = max(length(to), 0.05);
                to /= far;
                o.tint = tint;
                o.sunny = 0;
                float2 c = corner.xy;
                float size = corner.z;
                float3 p;
                if (stretch.w > 0.5)
                {
                    // A film of the flight across one picture; never thinner than the eye can hold.
                    // Going your way at your speed, it hangs beside you as a stone; only what rushes past you streaks.
                    float3 past = stretch.xyz - _CircuitVelocity.xyz;
                    float speed = length(past);
                    float3 along = past / max(speed, 0.01), across = normalize(cross(along, to) + float3(1e-4, 0, 0));
                    float thin = max(size, far * 0.0011);
                    o.tint.a *= saturate(size / thin * 1.6);
                    p = place.xyz + across * c.x * thin + along * c.y * max(thin, min(speed * (stretch.w > 1.5 ? 0.018 : 0.0035), 0.5));
                    o.tint.a *= stretch.w > 1.5 ? 1.0 : saturate(far * 0.8 - 0.8);
                    o.corner = float4(c, stretch.w, corner.w);
                }
                else
                {
                    float3 side = normalize(cross(float3(0, 1, 0), to));
                    float3 up = cross(to, side);
                    float turn = corner.w * 6.28, C = cos(turn), S = sin(turn);
                    p = place.xyz + (side * c.x + up * c.y * 0.85) * size;
                    o.corner = float4(c.x * C - c.y * S, c.x * S + c.y * C, -stretch.z, corner.w);
                    // Thins out right in front of your eyes instead of slapping them.
                    o.tint.a *= saturate(far * 0.4 - 0.45);
                    // The side toward the sun is the bright one, and light comes through from behind.
                    o.sunny = half3(dot(side * c.x + up * c.y, k_Sun), pow(saturate(dot(-to, k_Sun)), 4.0), 0);
                }
                o.positionCS = TransformWorldToHClip(mul(_CircuitTo, float4(p, 1)).xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half2 c = i.corner.xy;
                half seen = 1.0 - _BBEnvDim;
                half3 light = lerp(lerp(half3(1.05, 0.95, 0.80), 0.62, _CircuitWet), 0.32, _CircuitNight);
                if (i.corner.z > 1.5)
                {
                    half a = saturate(1.0 - abs(c.x)) * saturate(1.0 - c.y * c.y) * i.tint.a;
                    return half4((i.tint.rgb * 2.2 + 0.25) * a * seen, 0);
                }
                if (i.corner.z > 0.5)
                {
                    // Broken, not round: three straight cuts, each stone its own, and one face in the light.
                    float t = i.corner.w * 40.0;
                    half cut = max(max(dot(c, half2(cos(t), sin(t))), dot(c, half2(cos(t + 2.3), sin(t + 2.3)) * 1.25)), dot(c, half2(cos(t + 4.4), sin(t + 4.4)) * 0.9));
                    half a = saturate((0.72 - cut) * 6.0) * saturate((1.0 - dot(c, c)) * 5.0) * i.tint.a;
                    half face = 0.65 + 0.75 * step(0.0, dot(c, half2(sin(t * 1.7), cos(t * 1.7))) + 0.1);
                    return half4(i.tint.rgb * i.tint.rgb * light * face * a * seen, a);
                }
                half2 q = c * 0.5 + 0.5;
                if (i.corner.z < -0.5)
                {
                    // Fire: white-yellow where it is born, then orange, then dull red in tongues; it lights itself.
                    half old = -i.corner.z - 1.0;
                    half lick = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.30 + float2(i.corner.w * 7.0, i.corner.w * 3.0 - _CircuitTime * 0.35)).g;
                    half body = saturate((1.0 - dot(c, c)) * 1.5 - (1.0 - lick) * (0.7 + 1.1 * old)) * i.tint.a * 1.6;
                    half3 hot = lerp(half3(2.2, 0.35, 0.03), half3(3.4, 2.0, 0.55), saturate(body * 1.7 - old * 0.9));
                    return half4(hot * body * seen, body * 0.35);
                }
                half4 cloud = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.42 + i.corner.w * 5.0);
                half wisp = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.17 + i.corner.w * 9.0).b;
                half thick = saturate((1.0 - dot(c, c)) * 1.35 - (1.0 - cloud.g) * 0.75 - saturate(0.62 - wisp) * 1.3) * i.tint.a;
                half3 lit = i.tint.rgb * light * (0.74 + 0.42 * cloud.r + CircuitDay() * (0.22 * i.sunny.x + 0.55 * i.sunny.y));
                return half4(lit * thick * seen, thick);
            }
            ENDHLSL
        }
    }
}
