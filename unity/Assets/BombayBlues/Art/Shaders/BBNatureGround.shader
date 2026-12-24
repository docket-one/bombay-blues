// Land: sand, earth, grass or snow by vertex colour, bare rock where it's steep, lit with relief finer
// than the mesh. Near the sea (uv0 = metres offshore, run-up reach) it is wet where the waves have been.
Shader "BombayBlues/Nature Ground"
{
    Properties
    {
        _Steep ("Bare rock", Color) = (0.2, 0.2, 0.2, 1)
        _SteepFrom ("Slope where rock begins (normal y)", Range(0, 1)) = 0.7
        _Relief ("Relief", Range(0, 3)) = 1
        _Scale ("Relief per metre", Float) = 0.6
        _Wet ("Wet all over", Range(0, 1)) = 0
        _Shine ("Snow sparkle", Range(0, 1)) = 0
        _Shade ("Shade under a thing: x, z, half width, half depth", Vector) = (0, 0, -9, -9)
        _Mat ("And another", Vector) = (0, 0, -9, -9)
        [Toggle] _Shore ("Has a shore", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            #include "BeachWaves.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Steep;
                float _SteepFrom, _Relief, _Scale, _Wet, _Shine, _Shore;
                float4 _Shade, _Mat;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 shore : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 shore : TEXCOORD2;
                half4 color : COLOR;
            };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                o.normal = TransformObjectToWorldNormal(i.normalOS);
                o.shore = i.shore;
                o.color = i.color;
                return o;
            }
            float Under(float2 p, float4 box, float soft)
            {
                return 1.0 - smoothstep(0.0, soft, length(max(abs(p - box.xy) - box.zw, 0.0)) + (box.z < 0.0 ? 9.0 : 0.0));
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                float range = distance(eye, i.p);
                float3 n = normalize(i.normal);
                // Walls take their relief from the side, so it never streaks down them.
                float2 flat2 = abs(n.y) > 0.55 ? i.p.xz : abs(n.x) > abs(n.z) ? i.p.zy : i.p.xy;
                half4 large = NatDetail(flat2 * _Scale * 0.11);
                half4 mid = NatDetail(flat2.yx * _Scale);
                half4 fine = NatDetail(flat2 * _Scale * 5.3);
                float near = exp(-range * 0.10);
                float3 bump = float3(large.r - 0.5, 0, large.g - 0.5) * 0.9 + float3(mid.r - 0.5, 0, mid.g - 0.5) * (0.35 + 0.65 * near) + float3(fine.r - 0.5, 0, fine.g - 0.5) * near * 0.8;
                float3 normal = normalize(n + bump * _Relief);
                float rock = 1.0 - smoothstep(_SteepFrom - 0.10, _SteepFrom + 0.10, normal.y + (mid.a - 0.5) * 0.25);
                half3 base = lerp(i.color.rgb, _Steep.rgb * (0.7 + 0.6 * large.a), rock);
                base *= 0.80 + 0.40 * lerp(0.5, fine.a, near) + (mid.a - 0.5) * 0.30;

                half3 shine = 0;
                if (_Shore > 0.5 && i.shore.x > -2.5)
                {
                    float beat = BeachBeat(i.p.xz);
                    float s = frac(beat) * BEACH_PERIOD;
                    float runup = BeachRunup(i.p.xz, beat, i.shore.y);
                    float reached = BEACH_RUNUP * i.shore.y * 0.86 * (s < 2.2 ? 0.55 : lerp(0.95, 0.55, saturate((s - 2.2) / 5.5)));
                    float wet = smoothstep(-0.30, 0.06, i.shore.x + max(reached, runup) + (mid.a - 0.5) * 0.12);
                    normal = normalize(lerp(normal, float3(0, 1, 0), wet * 0.86));
                    base *= 1.0 - 0.52 * wet;
                    float3 view = normalize(eye - i.p);
                    float3 mirror = reflect(-view, normal);
                    shine = wet * (0.04 + 0.7 * pow(1.0 - saturate(dot(view, normal)), 4.0)) * NatSkyBase(float3(mirror.x, abs(mirror.y), mirror.z));
                    shine += wet * _NatSunColor.rgb * pow(saturate(dot(mirror, _NatSun.xyz)), 90.0) * 1.2;
                }
                half3 color = base * NatLight(normal, i.p, i.color.a) + shine;
                if (_Wet > 0.0 || _Shine > 0.0)
                {
                    float3 view = normalize(eye - i.p);
                    float3 h = normalize(view + _NatSun.xyz);
                    color += _NatSunColor.rgb * pow(saturate(dot(normal, h)), 24.0) * _Wet * 0.35;
                    color += _NatSunColor.rgb * smoothstep(0.80, 0.92, fine.a) * near * _Shine * saturate(dot(n, _NatSun.xyz)) * 0.8 * (1.0 - rock);
                }
                color *= (1.0 - 0.6 * Under(i.p.xz, _Shade, 0.34)) * (1.0 - 0.4 * Under(i.p.xz, _Mat, 0.10));
                return half4(NatHaze(color, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
