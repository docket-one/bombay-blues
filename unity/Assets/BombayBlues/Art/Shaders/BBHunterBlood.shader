// Blood in the air and where it fell: every drop and every splash is one square, its shape drawn from a number.
Shader "BombayBlues/Hunter Blood"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+30" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            // shape: across and up from -1 to 1; its number; below nought a drop (-2 a tear, -3 to -4 fire that turns to smoke), else how old the splash is (0 fresh, 1 dry).
            struct Varyings { float4 positionCS : SV_POSITION; float4 shape : TEXCOORD0; float3 at : TEXCOORD1; half3 normal : TEXCOORD2; float3 world : TEXCOORD3; };
            Varyings vert(float4 p : POSITION, half3 n : NORMAL, float4 shape : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.at = HunterPlace(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                o.shape = shape;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.shape.xy;
                if (i.shape.w < -2.5)
                {
                    float old = -3.0 - i.shape.w, far = length(p) + 0.16 * sin(p.x * 7.0 + i.shape.z * 9.0) * sin(p.y * 6.0 - i.shape.z * 5.0);
                    half3 fire = lerp(half3(2.6, 1.7, 0.55), half3(1.5, 0.28, 0.03), smoothstep(0.0, 0.7, far + old * 2.2 - 0.3));
                    fire = lerp(fire, half3(0.055, 0.05, 0.048), smoothstep(0.16, 0.42, old + 0.25 * far));
                    half4 puff = HunterFinish(fire, length(GetCameraPositionWS() - i.world));
                    puff.a = smoothstep(0.95, 0.35, far) * (1.0 - smoothstep(0.45, 1.0, old)) * 0.9;
                    return puff;
                }
                float r = length(p), seed = i.shape.z;
                bool drop = i.shape.w < 0.0;
                float edge;
                if (drop)
                    // Round in front, thin behind.
                    edge = 0.92 * sqrt(saturate((0.98 - p.y) * (1.0 + p.y) * (0.35 + 0.65 * smoothstep(-1.0, 0.7, p.y)))) - abs(p.x);
                else
                {
                    // Round lumps run together, and a few drops thrown clear of them.
                    float mass = 0.0;
                    edge = -1.0;
                    for (int k = 0; k < 12; k++)
                    {
                        float4 h = frac(sin(seed * 91.7 + k * float4(12.9, 78.2, 37.7, 54.3)) * 43758.5);
                        float a = (k + h.x * 0.9) * (k < 8 ? 0.785 : 1.57);
                        float2 c = float2(cos(a), sin(a)) * (k < 8 ? 0.18 + 0.30 * h.y * h.y : 0.60 + 0.32 * h.y);
                        float wide = k < 8 ? 0.10 + 0.13 * h.z : 0.02 + 0.06 * h.z;
                        float2 q = p - c;
                        if (k < 8)
                            mass += wide * wide / (dot(q, q) + 0.002);
                        else
                            edge = max(edge, wide - length(q));
                    }
                    // One body in the middle that they all hang on.
                    mass += 0.085 / (dot(p, p) + 0.002);
                    edge = max(edge, (mass - 1.55) * 0.16);
                }
                half shown = saturate(edge / max(fwidth(edge), 1e-3) + 0.5);
                clip(shown - 0.02);
                half3 n = normalize(i.normal);
                // Thick in the middle, a raised rim: it catches light like something wet.
                half rim = saturate(1.0 - edge * (drop ? 3.0 : 9.0));
                n = normalize(n + half3(p.x, 0, p.y) * rim * 0.7);
                half dry = drop ? 0.0 : saturate(i.shape.w);
                half3 tint = lerp(half3(0.175, 0.003, 0.004), half3(0.065, 0.004, 0.004), dry * 0.8) * (drop ? 1.25 : 0.75 + 0.35 * rim);
                tint = lerp(tint, half3(0.80, 0.76, 0.66) * (0.8 + 0.2 * rim), _HunterToys);
                bool tear = i.shape.w < -1.5;
                if (tear)
                    tint = half3(0.42, 0.62, 0.78);
                half3 light = HunterLight(i.at, n);
                float3 to = GetCameraPositionWS() - i.world;
                float range = length(to);
                half3 h2 = normalize(to / range + normalize(_HunterSun.xyz + half3(0, 0.6, 0)));
                half3 color = tint * light + light * pow(saturate(dot(n, h2)), 60.0) * 0.55 * (1.0 - dry) * (tear ? 2.0 : 1.0 - _HunterToys);
                half2 seen = HunterSeen(i.at);
                half4 done = HunterFinish(color, range);
                done.a = shown * (1.0 - seen.x) * (tear ? 0.8 : drop ? 1.0 : 0.96);
                return done;
            }
            ENDHLSL
        }
    }
}
