// Walls, floors and things. Light is in the box; what they are made of is the vertex colour and one shared grain.
Shader "BombayBlues/Hunter Room"
{
    Properties { [NoScaleOffset] _Strands ("Grain", 3D) = "" {} _Loose ("Loose thing", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Hunter.hlsl"
            TEXTURE3D(_Strands); SAMPLER(sampler_Strands);
            CBUFFER_START(UnityPerMaterial)
                half _Loose;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half4 tint : COLOR; float3 at : TEXCOORD0; half3 normal : TEXCOORD1; float3 world : TEXCOORD2; float2 uv : TEXCOORD3; };
            Varyings vert(float4 p : POSITION, half3 n : NORMAL, half4 tint : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.at = HunterPlace(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                o.tint = tint;
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half2 seen = HunterSeen(i.at);
                float3 to = GetCameraPositionWS() - i.world;
                float range = length(to);
                // Metre lines: what is left of a wall you can see through.
                float3 g = abs(frac(i.at + 0.5) - 0.5) / max(fwidth(i.at), 1e-4) + abs(n) * 99.0;
                half lines = saturate(1.6 - min(g.x, min(g.y, g.z)));
                if (seen.x > 0.5)
                    clip(max(lines, seen.y) - 0.35);
                half grain = SAMPLE_TEXTURE3D(_Strands, sampler_Strands, i.at * 0.9).g * 0.6 + SAMPLE_TEXTURE3D(_Strands, sampler_Strands, i.at * 0.11).g * 0.4;
                half3 color = i.tint.rgb * (0.80 + 0.40 * grain) * HunterLight(i.at, n) * i.tint.a;
                color = lerp(color, half3(0.05, 0.75, 1.0) * lines * 0.8, seen.x) + half3(0.2, 0.9, 1.0) * seen.y * 1.4;
                return HunterFinish(color, range);
            }
            ENDHLSL
        }
    }
}
