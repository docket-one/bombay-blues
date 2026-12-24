// GFC's city pitch: wet black glass. The lines are light under it, and the stands, signs, towers, ball and every
// Pulse lie mirrored in it, worked out from where they are and not drawn twice. Players: BBFootballMirror.
Shader "BombayBlues/Football Glass"
{
    Properties
    {
        _Half ("Half width and length", Vector) = (20, 30, 0, 0)
        _PulseColor ("Ring light", Color) = (0.2, 0.8, 1, 1)
        _Screens ("Screens", 2D) = "black" {}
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
                float4 _Half; half4 _PulseColor;
            CBUFFER_END
            float4 _BallAt;
            TEXTURE2D(_Screens); SAMPLER(sampler_Screens);
            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; float3 toEye : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.at = positionOS.xyz;
                o.toEye = TransformWorldToObject(GetCameraPositionWS()) - positionOS.xyz;
                return o;
            }
            // How bright a tube of light is: its core, and the glow round it.
            half2 Tube(float away, float soft)
            {
                away = abs(away);
                return half2(saturate((0.045 + soft - away) / max(soft * 2.0, 0.004)) * saturate(0.09 / max(soft, 0.045) + 0.25), exp(-away * 4.5));
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.at.xz, a = abs(p);
                float far = length(i.toEye);
                float3 eye = i.toEye / far;
                float soft = max(0.012, 0.5 * max(fwidth(p.x), fwidth(p.y)));
                half near = saturate(1.0 - far / 14.0);
                // Water lies on the glass: barely moving when dry, broken by drops in the rain.
                float2 tilt = (float2(Noise(p * 1.7 + _PulseTime * 0.25), Noise(p * 1.7 + 17.0 - _PulseTime * 0.2)) - 0.5) * (0.018 + 0.03 * _Rain);
                if (_Rain > 0.01)
                    tilt += (Drops(p * 2.1) + Drops(p * 3.3 + 5.0)) * 0.10 * near * _Rain;
                float3 look = normalize(float3(-eye.x + tilt.x, max(eye.y, 0.01), -eye.z + tilt.y));
                half graze = pow(1.0 - saturate(eye.y), 4.0);
                half mirror = (0.16 + 0.84 * graze) * (1.0 - 0.75 * _Snow);

                // Six-sided panels, faintly lit at the seams, some with a slow light running through.
                float2 hexAt = p * 0.62, r2 = float2(1.0, 1.732);
                float2 h1 = fmod(hexAt + 200.0 * r2, r2) - r2 * 0.5, h2 = fmod(hexAt + 200.0 * r2 + r2 * 0.5, r2) - r2 * 0.5;
                float2 hex = dot(h1, h1) < dot(h2, h2) ? h1 : h2, id = hexAt - hex;
                float2 b = abs(hex);
                float seam = 0.5 - max(dot(b, float2(0.5, 0.866)), b.x);
                half blink = pow(saturate(sin(_PulseTime * 0.7 + Hash(floor(id * float2(2.0, 1.1547) + 0.5)) * 40.0)), 10.0);
                half3 cold = half3(0.02, 0.75, 1.0), hot = half3(1.0, 0.06, 0.62);
                half3 side = lerp(cold, hot, smoothstep(-1.5, 1.5, p.y));
                half3 color = half3(0.006, 0.008, 0.020) + side * (blink * 0.030 + saturate(1.0 - seam / (0.012 + soft * 0.7)) * 0.075 * saturate(1.2 - far / 40.0));

                // What the water shows: straight on to the wall round the pitch, and how high it meets it.
                float2 flat_ = normalize(look.xz + 1e-5), wall = _Half.xy + 15.0;
                float2 reach = (wall - p * sign(flat_)) / max(abs(flat_), 1e-3);
                // Round the corners as the stands do.
                float go = rcp(pow(pow(rcp(max(reach.x, 0.1)), 4.0) + pow(rcp(max(reach.y, 0.1)), 4.0), 0.25)), high = go * look.y / max(length(look.xz), 1e-3);
                float2 hit = p + flat_ * go;
                float round_ = reach.x < reach.y ? hit.y * sign(flat_.x) : -hit.x * sign(flat_.y);
                half3 seen = lerp(half3(0.055, 0.015, 0.075), half3(0.008, 0.020, 0.060), saturate(high / 45.0));
                half blur = 0.35 + go * 0.018;
                seen += SAMPLE_TEXTURE2D_BIAS(_Screens, sampler_Screens, float2(round_ / 44.0 + _PulseTime * 0.02, saturate((high - 7.4) / 1.7)), 2.0).rgb
                    * smoothstep(7.4 - blur, 7.4 + blur, high) * smoothstep(9.1 + blur, 9.1 - blur, high) * 1.7;
                seen += lerp(cold, hot, step(0.0, hit.y)) * exp(-abs(high - 7.05) * 2.2) * 1.3;
                seen += half3(0.9, 0.35, 0.08) * exp(-abs(high - 0.6) * 2.5) * 0.35;
                // Towers and their signs, as long smears of colour.
                float column = round_ / 5.5;
                half who = Hash(float2(floor(column), 2.0 + (reach.x < reach.y ? 1.0 : 0.0)));
                half band = smoothstep(0.0, 0.3, frac(column)) * smoothstep(1.0, 0.7, frac(column));
                half3 sign_ = who < 0.33 ? cold : who < 0.62 ? hot : who < 0.75 ? half3(1.0, 0.55, 0.08) : half3(0.35, 0.15, 1.0);
                seen += sign_ * band * step(0.35, frac(who * 7.0)) * smoothstep(11.0, 15.0, high) * smoothstep(24.0 + who * 40.0, 14.0, high) * 0.95;
                color += seen * mirror;

                // The ball, and every light in the air.
                float3 ball = _BallAt.xyz - i.at;
                float along = max(dot(ball, look), 0.0);
                float miss = length(ball - look * along);
                color = lerp(color, half3(0.75, 0.82, 0.95) * (0.6 + 0.4 * saturate(1.0 - miss / 0.11)), smoothstep(0.125, 0.095, miss) * saturate(mirror * 1.5 + 0.2));
                float3 here = TransformObjectToWorld(i.at), lookWS = TransformObjectToWorldDir(look);
                for (int l = 0; l < 4; l++)
                {
                    float3 to = _PulseLights[l].xyz - here;
                    float r = length(to);
                    half close = saturate(dot(lookWS, to / max(r, 0.01)));
                    color += _PulseColors[l].rgb * _PulseColors[l].a * saturate(1.0 - r / max(_PulseLights[l].w * 2.0, 0.01)) * (pow(close, 90.0) * 1.6 + pow(close, 12.0) * 0.30) * (0.35 + mirror);
                }
                color += PulseLight(here, half3(0, 1, 0), 0.35) * 0.10;

                // Lines of light under the glass: your half cold, theirs hot.
                float box = max(a.x - 8.0, _Half.y - 9.0 - a.y), area = max(a.x - 4.0, _Half.y - 3.5 - a.y);
                half in_ = step(a.x, _Half.x + 0.06) * step(a.y, _Half.y + 0.06);
                float edge = max(a.x - _Half.x, a.y - _Half.y);
                half2 lines = max(Tube(edge, soft), Tube(p.y, soft) * in_);
                lines = max(lines, max(Tube(length(p) - 5.0, soft), Tube(max(length(p) - 0.12, 0.0), soft)));
                lines = max(lines, max(Tube(box, soft), Tube(area, soft)) * in_);
                float2 spot = float2(p.x, a.y - _Half.y + 7.0);
                lines = max(lines, Tube(max(length(spot) - 0.08, 0.0), soft));
                lines = max(lines, Tube(length(spot) - 4.0, soft) * step(a.y, _Half.y - 9.0));
                color += side * lines.y * 0.20 + lerp(side, 1, 0.55) * lines.x * 1.25;
                if (edge > 0.9)
                    color += side * saturate(1.0 - abs(frac(edge * 0.8 - _PulseTime * 0.35) - 0.5) * 9.0) * 0.10;
                if (_Snow > 0.01)
                {
                    half lie = smoothstep(0.40, 0.75, Noise(p * 0.55) * 0.6 + Noise(p * 2.7) * 0.4) * _Snow * (1.0 - lines.x);
                    color = lerp(color, half3(0.30, 0.34, 0.48) + side * 0.10 + lines.y * side * 0.25, lie * 0.62);
                }
                color = Rings(color, p, _PulseColor.rgb);
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
