// Light in wet air: halos round lamps and gates, traffic, craft trails. Quads turned to the eye, added on.
// uv0 = corner (-1..1). uv1.x = size (m); uv1.y = what: 0 a halo, 1 traffic (normal = how far it drives,
// colour alpha = where it starts), 10 + n the halo of gate n.
Shader "BombayBlues/Race Glow"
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
            #pragma multi_compile _ BB_RACE_DAY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Race.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; half3 color : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 corner : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                Varyings o;
                float3 at = positionOS.xyz;
                half level = 1.0;
                if (kind.y > 0.5 && kind.y < 1.5)
                {
                    float done = frac(color.a + _RaceTime * 15.0 / max(length(normal), 1.0));
                    at += normal * done;
                    level = saturate(min(done, 1.0 - done) * 25.0);
                }
                else if (kind.y > 9.5)
                {
                    float ahead = kind.y - 10.0 - _RaceNext;
                    level = abs(ahead) < 0.5 ? 1.0 : 0.0;
                }
#ifdef BB_RACE_DAY
                level *= 0.45;
#endif
                float3 world = TransformObjectToWorld(at);
                float3 toEye = GetCameraPositionWS() - world;
                float range = length(toEye);
                toEye /= max(range, 0.01);
                float3 right = normalize(cross(float3(0, 1, 0.001), toEye)), up = cross(toEye, right);
                // Never smaller than a pixel or two: dimmer instead.
                float size = max(kind.x, range * 0.0022);
                level *= kind.x * kind.x / (size * size) * exp(-range * 0.0032);
                world += (right * corner.x + up * corner.y) * size;
                o.positionCS = level > 0.002 ? TransformWorldToHClip(world) : float4(0, 0, -10, 1);
                o.corner = corner;
                o.color = color.rgb * level * (1.0 - _BBEnvDim);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0 - length(i.corner));
                return half4(i.color * (r * r * 0.55 + pow(r, 9.0) * 1.6), 1);
            }
            ENDHLSL
        }
    }
}
