// Water, black unless its place says otherwise: small waves, the room's light on them, and red where somebody went under.
Shader "BombayBlues/Hunter Water"
{
    Properties { _Red ("Blood: where it started, and how wide", Vector) = (0, 0, 0, 0)
        _Deep ("What colour it is, deep down", Vector) = (0.006, 0.030, 0.034, 0) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Red;
                float4 _Deep;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings vert(float4 p : POSITION) { Varyings o; o.world = TransformObjectToWorld(p.xyz); o.positionCS = TransformWorldToHClip(o.world); o.at = HunterPlace(o.world); return o; }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y; float2 q = i.world.xz;
                float2 slope = 0.10 * float2(cos(q.x * 2.3 + t * 1.3) + 0.6 * cos(q.x * 5.1 - q.y * 3.0 + t * 2.1), cos(q.y * 2.7 - t * 1.1) + 0.6 * cos(q.y * 6.3 + q.x * 2.0 - t * 1.9));
                float far = distance(q, _Red.xz);
                slope += _Red.w > 0.0 ? 0.22 * sin(far * 9.0 - t * 8.0) * exp(-far * 1.2) * normalize(q - _Red.xz + 1e-3) : 0;
                half3 n = normalize(half3(-slope.x, 1, -slope.y));
                float3 to = GetCameraPositionWS() - i.world; float range = length(to); half3 view = to / range;
                half edge = pow(1.0 - saturate(dot(n, view)), 4.0);
                half red = _Red.w <= 0.0 ? 0.0 : smoothstep(_Red.w, _Red.w * 0.45, far + 0.25 * sin(q.x * 4.0 + t) + 0.2 * sin(q.y * 5.0 - t * 1.4)) * (1.0 - _HunterToys);
                half3 deep = lerp(_Deep.rgb, half3(0.075, 0.001, 0.002), red);
                half3 light = HunterLight(i.at, n);
                half3 color = deep * light * 2.0 + light * (0.012 + 0.22 * edge) * (1.0 - 0.6 * red) + light * pow(saturate(dot(n, normalize(view + normalize(_HunterSun.xyz + half3(0, 0.3, 0))))), 90.0) * 0.8;
                half4 done = HunterFinish(color, range);
                done.a = lerp(0.72, 0.95, max(red, edge));
                return done;
            }
            ENDHLSL
        }
    }
}
