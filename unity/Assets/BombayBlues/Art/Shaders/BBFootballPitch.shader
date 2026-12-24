// GFC's grass: mown stripes, blades you can see near you, white lines measured in metres, and the rings the
// Pulse sends racing through it (_PulseRings: x, z, radius, strength).
Shader "BombayBlues/Football Pitch"
{
    Properties
    {
        _Half ("Half width and length", Vector) = (20, 30, 0, 0)
        _Light ("Light mown", Color) = (0.20, 0.62, 0.20, 1)
        _Dark ("Dark mown", Color) = (0.12, 0.48, 0.15, 1)
        _PulseColor ("Ring light", Color) = (0.2, 0.8, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Half; half4 _Light, _Dark, _PulseColor;
            CBUFFER_END
            float4 _PulseRings[3];
            half _BBEnvDim;
            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; float3 toEye : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.at = positionOS.xyz;
                o.toEye = TransformWorldToObject(GetCameraPositionWS()) - positionOS.xyz;
                return o;
            }
            half Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 4375.5453); }
            half Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }
            // White, 10 cm wide, and never thinner than the screen can show.
            half Line(float away, float soft) { return saturate((0.05 + soft - abs(away)) / max(soft * 2.0, 0.004)) * saturate(0.1 / max(soft, 0.05) + 0.25); }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.at.xz, a = abs(p);
                float far = length(i.toEye);
                float soft = max(0.012, 0.5 * max(fwidth(p.x), fwidth(p.y)));
                half stripe = smoothstep(-0.06, 0.06, sin(p.y * 3.14159 / 5.0));
                half3 color = lerp(_Dark.rgb, _Light.rgb, stripe);
                half near = saturate(1.0 - far / 22.0);
                half blades = Noise(p * float2(34, 11)) * 0.6 + Noise(p * float2(90, 26)) * 0.4;
                color *= 1.0 + (blades - 0.5) * 0.75 * near + (Noise(p * 0.45) - 0.5) * 0.16;
                bool inside = a.x < _Half.x + 0.1 && a.y < _Half.y + 0.1;
                half white = 0;
                if (inside)
                {
                    float box = max(a.x - 8.0, _Half.y - 9.0 - a.y);
                    float area = max(a.x - 4.0, _Half.y - 3.5 - a.y);
                    white = max(max(Line(a.x - _Half.x, soft), Line(a.y - _Half.y, soft)), Line(p.y, soft));
                    white = max(white, max(Line(length(p) - 5.0, soft), saturate((0.16 - length(p)) / soft)));
                    white = max(white, max(Line(box, soft), Line(area, soft)));
                    white = max(white, saturate((0.12 - length(float2(p.x, a.y - _Half.y + 7.0))) / soft));
                    float bow = length(float2(p.x, a.y - _Half.y + 7.0)) - 4.0;
                    white = max(white, Line(bow, soft) * step(a.y, _Half.y - 9.0));
                }
                else
                    color *= 0.62;
                color = lerp(color, half3(0.92, 0.97, 0.95), white * 0.92);
                // The floodlights' sheen, low across the grass.
                half graze = 1.0 - saturate(normalize(i.toEye).y);
                color += half3(0.10, 0.16, 0.14) * graze * graze * graze * 0.55;
                for (int r = 0; r < 3; r++)
                {
                    float4 ring = _PulseRings[r];
                    if (ring.w > 0.001)
                    {
                        float2 d = p - ring.xy;
                        float away = length(d);
                        half wisps = Noise(float2(atan2(d.y, d.x) * 9.0, away * 1.6 - ring.z)) ;
                        half front = saturate(1.0 - abs(away - ring.z) / (0.25 + ring.z * 0.10));
                        half wake = saturate(away / max(ring.z, 0.1)) * step(away, ring.z);
                        color += _PulseColor.rgb * ring.w * (front * front * 1.5 + wake * wake * smoothstep(0.45, 0.9, wisps) * 0.8);
                    }
                }
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
