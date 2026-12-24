// Ribbons and shafts of light that turn to each eye: the ball's comet, the pillar, bursts, floodlight shafts and the
// halo of the light bars. NORMAL: along it (zero: the points stay put). uv: side -1..1, along, half width, kind:
// 0 comet, 1 pillar, 2 shaft, 3 halo, 4 streak.
Shader "BombayBlues/Football Energy"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+15" "RenderPipeline" = "UniversalPipeline" }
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
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float3 along : NORMAL, half4 color : COLOR, float4 uv : TEXCOORD0)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(positionOS.xyz), way = TransformObjectToWorldDir(along, false);
                if (dot(way, way) > 1e-6)
                    at += normalize(cross(way, GetCameraPositionWS() - at) + 1e-5) * uv.x * uv.z;
                o.positionCS = TransformWorldToHClip(at);
                o.color = color;
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half side = abs(i.uv.x), t = i.uv.y;
                half4 light;
                if (i.uv.w < 1.5)
                {
                    bool comet = i.uv.w < 0.5;
                    float2 uv = comet ? float2(i.uv.x * 0.24 + 0.3, t * 0.9 + _PulseTime * 1.9) : float2(i.uv.x * 0.33, t * 2.2 - _PulseTime * 1.5);
                    half3 slow = SAMPLE_TEXTURE2D(_Silk, sampler_Silk, uv * 0.7 + 0.37).rgb;
                    half3 silk = SAMPLE_TEXTURE2D(_Silk, sampler_Silk, uv + (slow.gr - 0.4) * 0.2).rgb;
                    half fade = comet ? saturate(1.0 - t) : saturate(1.0 - t * 0.75);
                    half edge = 1.0 - side;
                    half torn = saturate((slow.g * 0.5 + silk.g * 0.6 + edge * 1.5 - 0.95 - (comet ? t * 0.6 : 0)) * 2.0);
                    light = Silk(silk.r * edge * 1.3, torn, i.color.rgb) * torn;
                    half core = saturate(1.0 - side * (comet ? 3.2 + t * 6.0 : 7.0 + sin(_PulseTime * 31.0)));
                    light.rgb += (lerp(i.color.rgb, 1, 0.8) * core * core * 1.8 + i.color.rgb * exp(-side * 5.0) * 0.7) * edge;
                    light = float4(light.rgb, saturate(light.a + core)) * fade * i.color.a;
                }
                else if (i.uv.w < 2.5)
                    light = half4(i.color.rgb * ((1.0 - side) * (1.0 - side) * (1.0 - t) * (1.0 - t) * i.color.a), 0);
                else if (i.uv.w < 3.5)
                    light = half4(i.color.rgb * (exp(-side * side * 7.0) * saturate(1.0 - side) * i.color.a), 0);
                else
                    light = half4(lerp(i.color.rgb, 1, saturate(1.0 - side * 2.0)) * (saturate(1.0 - side) * sin(3.14159 * saturate(t)) * i.color.a), 0);
                return light * (1.0 - _BBEnvDim * 0.8);
            }
            ENDHLSL
        }
    }
}
