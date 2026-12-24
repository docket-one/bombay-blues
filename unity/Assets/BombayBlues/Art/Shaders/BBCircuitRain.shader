// Rain hanging in the air, streaming back at speed (uv1.y < 0.5), the water a car throws up behind it (uv1.y 1),
// the glow round lamps and tail lights (2, 3), the shade under a car (4), rubber on the road (5: CircuitMarks),
// smoke and dust off a car's tyres (6, _CarSlide) and the sun in your eyes (7).
Shader "BombayBlues/Circuit Rain"
{
    Properties { [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            float4 _CarSlide;   // smoke, dust, and which way the tail is going (m/s across, m/s back)
            float _CarSun;
            struct Varyings { float4 positionCS : SV_POSITION; float3 corner : TEXCOORD0; half level : TEXCOORD1; half kind : TEXCOORD2; };
            Varyings vert(float4 place : POSITION, float2 corner : TEXCOORD0, float2 seed : TEXCOORD1)
            {
                Varyings o;
                float3 eye = CircuitEye();
                o.kind = seed.y;
                if (seed.y > 6.5)
                {
                    // Always in front of everything: glare is in your eye, not in the world.
                    float3 at = k_Sun, side = normalize(cross(float3(0, 1, 0), at));
                    float3 q = eye + (at + (side * corner.x + cross(at, side) * corner.y) * 0.62) * 500.0;
                    o.positionCS = TransformWorldToHClip(mul(_CircuitTo, float4(q, 1)).xyz);
                    o.positionCS.z = o.positionCS.w * (UNITY_NEAR_CLIP_VALUE * 0.999);
                    o.corner = float3(corner, 4);
                    o.level = CircuitDay() * _CarSun;
                    return o;
                }
                if (seed.y > 5.5)
                {
                    // Each puff is left where it was made, so from the car it runs back and off to one side, growing as it goes.
                    float age = frac(place.x + _CircuitTime * 0.62), t = age * 1.6;
                    float dusty = step(seed.x, _CarSlide.y / max(_CarSlide.x + _CarSlide.y, 0.001));
                    float3 from = float3((place.y > 0.5 ? 0.78 : -0.78) + (frac(place.y * 2.0) - 0.5) * 0.3, 0.18, -3.75);
                    from += float3(_CarSlide.z * t * 0.55 + (place.z - 0.5) * t * 1.6, t * (0.55 + place.z * 0.9), -min(_CarSlide.w, 24.0) * t * (0.35 + 0.5 * place.z));
                    from = CircuitPlace(TransformObjectToWorld(from));
                    float size = 0.35 + t * (1.5 + place.z);
                    float3 to = normalize(eye - from), side = normalize(cross(float3(0, 1, 0), to));
                    float turn = place.z * 6.28 + t, C = cos(turn), S = sin(turn);
                    o.positionCS = TransformWorldToHClip(mul(_CircuitTo, float4(from + (side * corner.x + cross(to, side) * corner.y) * size, 1)).xyz);
                    o.corner = float3(corner.x * C - corner.y * S, corner.x * S + corner.y * C, 5.0 + place.z);
                    o.level = pow(1.0 - age, 1.6) * saturate(age * 9.0) * saturate(max(_CarSlide.x, _CarSlide.y)) * 0.42 * saturate(distance(eye, from) * 0.35 - 0.35) * (1.0 - 0.75 * _CircuitWet);
                    o.kind = dusty > 0.5 ? 6.6 : 6.0;
                    return o;
                }
                if (seed.y > 4.5)
                {
                    o.positionCS = TransformObjectToHClip(float3(place.x, place.y + 0.018, place.z));
                    o.corner = float3(corner.x, 0, 6.5);
                    o.level = seed.x * lerp(0.72, 0.25, _CircuitWet);
                    return o;
                }
                if (seed.y > 3.5)
                {
                    o.positionCS = TransformObjectToHClip(float3(corner.x * place.x, 0.02, place.z + corner.y * place.y));
                    o.corner = float3(corner, 2);
                    o.level = 0.88;
                    return o;
                }
                if (seed.y > 1.5)
                {
                    float3 lamp = CircuitPlace(TransformObjectToWorld(place.xyz));
                    float3 at = normalize(eye - lamp), side = normalize(cross(float3(0, 1, 0), at));
                    float grow = seed.x * (1.0 + _CircuitWet * 1.2) * (1.0 + distance(eye, lamp) * 0.006);
                    float3 q = lamp + at * 0.4 + (side * corner.x + cross(at, side) * corner.y) * grow;
                    o.positionCS = TransformWorldToHClip(mul(_CircuitTo, float4(q, 1)).xyz);
                    o.corner = float3(corner, 3);
                    o.level = seed.y > 2.5 ? max(_CircuitWet, _CircuitNight) * (0.35 + 0.65 * step(0.5, frac(_CircuitTime * 4.0))) : _CircuitNight * 0.8;
                    return o;
                }
                if (seed.y > 0.5)
                {
                    float age = frac(place.x + _CircuitTime * 1.1);
                    float3 from = CircuitPlace(TransformObjectToWorld(float3((place.y - 0.5) * 1.9 * (1.0 + age), 0.25 + age * 1.5 * place.z, -3.9 - age * 26.0)));
                    float size = 0.45 + age * 2.5;
                    float3 to = normalize(eye - from), right = normalize(cross(float3(0, 1, 0), to));
                    float3 p = from + (right * corner.x + float3(0, 1, 0) * corner.y * 0.8) * size;
                    o.positionCS = TransformWorldToHClip(mul(_CircuitTo, float4(p, 1)).xyz);
                    o.corner = float3(corner, 1);
                    o.level = (1.0 - age) * saturate(age * 6.0) * 0.17 * _CircuitWet * saturate(distance(eye, from) * 0.25 - 0.6);
                    return o;
                }
                const float3 box = float3(30, 16, 30), fall = float3(0.6, -9.0, 0.3);
                float3 local = (frac(place.xyz + (fall * _CircuitTime - eye) / box) - 0.5) * box;
                float3 past = fall - _CircuitVelocity.xyz;
                float speed = length(past), far = length(local);
                float3 along = past / max(speed, 0.01), across = normalize(cross(along, local) + float3(1e-4, 0, 0));
                float width = max(0.0020, far * 0.0010);
                float3 p = eye + local + across * corner.x * width + along * corner.y * min(speed * 0.0065, 0.42);
                half shown = step(seed.x, _CircuitWet) * saturate((far - 2.2) * 0.6) * saturate(1.25 - far / 15.0) * step(0.15, eye.y + local.y);
                o.positionCS = shown > 0.0 ? TransformWorldToHClip(mul(_CircuitTo, float4(p, 1)).xyz) : float4(0, 0, -10, 1);
                o.corner = float3(corner, 0);
                o.level = shown * 0.0019 / width;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 tint = lerp(half3(0.60, 0.64, 0.68), half3(0.34, 0.33, 0.34), _CircuitNight);
                half2 c = i.corner.xy;
                if (i.corner.z > 6.25)
                {
                    // Tread runs down the length of a mark, and its edges are softest.
                    half tread = 0.80 + 0.20 * cos(c.x * 14.0);
                    half a = i.level * tread * smoothstep(1.0, 0.72, abs(c.x));
                    return half4(half3(0.012, 0.011, 0.012) * a, a);
                }
                if (i.corner.z > 4.5)
                {
                    half2 q = c * 0.5 + 0.5;
                    half4 cloud = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.42 + frac(i.corner.z) * 5.0);
                    half thick = saturate((1.0 - dot(c, c)) * 1.5 - (1.0 - cloud.g) * 0.85) * i.level;
                    bool dust = i.kind > 6.3;
                    half3 tint = dust ? half3(0.56, 0.43, 0.28) : half3(0.74, 0.74, 0.76);
                    half3 lit = tint * lerp(lerp(half3(0.95, 0.86, 0.72), 0.62, _CircuitWet), 0.30, _CircuitNight) * (0.72 + 0.45 * cloud.r + 0.18 * c.y);
                    return half4(lit * thick * (1.0 - _BBEnvDim), thick);
                }
                if (i.corner.z > 3.5)
                {
                    half r = length(c), turn = atan2(c.y, c.x);
                    half rays = 0.55 + 0.45 * sin(turn * 6.0 + 0.7) * sin(turn * 13.0 + 2.0);
                    half glare = pow(saturate(1.0 - r), 3.0) * 0.55 + pow(saturate(1.0 - r), 7.0) * rays * 0.9;
                    half streak = saturate(1.0 - abs(c.y) * 42.0) * pow(saturate(1.0 - abs(c.x)), 3.0) * 0.30;
                    return half4(half3(1.0, 0.86, 0.62) * (glare + streak) * i.level * (1.0 - _BBEnvDim), 0);
                }
                if (i.corner.z > 2.5)
                {
                    half r = saturate(1.0 - length(c));
                    half3 glow = i.kind > 2.5 ? half3(1.0, 0.07, 0.04) : half3(1.0, 0.93, 0.80);
                    return half4(glow * (r * r * 0.30 + pow(r, 9.0) * 1.2 + (i.kind < 2.5 ? r * r * 0.5 * (saturate(1.0 - abs(c.y) * 26.0) + saturate(1.0 - abs(c.x) * 26.0) * 0.5) : 0.0)) * i.level * (1.0 - _BBEnvDim), 0);
                }
                if (i.corner.z > 1.5)
                    return half4(0, 0, 0, i.level * smoothstep(1.0, 0.45, length(c * c) ) * lerp(1.0, 0.75, _CircuitNight));
                half shape = i.corner.z > 0.5 ? pow(saturate(1.0 - dot(i.corner.xy, i.corner.xy)), 1.5) : saturate(1.0 - abs(i.corner.x)) * saturate(1.0 - i.corner.y * i.corner.y) * 0.55;
                half a = shape * i.level;
                return half4(tint * a * (1.0 - _BBEnvDim), a);
            }
            ENDHLSL
        }
    }
}
