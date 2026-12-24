// A sea of cloud seen from above: a surface that billows and drifts, lit by the low sun, thin light
// showing through its crests.
Shader "BombayBlues/Nature Clouds"
{
    Properties { _Lift ("Billows (m)", Float) = 22  _Across ("One billow across (m)", Float) = 260 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Lift, _Across;
            CBUFFER_END
            float Billow(float2 p, float lod)
            {
                float2 q = p / _Across;
                float2 d = _EscapeTime * float2(0.0016, 0.0007);
                float a = SAMPLE_TEXTURE2D_LOD(_NatDetail, sampler_NatDetail, q * 0.5 + d, lod + 2.0).a;
                float b = SAMPLE_TEXTURE2D_LOD(_NatDetail, sampler_NatDetail, q * 0.23 - d * 0.6, lod + 3.0).b;
                float c = SAMPLE_TEXTURE2D_LOD(_NatDetail, sampler_NatDetail, q * 1.3 + d * 1.7 + 0.4, lod + 2.0).b;
                return a * 0.25 + (1.0 - b) * 0.5 + (1.0 - c) * 0.25;
            }
            // The two broadest of its shapes: enough for its slope.
            float Swell(float2 p)
            {
                float2 q = p / _Across;
                float2 d = _EscapeTime * float2(0.0016, 0.0007);
                return (1.0 - SAMPLE_TEXTURE2D_LOD(_NatDetail, sampler_NatDetail, q * 0.23 - d * 0.6, 3.0).b) * 0.6
                    + (1.0 - SAMPLE_TEXTURE2D_LOD(_NatDetail, sampler_NatDetail, q * 1.3 + d * 1.7 + 0.4, 2.0).b) * 0.4;
            }
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float h : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.p = TransformObjectToWorld(positionOS.xyz);
                o.h = Billow(o.p.xz, 1.0);
                o.p.y += (o.h - 0.6) * _Lift;
                o.positionCS = TransformWorldToHClip(o.p);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float e = _Across * 0.012;
                float h = i.h, s = Swell(i.p.xz);
                float3 n = normalize(float3(s - Swell(i.p.xz + float2(e, 0)), e / _Lift * 0.35, s - Swell(i.p.xz + float2(0, e))));
                float3 eye = GetCameraPositionWS();
                float3 d = normalize(i.p - eye);
                float lit = saturate(dot(n, _NatSun.xyz) * 0.6 + 0.4);
                half3 color = lerp(_NatFogColor.rgb * 0.72, _NatFogColor.rgb * 1.12, smoothstep(0.35, 0.8, h));
                color += _NatSunColor.rgb * lit * lit * 0.34 * smoothstep(0.35, 0.75, h);
                color += _NatGlow.rgb * pow(saturate(dot(d, _NatSun.xyz)), 4.0) * 0.5;
                float range = distance(eye, i.p);
                float haze = 1.0 - exp(-range * _NatAir.x * 1.4);
                color = lerp(color, NatSkyBase(float3(d.x, 0.0, d.z)), haze);
                return half4(color * (1.0 - _BBEnvDim), 1);
            }
            ENDHLSL
        }
    }
}
