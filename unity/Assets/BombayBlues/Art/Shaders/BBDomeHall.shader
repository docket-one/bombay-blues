// Everything in the Dome that isn't the screen, lit by the picture on it (DomeSeen): steps, seats, walls and
// stage. uv1.x = what: 0 plain, 2 a light on the stage, 3 a small warm lamp that is always on.
// uv1.y = how polished it is: it mirrors the screen, sharply at 1.
Shader "BombayBlues/Dome Hall"
{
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
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dome.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; half4 normal : TEXCOORD1; float3 toEye : TEXCOORD2; };
            Varyings vert(float4 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 kind : TEXCOORD1)
            {
                Varyings o;
                half dim = 1.0 - _BBEnvDim * 0.8;
                if (kind.x > 2.5)
                    // House lights: down low while a show is on.
                    o.color = color.rgb * (0.30 + 0.35 * saturate(1.0 - _DomeLevel)) * dim;
                else if (kind.x > 1.5)
                    o.color = color.rgb * (_DomeLight.rgb * _DomeLevel * 1.2 + 0.05) * (0.7 + 0.9 * _DomeBeat.x) * dim;
                else
                {
                    // The screen is all round and above: each side takes the light from its own part of it.
                    half3 light = DomeSeen(normalize(normal + float3(0, 0.45, 0.25)), 5.0) * 0.55 + DomeSeen(normalize(normal + float3(0, 0.15, 0.10)), 4.0) * 0.45;
                    o.color = color.rgb * (light * 0.62 + _DomeLight.rgb * _DomeLevel * 0.03 + 0.003) * dim;
                }
                o.normal = half4(normal, kind.x > 0.5 ? 0.0 : kind.y);
                o.toEye = TransformWorldToObject(GetCameraPositionWS()) - positionOS.xyz;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 total = i.color;
                if (i.normal.w > 0.02)
                {
                    float3 n = normalize(i.normal.xyz), eye = normalize(i.toEye);
                    half facing = saturate(abs(dot(n, eye)));
                    half grazing = 1.0 - facing;
                    half sheen = 0.05 + 0.75 * grazing * grazing * grazing * grazing;
                    total += DomeSeen(reflect(-eye, n), lerp(4.5, 0.6, i.normal.w)) * sheen * i.normal.w * (1.0 - _BBEnvDim * 0.8);
                }
                return half4(total, 1);
            }
            ENDHLSL
        }
    }
}
