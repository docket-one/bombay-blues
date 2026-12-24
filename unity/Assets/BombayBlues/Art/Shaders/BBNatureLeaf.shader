// Leaves and grass, every one a real blade: they bend in the wind, more toward their tips, and light comes
// through them from behind. Vertex colour with shade in alpha; uv0 = sway (m), its own phase.
Shader "BombayBlues/Nature Leaf"
{
    Properties { _Wind ("Wind", Range(0, 3)) = 1  _Shine ("Wet shine", Range(0, 1)) = 0.1 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Wind, _Shine;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 sway : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : COLOR; half3 through : TEXCOORD0; float3 p : TEXCOORD1; float3 n : TEXCOORD2; half shade : TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.p = TransformObjectToWorld(i.positionOS.xyz);
                float t = _EscapeTime;
                float gust = 0.6 + 0.4 * sin(t * 0.37 + dot(o.p.xz, float2(0.11, 0.07)));
                float phase = i.sway.y * 6.28 + dot(o.p.xz, float2(0.21, 0.17));
                float3 bend = float3(sin(t * 1.15 + phase) * 0.6 + 0.5, -0.12, cos(t * 0.9 + phase * 1.3) * 0.5) + 0.22 * sin(t * 3.7 + phase * 3.0);
                o.p += bend * gust * i.sway.x * _Wind;
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color.rgb;
                o.through = i.color.rgb * half3(1.1, 1.2, 0.5) * _NatSunColor.rgb * 0.45;
                o.shade = i.color.a;
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n) * (front ? 1.0 : -1.0);
                float3 eye = GetCameraPositionWS();
                float3 view = normalize(eye - i.p);
                half3 color = i.color * NatLight(n, i.p, i.shade) * lerp(0.55, 1.0, i.shade);
                color += i.through * saturate(-dot(n, _NatSun.xyz)) * i.shade;
                color += _Shine * _NatSunColor.rgb * pow(saturate(dot(n, normalize(view + _NatSun.xyz))), 28.0) * i.shade;
                return half4(NatHaze(color, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
