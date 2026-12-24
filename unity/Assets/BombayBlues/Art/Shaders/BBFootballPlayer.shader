// Players and the ball in GFC: drawn like animation, in two clean tones, with the stadium's lights along the
// edges. _Pulse lifts the edge into the player's own light.
Shader "BombayBlues/Football Player"
{
    Properties
    {
        _BaseMap ("Picture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _PulseColor ("Pulse light", Color) = (0.2, 0.8, 1, 1)
        _Pulse ("Pulse", Range(0, 1)) = 0
        _Skin ("Warm shade", Range(0, 1)) = 0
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _Tint, _PulseColor; half _Pulse, _Skin;
            CBUFFER_END
            half _BBEnvDim;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normal : TEXCOORD1; float3 toEye : TEXCOORD2; };
            Varyings vert(float4 positionOS : POSITION, half3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.toEye = GetCameraPositionWS() - world;
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal), eye = normalize(i.toEye);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb;
                half key = dot(n, half3(0.42, 0.80, -0.43));
                half lit = smoothstep(-0.02, 0.10, key);
                half3 shade = lerp(half3(0.46, 0.50, 0.70), half3(0.66, 0.42, 0.42), _Skin);
                half3 color = base * lerp(shade, half3(1.10, 1.07, 1.02), lit);
                // Grass throws a little green up from below.
                color += base * half3(0.02, 0.10, 0.03) * saturate(-n.y);
                half edge = 1.0 - saturate(dot(n, eye));
                half rim = smoothstep(0.62, 0.80, edge) * saturate(n.y * 0.6 + 0.55);
                color += rim * half3(0.42, 0.50, 0.60) * (0.35 + 0.65 * lit);
                // Tight to the outline, so the kit and number stay readable.
                half glow = _Pulse * smoothstep(0.45, 1.0, edge);
                color = color * (1.0 - glow * 0.35) + (_PulseColor.rgb * 1.3 + 0.15) * glow;
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
