// A player lying mirrored in GFC's glass pitch: the body's simple shape turned upside down and laid on the floor exactly
// where a mirror would show it to this eye. It takes the shadow's place, so it costs no more than one.
// _Ground: the floor's height in the world.
Shader "BombayBlues/Football Mirror"
{
    Properties
    {
        _BaseMap ("Suit", 2D) = "white" {}
        _PulseColor ("Pulse light", Color) = (0.2, 0.8, 1, 1)
        _Pulse ("Pulse", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            Stencil { Ref 5 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "BBFootball.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _PulseColor; half _Pulse;
            CBUFFER_END
            float _Ground;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, half3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(positionOS.xyz), eye = GetCameraPositionWS();
                float high = max(0.0, at.y - _Ground), over = max(eye.y - _Ground, 0.05);
                // Water moves it, more the further it is from the surface.
                at.x += sin(high * 9.0 + _PulseTime * 2.2) * high * (0.008 + 0.022 * _Rain);
                at.y = _Ground - high;
                at = lerp(eye, at, over / (over + high));
                at.y = _Ground + 0.012;
                o.positionCS = TransformWorldToHClip(at);
                o.uv = uv;
                half3 n = TransformObjectToWorldNormal(normal);
                half graze = pow(1.0 - saturate(normalize(eye - at).y), 3.0);
                o.light.rgb = 0.45 + 0.55 * saturate(n.y * 0.5 + 0.5) + _PulseColor.rgb * _Pulse * 1.2;
                o.light.a = saturate(0.50 + 0.45 * graze) * saturate(1.15 - high * 0.36) * (1.0 - 0.6 * _Snow);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.light.rgb + _PulseColor.rgb * _Pulse * 0.25;
                return half4(color * i.light.a, i.light.a * 0.9) * (1.0 - _BBEnvDim * 0.8);
            }
            ENDHLSL
        }
    }
}
