// The water with nothing in it, on a ball round the eye; near the top, the underside of the waves.
Shader "BombayBlues/Abyss Sea"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Abyss.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; };
            Varyings vert(float4 p : POSITION)
            {
                Varyings o;
                o.p = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 way = normalize(i.p - eye);
                float depth = -eye.y;
                half3 color = AbyssSea(way, depth);
                if (way.y > 0.08)
                {
                    float far = depth / way.y;
                    float2 at = eye.xz + way.xz * far;
                    half4 a = AbyssTextureLow(at * 0.031 + _AbyssTime * 0.010), b = AbyssTextureLow(at * 0.074 - _AbyssTime * 0.013);
                    float3 n = normalize(float3(a.r + b.r - 1.0, -1.6, a.g + b.g - 1.0));
                    // Inside the window you see the sky; outside it, the sea again.
                    half window = smoothstep(0.60, 0.74, dot(way, -n));
                    half3 top = lerp(half3(0.05, 0.22, 0.25), half3(0.75, 1.0, 0.95), window) + pow(saturate(dot(refract(way, n, 1.33), k_AbyssSun)), 60.0) * 6.0;
                    color += top * exp(-far * _AbyssWater.rgb * 1.15) * 0.9;
                }
                return AbyssFinish(color + AbyssMurk(eye, way, 60.0));
            }
            ENDHLSL
        }
    }
}
