// GFC's grass: mown stripes, blades you can see near you, white lines measured in metres, and the rings the
// Pulse sends racing through it (_PulseRings: x, z, radius, strength).
Shader "BombayBlues/Football Pitch"
{
    Properties
    {
        _Half ("Half width and length", Vector) = (20, 30, 0, 0)
        _Light ("Light mown", Color) = (0.17, 0.56, 0.20, 1)
        _Dark ("Dark mown", Color) = (0.10, 0.42, 0.15, 1)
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
            #include "BBFootball.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Half; half4 _Light, _Dark, _PulseColor;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; float3 toEye : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.at = positionOS.xyz;
                o.toEye = TransformWorldToObject(GetCameraPositionWS()) - positionOS.xyz;
                return o;
            }
            // White, 10 cm wide, and never thinner than the screen can show.
            half Line(float away, float soft) { return saturate((0.05 + soft - abs(away)) / max(soft * 2.0, 0.004)) * saturate(0.1 / max(soft, 0.05) + 0.25); }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.at.xz, a = abs(p);
                float far = length(i.toEye);
                float soft = max(0.012, 0.5 * max(fwidth(p.x), fwidth(p.y)));
                half3 eye = i.toEye / far;
                // Mown one way and back: the stripes swap as you look along them.
                half stripe = smoothstep(-0.10, 0.10, sin(p.y * 3.14159 / 5.0)) * 0.75 + smoothstep(-0.10, 0.10, sin(p.x * 3.14159 / 5.0)) * 0.25;
                half3 color = lerp(_Dark.rgb, _Light.rgb, stripe);
                // Blades: long and fine near you, a soft grain further off.
                half near = saturate(1.0 - far / 16.0);
                float2 lean = p - eye.xz / max(eye.y, 0.12) * 0.03;
                half blades = Noise(p * float2(150, 46)) * 0.40 + Noise(lean * float2(70, 24) + 9.0) * 0.38 + Noise(p * float2(22, 9)) * 0.22;
                half grain = Noise(p * float2(3.1, 2.3)) * 0.5 + Noise(p * 0.7 + 3.0) * 0.5;
                color *= 0.86 + (grain - 0.5) * 0.34 + (smoothstep(0.30, 0.78, blades) - 0.42) * 1.15 * near * near;
                color += _Light.rgb * smoothstep(0.66, 0.82, blades) * near * near * half3(0.9, 0.8, 0.4) * 0.7;
                // Four pools of floodlight, dark towards the corners.
                half pool = exp(-dot((a - float2(8, 13)) / float2(17, 19), (a - float2(8, 13)) / float2(17, 19)));
                color *= 0.42 + 0.85 * pool;
                bool inside = a.x < _Half.x + 0.9 && a.y < _Half.y + 0.9;
                half white = 0;
                {
                    float box = max(a.x - 8.0, _Half.y - 9.0 - a.y);
                    float area = max(a.x - 4.0, _Half.y - 3.5 - a.y);
                    half in_ = step(a.x, _Half.x + 0.06) * step(a.y, _Half.y + 0.06);
                    white = max(max(Line(a.x - _Half.x, soft) * step(a.y, _Half.y + 0.05), Line(a.y - _Half.y, soft) * step(a.x, _Half.x + 0.05)), Line(p.y, soft) * in_);
                    white = max(white, max(Line(length(p) - 5.0, soft), saturate((0.16 - length(p)) / soft)));
                    white = max(white, max(Line(box, soft), Line(area, soft)) * in_);
                    white = max(white, saturate((0.12 - length(float2(p.x, a.y - _Half.y + 7.0))) / soft));
                    float bow = length(float2(p.x, a.y - _Half.y + 7.0)) - 4.0;
                    white = max(white, Line(bow, soft) * step(a.y, _Half.y - 9.0));
                }
                color = lerp(color, half3(0.80, 0.90, 0.92) * (0.55 + 0.45 * pool) * (0.8 + 0.4 * blades), white * 0.9);
                half graze = 1.0 - saturate(eye.y);
                if (!inside)
                {
                    // Round the grass: dark polished floor with a line of light, and the light bars lying in it.
                    float edge = max(a.x - _Half.x, a.y - _Half.y);
                    color = half3(0.030, 0.036, 0.070) * (0.8 + 0.4 * step(0.03, abs(frac((a.x > _Half.x + 0.9 ? p.y : p.x) * 0.4) - 0.5) * 2.0 - 0.0));
                    color += half3(0.10, 0.60, 1.0) * saturate(1.0 - abs(edge - 1.02) / 0.05) * 1.6 + half3(0.02, 0.10, 0.20) * saturate(1.0 - abs(edge - 1.02) / 0.6);
                    color += half3(0.10, 0.15, 0.24) * pow(graze, 6.0) * (0.5 + 0.5 * sin(edge * 9.0));
                }
                else
                    color += half3(0.05, 0.10, 0.11) * graze * graze * graze * (0.5 + blades * 0.6);
                if (_Rain > 0.01)
                {
                    // Soaked: darker, with the lamps glinting off it.
                    half pool_ = smoothstep(0.52, 0.70, grain);
                    color *= 1.0 - 0.30 * _Rain;
                    float2 tilt = near > 0.01 ? Drops(p * 2.4) : 0;
                    color += half3(0.30, 0.38, 0.52) * (pow(graze, 7.0) * 0.40 + pool_ * graze * graze * 0.13 + saturate(tilt.x + tilt.y) * near * 0.30) * _Rain;
                }
                if (_Snow > 0.01)
                {
                    // Lying snow, thin enough for the stripes and blades to show; lines swept clear and painted blue.
                    half lie = saturate(0.62 + grain * 0.6 - (1.0 - near) * 0.05 - blades * near * 0.55) * _Snow;
                    half3 snow = half3(0.62, 0.70, 0.84) * (0.55 + 0.55 * pool) * (0.93 + 0.14 * stripe);
                    snow += step(0.985, Hash(floor(p * 90.0))) * near * 0.5;
                    color = lerp(color, snow, inside ? lie * (1.0 - white) : lie * 0.5);
                    color = lerp(color, half3(0.05, 0.16, 0.55), white * _Snow * 0.9);
                }
                color += (color * 2.2 + 0.03) * PulseLight(TransformObjectToWorld(i.at), half3(0, 1, 0), 0.35) * 1.6;
                color = Rings(color, p, _PulseColor.rgb);
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
