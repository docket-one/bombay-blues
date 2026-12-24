// Rain and snow over GFC's pitch: one mesh of loose flakes, all moved here. They fall in the stadium, not with your
// head: a box of air round you that wraps as you pass through it. uv: corner; uv1 with COLOR.a: each one's own place.
Shader "BombayBlues/Football Weather"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "BBFootball.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float2 corner : TEXCOORD0)
            {
                Varyings o;
                float3 seed = positionOS.xyz;
                bool rain = _Rain > _Snow;
                float3 box = rain ? float3(14, 9, 14) : float3(10, 7, 10);
                half own = frac(seed.x * 31.7 + seed.y * 17.3);
                float3 fall = rain ? float3(1.1, -12.5 - own * 3.0, 0.5) : float3(0.45, -0.95 - own * 0.55, 0.25);
                float3 eyeWS = GetCameraPositionWS(), middle = TransformWorldToObject(eyeWS);
                float3 at = seed * box + fall * _PulseTime;
                if (!rain)
                    at.xz += sin(_PulseTime * (0.7 + own) + own * 40.0 + float2(0, 1.6)) * 0.28;
                at = middle + (frac((at - middle) / box) - 0.5) * box;
                float3 world = TransformObjectToWorld(at), to = eyeWS - world;
                float far = length(to);
                float3 up = rain ? normalize(TransformObjectToWorldDir(fall)) : normalize(cross(to, float3(1, 0, 0.01)));
                float3 side = normalize(cross(up, to));
                // Never thinner than a dot of the screen: fainter instead.
                float wide = rain ? 0.0048 : 0.012 + own * 0.013, seen = max(wide, far * 0.0011);
                world += side * corner.x * seen + up * corner.y * (rain ? 0.20 + own * 0.16 : seen);
                o.positionCS = TransformWorldToHClip(world);
                // Nothing right in front of your eyes, none through the floor.
                half show = saturate((far - 0.9) / 1.2) * saturate((box.x * 0.5 - far) / 2.0) * step(0.02, at.y) * wide / seen;
                half3 tint = lerp(half3(0.62, 0.72, 0.88), at.z > 0 ? half3(1.0, 0.45, 0.85) : half3(0.40, 0.85, 1.0), _Neon * 0.7);
                o.color = half4(tint * (rain ? 0.85 : 0.95) + PulseLight(world, half3(0, 1, 0), 1.0) * 0.5, rain ? 0.12 : 0.7) * show * max(_Rain, _Snow);
                o.uv = corner;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half shape = _Rain > _Snow ? (1.0 - abs(i.uv.x)) * (1.0 - abs(i.uv.y)) * 1.6 : smoothstep(1.0, 0.35, length(i.uv));
                return i.color * shape * (1.0 - _BBEnvDim * 0.8);
            }
            ENDHLSL
        }
    }
}
