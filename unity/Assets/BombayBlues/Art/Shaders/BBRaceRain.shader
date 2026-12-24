// Rain the drone flies through. Drops hang in the course and wrap round the eye, each drawn as the line it
// makes past you: still rain falls, and at speed it streams at your face. Mesh from NatureKit.Drops.
Shader "BombayBlues/Race Rain"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ BB_RACE_DAY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Race.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; half level : TEXCOORD1; };
            Varyings vert(float4 place : POSITION, float2 corner : TEXCOORD0, float2 seed : TEXCOORD1)
            {
                Varyings o;
                const float3 box = float3(34, 20, 34);
#ifdef BB_RACE_DAY
                // By day it is dust and pollen: nothing to see until you fly fast through it.
                const float3 fall = float3(0.7, -0.15, 0.4);
#else
                const float3 fall = float3(0.8, -9.5, 0.4);
#endif
                float3 eye = RaceEye();
                float3 local = (frac(place.xyz + (fall * _RaceTime - eye) / box) - 0.5) * box;
                float3 past = fall - _RaceVelocity.xyz;
                float speed = length(past);
                float3 along = past / max(speed, 0.01);
                float far = length(local);
                float3 across = normalize(cross(along, local) + float3(1e-4, 0, 0));
                float width = max(0.0022, far * 0.0010);
                float3 p = eye + local + across * corner.x * width + along * corner.y * speed * 0.0075;
                // Nothing at the eyes, nothing under a roof.
                half shown = step(seed.x, _RaceRain) * saturate((far - 1.4) * 0.8) * saturate(1.25 - far / 17.0);
                o.positionCS = shown > 0.0 ? TransformWorldToHClip(mul(_RaceTo, float4(p, 1)).xyz) : float4(0, 0, -10, 1);
                o.corner = corner;
                o.level = shown * 0.0022 / width;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half shape = saturate(1.0 - abs(i.corner.x)) * saturate(1.0 - i.corner.y * i.corner.y);
                return half4(half3(0.42, 0.44, 0.56) * shape * i.level * (1.0 - _BBEnvDim), 1);
            }
            ENDHLSL
        }
    }
}
