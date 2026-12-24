// The Pulse round a body: the body's own shape, swollen and torn into flame, drawn behind the player so face and
// number stay clear. Made of the silk picture sliding over itself.
Shader "BombayBlues/Football Aura"
{
    Properties
    {
        _PulseColor ("Light", Color) = (0.1, 0.5, 1, 1)
        _Pulse ("Pulse", Range(0, 1)) = 0
        _Swell ("Swell, metres", Float) = 0.15
        _Rise ("Rise, metres", Float) = 0.5
        _Scale ("Silk to the metre", Float) = 0.5
        _Centre ("Player", Vector) = (0, 0, 0, 0)
        _Drag ("Left behind", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "BBFootball.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _PulseColor; half _Pulse; float _Swell, _Rise, _Scale; float4 _Centre, _Drag;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half2 how : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, half3 normal : NORMAL)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(positionOS.xyz);
                half3 n = TransformObjectToWorldNormal(normal);
                float high = saturate((at.y - _Centre.y) / 1.7);
                // Tongues: some places climb, some don't, and the whole flame is left behind by speed.
                float3 p = at * 4.0;
                half tongue = 0.5 + 0.5 * sin(p.x * 1.9 + p.z * 1.3 + _PulseTime * 7.0) * sin(p.z * 2.3 - p.x * 0.9 - _PulseTime * 5.3 + p.y);
                half up = saturate(n.y * 0.7 + 0.45) * (0.25 + 0.75 * high);
                float3 out_ = at + n * _Swell * (0.6 + 0.4 * high) * _Pulse;
                out_ += (float3(0, _Rise, 0) + _Drag.xyz * (0.4 + 0.6 * high)) * (up * (0.25 + 0.9 * tongue) * _Pulse);
                o.positionCS = TransformWorldToHClip(out_);
                float3 toEye = normalize(GetCameraPositionWS() - out_);
                float3 right = normalize(float3(toEye.z, 0, -toEye.x));
                o.uv = float2(dot(out_ - _Centre.xyz, right), out_.y - _Centre.y);
                o.how = half2(abs(dot(n, toEye)), saturate((out_.y - at.y) / max(_Rise, 0.01)));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv * _Scale;
                half3 slow = SAMPLE_TEXTURE2D(_Silk, sampler_Silk, uv * 0.6 + float2(0.02, -0.42) * _PulseTime).rgb;
                half3 silk = SAMPLE_TEXTURE2D(_Silk, sampler_Silk, uv + (slow.gg - 0.5) * 0.22 + float2(-0.03, -0.85) * _PulseTime).rgb;
                half body = smoothstep(0.02, 0.85, i.how.x) * (1.0 - i.how.y * 0.75);
                half torn = saturate(slow.g * 0.55 + silk.g * 0.65 + body * 1.1 - 0.95) * (0.35 + 1.1 * body);
                torn = torn * torn * 1.5 + torn * 0.4;
                half4 light = Silk(silk.r * (0.4 + body), torn, _PulseColor.rgb);
                light.rgb += (_PulseColor.rgb * 0.5 + 0.25) * torn * body * body;
                light.a *= 0.6;
                return light * (saturate(torn) * _Pulse * (1.0 - _BBEnvDim * 0.8));
            }
            ENDHLSL
        }
    }
}
