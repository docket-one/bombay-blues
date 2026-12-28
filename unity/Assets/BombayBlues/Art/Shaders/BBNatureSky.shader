// An Escape's sky, computed for every direction rather than photographed: it stays sharp, its clouds drift
// and the sun or moon is a real disc. At night, the Milky Way with its dust. Drawn at the far plane.
Shader "BombayBlues/Nature Sky"
{
    Properties
    {
        _CloudLit ("Cloud, lit", Color) = (0.2, 0.24, 0.32, 1)
        _CloudDark ("Cloud, underneath", Color) = (0.05, 0.07, 0.11, 1)
        _River ("Milky Way's pole", Vector) = (0.5, 0.35, -0.75, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+100" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _CloudLit, _CloudDark;
                float4 _River;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 d : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.d = positionOS.xyz;
                o.positionCS = TransformWorldToHClip(GetCameraPositionWS() + normalize(positionOS.xyz) * 10.0);
                #if UNITY_REVERSED_Z
                o.positionCS.z = 0.0;
                #else
                o.positionCS.z = o.positionCS.w * 0.999999;
                #endif
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.d);
                half3 color = NatSkyBase(d);
                float open = saturate(d.y * 5.0);
                float2 dome = d.xz / (max(d.y, 0.0) + 0.55);

                if (_NatAir.z > 0.0)
                {
                    float3 pole = normalize(_River.xyz);
                    float3 side = normalize(cross(pole, float3(0, 1, 0)));
                    float across = dot(d, pole);
                    float2 flow = float2(atan2(dot(d, cross(pole, side)), dot(d, side)), across);
                    half a = NatDetail(flow * float2(0.45, 0.9)).a, b = NatDetail(flow * float2(0.13, 0.38) + 0.3).b;
                    half c = NatDetail(flow * float2(0.21, 0.55) + 0.7).r, e = NatDetail(flow * 1.6).r;
                    float body = exp(-pow((across + (c - 0.5) * 0.16) / 0.19, 2.0));
                    float dust = smoothstep(0.42, 0.66, c * 0.7 + e * 0.3) * exp(-pow((across - 0.02) / 0.09, 2.0));
                    float heart = exp(-pow((flow.x - 0.9) / 0.75, 2.0));
                    half3 stars = lerp(half3(0.034, 0.050, 0.105), half3(0.150, 0.098, 0.088), heart);
                    color += stars * body * (0.25 + 0.95 * smoothstep(0.25, 0.8, c * 0.6 + a * 0.15 + b * 0.35)) * (1.0 - 0.8 * dust) * open * _NatAir.z;
                }

                float disc = _NatSun.w;
                if (disc > 0.0)
                {
                    float off = acos(clamp(dot(d, _NatSun.xyz), -1.0, 1.0)) / disc;
                    if (off < 1.15)
                    {
                        float3 right = normalize(cross(float3(0, 1, 0), _NatSun.xyz));
                        float2 face = float2(dot(d, right), dot(d, cross(_NatSun.xyz, right))) / disc;
                        half seas = _NatAir.z > 0.0 ? 0.66 + 0.5 * smoothstep(0.35, 0.65, NatDetail(face * 0.10 + 0.2).r * 0.6 + NatDetail(face * 0.21).r * 0.4) : 1.0;
                        color = lerp(color, _NatSunColor.rgb * 1.35 * seas, 1.0 - smoothstep(0.94, 1.03, off));
                    }
                }

                if (_NatAir.w > 0.0)
                {
                    float2 p = dome * 0.16 + _EscapeTime * float2(0.0011, 0.0004);
                    half thick = NatDetail(p).r * 0.5 + NatDetail(p * 2.3 + 0.4).g * 0.3 + NatDetail(p * 5.1).r * 0.2;
                    float cover = smoothstep(0.62 - 0.36 * _NatAir.w, 0.80 - 0.22 * _NatAir.w, thick);
                    half3 cloud = lerp(_CloudLit.rgb, _CloudDark.rgb, smoothstep(0.45, 0.75, thick));
                    cloud += _NatGlow.rgb * pow(saturate(dot(d, _NatSun.xyz)), 10.0) * 0.6;
                    color = lerp(color, cloud, cover * saturate(d.y * 3.5) * 0.92);
                }
                // A screen has few steps this dark: break them up so the sky has no bands.
                color += (NatDetail(i.positionCS.xy / 256.0).a - 0.5) * 0.004;
                return half4(max(color, 0.0) * (1.0 - _BBEnvDim), 1);
            }
            ENDHLSL
        }
    }
}
