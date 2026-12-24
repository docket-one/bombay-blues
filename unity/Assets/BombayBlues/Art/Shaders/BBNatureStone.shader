// Rock, stones, wood, walls and cloth: solid things in an Escape, with grain laid on from three sides so
// nothing stretches. Vertex colour tints; a texture on the mesh's own UVs for cloth. uv1.x = flutter (m).
Shader "BombayBlues/Nature Stone"
{
    Properties
    {
        _Color ("Colour", Color) = (0.3, 0.3, 0.32, 1)
        [NoScaleOffset] _MainTex ("Cloth (mesh UVs)", 2D) = "white" {}
        _Scale ("Grain per metre", Float) = 1
        _Bump ("Relief", Range(0, 3)) = 1
        _Shine ("Damp shine", Range(0, 1)) = 0.2
        _Metal ("Metal: mirrors the sky", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Scale, _Bump, _Shine, _Cull, _Metal;
            CBUFFER_END
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 flutter : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 o : TEXCOORD0;
                float3 p : TEXCOORD1;
                float3 n : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 color : COLOR;
            };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.o = i.positionOS.xyz;
                o.p = TransformObjectToWorld(i.positionOS.xyz);
                float t = _EscapeTime * 4.2 + dot(o.p, float3(2.1, 0.4, 2.7));
                o.p += float3(0.35, 0.25, 1.0) * (sin(t) + 0.5 * sin(t * 2.3 + 1.0)) * i.flutter.x;
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = i.normalOS;
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n) * (front ? 1.0 : -1.0);
                float3 w = pow(abs(n), 4.0);
                w /= w.x + w.y + w.z;
                float3 q = i.o * _Scale;
                half4 a = NatDetail(q.zy), b = NatDetail(q.xz), c = NatDetail(q.xy);
                half4 g = a * w.x + b * w.y + c * w.z;
                half4 big = NatDetail(float2(q.x + q.y * 0.5, q.z - q.y * 0.5) * 0.31);
                float3 relief = float3(0, a.g - 0.5, a.r - 0.5) * w.x + float3(b.r - 0.5, 0, b.g - 0.5) * w.y + float3(c.r - 0.5, c.g - 0.5, 0) * w.z;
                float3 normal = normalize(TransformObjectToWorldDir(n + (relief + float3(big.r - 0.5, 0, big.g - 0.5) * 0.8) * _Bump));
                half3 base = _Color.rgb * i.color.rgb * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * (0.62 + 0.42 * g.a + 0.36 * big.r);
                float3 eye = GetCameraPositionWS();
                float3 view = normalize(eye - i.p);
                half3 color = base * NatLight(normal, i.p, i.color.a);
                color += _Shine * _NatSunColor.rgb * pow(saturate(dot(normal, normalize(view + _NatSun.xyz))), 40.0) * i.color.a;
                color += _Shine * pow(1.0 - saturate(dot(normal, view)), 4.0) * _NatHorizon.rgb * 0.8;
                if (_Metal > 0.0)
                {
                    // Polished: the bright sky above its horizon line, the dark ground below.
                    float3 mirror = reflect(-view, normal);
                    half3 around = lerp(_NatBounce.rgb * 0.6, NatSkyBase(float3(mirror.x, max(mirror.y, 0.0), mirror.z)) * 1.5, smoothstep(-0.18, 0.12, mirror.y));
                    around += _NatSunColor.rgb * pow(saturate(dot(mirror, _NatSun.xyz)), 24.0);
                    around += _NatFireColor.rgb * pow(saturate(dot(mirror, normalize(_NatFire.xyz - i.p))), 12.0) * 0.8;
                    color = lerp(color, base * around * 1.9 + color * 0.25, _Metal);
                }
                return half4(NatHaze(color, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
