// Light in the hall's air, all added on, so nothing needs sorting. Beams from the stage and rim, turned to
// face the eye and swung with the music; lasers in fans that open and close; lanterns that leave the screen;
// sparks that drift past you; and bursts that fly out of the screen.
// normal = which way a beam points at rest, or where the others start. uv0.x = across (-1..1), uv0.y = along.
// uv1.x = its phase; uv1.y: 0 a beam, 1 a lantern, 2 a laser, 3 a drifting spark, 4 a spark in a burst.
Shader "BombayBlues/Dome Beam"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dome.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 across : TEXCOORD0; half3 color : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                Varyings o;
                float t = _DomeScene.w;
                o.across = float3(uv, kind.y);
                float3 world;
                if (kind.y < 0.5)
                {
                    float swing = sin(t * 0.33 + kind.x * 6.28) * 0.34, lift = sin(t * 0.21 + kind.x * 11.0) * 0.22;
                    float3 way = normalize(normal + float3(swing, lift, 0.0));
                    float3 from = TransformObjectToWorld(positionOS.xyz);
                    float3 dir = TransformObjectToWorldDir(way);
                    world = from + dir * uv.y * 58.0;
                    float3 eye = GetCameraPositionWS() - world;
                    float3 right = normalize(cross(dir, eye));
                    world += right * uv.x * (0.10 + uv.y * 1.5);
                    // Gone where it passes close to your face.
                    half close = saturate((length(eye) - 3.0) * 0.14);
                    o.color = (color.rgb * 0.4 + _DomeLight.rgb * 0.9) * _DomeShine.x * (0.25 + 0.9 * _DomeBeat.x) * close;
                }
                else if (kind.y > 3.5)
                {
                    // Thrown from the screen toward you, slowing and falling.
                    float age = _DomeBurst.x - kind.x * 0.5, life = saturate(age / (2.6 + kind.x * 2.2));
                    float3 from = _DomeBurst.z > 0.5 ? k_Sweet + _DomePinch.xyz * 46.0 + normal * 1.5 : float3(normal.x * 11.0, 17.0 + normal.y * 7.0, 40.0);
                    float3 way = _DomeBurst.z > 0.5 ? normal * 5.0 - _DomePinch.xyz * 9.0 : float3(normal.x * 15.0, normal.y * 9.0 + 5.0, -13.0 - normal.z * 13.0);
                    float3 at = from + way * (1.0 - exp(-max(age, 0.0) * 0.9)) * 2.2 + float3(0, -0.55 * age * age, 0);
                    at.xz += sin(age * 1.7 + kind.x * float2(60.0, 43.0)) * 0.5;
                    float3 centre = TransformObjectToWorld(at);
                    float3 eye = GetCameraPositionWS() - centre;
                    float far = length(eye);
                    float3 right = normalize(cross(float3(0, 1, 0), eye)), above = normalize(cross(eye, right));
                    world = centre + (right * uv.x + above * uv.y) * (0.07 + 0.0045 * far);
                    half3 tint = lerp(half3(1.0, 0.66, 0.26), saturate(_DomeLight.rgb * 1.6 + 0.12), frac(kind.x * 17.0));
                    o.color = tint * _DomeBurst.y * step(0.0, age) * (1.0 - life) * (1.0 - life) * saturate((far - 1.5) * 0.5) * (0.6 + 0.6 * sin(age * 13.0 + kind.x * 90.0)) * 2.4;
                }
                else if (kind.y > 2.5)
                {
                    // Dust and embers in the air round the seats, each on its own slow path.
                    float3 at = normal + float3(sin(t * 0.13 + kind.x * 40.0) * 1.6, 0, cos(t * 0.11 + kind.x * 57.0) * 1.6);
                    at.y += frac(kind.x * 7.0 + t * (0.010 + 0.012 * frac(kind.x * 29.0))) * 16.0 - 3.0;
                    float high = saturate((at.y - normal.y + 3.0) / 16.0);
                    float3 centre = TransformObjectToWorld(at);
                    float3 eye = GetCameraPositionWS() - centre;
                    float far = length(eye);
                    float3 right = normalize(cross(float3(0, 1, 0), eye)), above = normalize(cross(eye, right));
                    world = centre + (right * uv.x + above * uv.y) * (0.022 + 0.0030 * far);
                    half3 tint = lerp(_DomeLight.rgb * 1.5, half3(1.0, 0.72, 0.38), 0.35);
                    half glint = 0.35 + 0.65 * pow(saturate(sin(t * (0.5 + frac(kind.x * 11.0)) + kind.x * 80.0)), 4.0);
                    o.color = tint * _DomeShine.w * glint * (0.8 + 0.8 * _DomeBeat.z) * saturate(high * 6.0) * saturate((1.0 - high) * 4.0) * saturate((far - 1.2) * 0.6);
                }
                else if (kind.y > 1.5)
                {
                    // One line of a fan: the fan opens, closes and rolls; its lines light in turn.
                    float line1 = uv.y, open = 0.10 + 0.42 * (0.5 + 0.5 * sin(t * 0.42 + floor(kind.x) * 1.3)), roll = sin(t * 0.23 + floor(kind.x) * 2.1) * 0.9;
                    float place = frac(kind.x) * 2.0 - 1.0;
                    float3 mid = normalize(normal + float3(sin(t * 0.31 + floor(kind.x)) * 0.30, 0.18 * sin(t * 0.27 + floor(kind.x) * 2.0), 0));
                    float3 side = normalize(cross(mid, float3(0, 1, 0))), over = cross(side, mid);
                    float3 way = normalize(mid + (side * cos(roll) + over * sin(roll)) * place * open);
                    float3 from = TransformObjectToWorld(positionOS.xyz), dir = TransformObjectToWorldDir(way);
                    world = from + dir * line1 * 90.0;
                    float3 eye = GetCameraPositionWS() - world;
                    world += normalize(cross(dir, eye)) * uv.x * (0.035 + 0.0034 * length(eye));
                    half chase = 0.45 + 0.55 * saturate(sin(place * 5.0 - t * 2.2 + floor(kind.x)) * 1.5);
                    half3 tint = frac(floor(kind.x) * 0.5) > 0.25 ? color.rgb : color.gbr;
                    o.color = lerp(tint, saturate(_DomeLight.rgb * 2.2), 0.35) * _DomeShine.z * chase * 2.2 * (0.55 + 0.6 * _DomeBeat.y) * saturate((length(eye) - 3.0) * 0.2);
                    o.across = float3(uv.x, line1, 2.0);
                }
                else
                {
                    float rise = frac(kind.x + t * 0.011 * (0.7 + frac(kind.x * 13.0) * 0.6));
                    float3 at = normal + float3(sin(t * 0.25 + kind.x * 50.0) * 1.2, rise * 44.0, cos(t * 0.19 + kind.x * 31.0) * 1.2);
                    float3 centre = TransformObjectToWorld(at);
                    float3 eye = normalize(GetCameraPositionWS() - centre);
                    float3 right = normalize(cross(float3(0, 1, 0), eye));
                    world = centre + (right * uv.x + float3(0, 1, 0) * uv.y * 1.25) * 1.05;
                    o.color = color.rgb * _DomeShine.y * saturate(rise * 9.0) * saturate((1.0 - rise) * 5.0) * (0.85 + 0.15 * sin(t * 3.7 + kind.x * 70.0));
                }
                o.positionCS = dot(o.color, 1) > 0.003 ? TransformWorldToHClip(world) : float4(0, 0, -10, 1);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (i.across.z < 0.5)
                {
                    half core = 1.0 - abs(i.across.x);
                    half fade = 1.0 - i.across.y;
                    return half4(i.color * core * core * fade * fade * smoothstep(0.0, 0.02, i.across.y) * 0.34, 1);
                }
                if (i.across.z > 2.5)
                {
                    half d = saturate(1.0 - length(i.across.xy));
                    return half4(i.color * (d * d * 0.35 + smoothstep(0.62, 0.90, d) * 1.6), 1);
                }
                if (i.across.z > 1.5)
                {
                    half core = 1.0 - abs(i.across.x);
                    return half4(i.color * (pow(core, 6.0) * 1.5 + core * core * 0.22) * (1.0 - i.across.y * 0.75), 1);
                }
                // A paper lantern: a barrel with ribs, a dark rim at the mouth and the flame low inside it.
                float2 c = i.across.xy;
                float wide = 0.27 + 0.05 * sin((c.y + 0.36) * 4.0) + 0.03 * c.y;
                float body = max(abs(c.x) - wide, abs(c.y) - 0.36);
                half paper = smoothstep(0.015, -0.015, body), halo = pow(saturate(1.0 - length(c)), 3.0);
                half round1 = sqrt(saturate(1.0 - c.x * c.x / (wide * wide)));
                half flame = exp(-dot((c - float2(0, -0.22)) * float2(4.2, 3.0), (c - float2(0, -0.22)) * float2(4.2, 3.0)));
                half ribs = 0.86 + 0.14 * cos(asin(clamp(c.x / wide, -1.0, 1.0)) * 9.0), rim = 1.0 - 0.65 * smoothstep(0.30, 0.33, abs(c.y));
                return half4(i.color * (paper * ((0.28 + 0.42 * round1) * ribs + flame * 1.5) * rim + halo * 0.20) + paper * flame * half3(0.5, 0.32, 0.08) * dot(i.color, 0.4), 1);
            }
            ENDHLSL
        }
    }
}
