// A tree photographed once (make_trees.py) and turned to face you, lit leaf by leaf. Position = its foot, normal.x = its
// height, uv0 = the corner, uv1 = which tree and how near the floodlights; colour = its own tint, a = sun.
Shader "BombayBlues/Circuit Tree"
{
    Properties { _Trees ("Trees", 2D) = "white" {}  _Facing ("Leaf directions", 2D) = "bump" {} }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            TEXTURE2D(_Trees); SAMPLER(sampler_Trees); TEXTURE2D(_Facing); SAMPLER(sampler_Facing);
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float4 uv : TEXCOORD1; float3 right : TEXCOORD2; half4 color : COLOR; };
            Varyings vert(float4 positionOS : POSITION, float3 high : NORMAL, float2 corner : TEXCOORD0, float2 what : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o;
                float3 foot = CircuitPlace(TransformObjectToWorld(positionOS.xyz));
                float3 to = CircuitEye() - foot;
                float3 right = normalize(float3(-to.z, 0, to.x) + float3(1e-4, 0, 0));
                float size = high.y;
                float sway = sin(_CircuitTime * 1.3 + foot.x + foot.z) * 0.012 * size * corner.y * corner.y;
                o.p = foot + right * ((corner.x - 0.5) * size + sway) + float3(0, (corner.y - 0.012) * size, 0);
                o.positionCS = TransformWorldToHClip(mul(_CircuitTo, float4(o.p, 1)).xyz);
                float mirrored = frac(foot.x * 3.7) > 0.5 ? 1.0 - corner.x : corner.x;
                o.uv = float4((floor(what.x) + lerp(0.004, 0.996, mirrored)) * 0.25, (step(0.5, frac(foot.x * 1.31 + foot.z * 2.17)) + lerp(0.002, 0.998, corner.y)) * 0.5, what.y, mirrored == corner.x ? 1.0 : -1.0);
                o.right = right;
                o.color = color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 leaf = SAMPLE_TEXTURE2D(_Trees, sampler_Trees, i.uv.xy);
                half cover = saturate((leaf.a - 0.42) / max(fwidth(leaf.a), 0.0001) + 0.5);
                clip(cover - 0.02);
                float3 t = SAMPLE_TEXTURE2D(_Facing, sampler_Facing, i.uv.xy).xyz * 2.0 - 1.0;
                float3 toward = float3(-i.right.z, 0, i.right.x);
                toward *= dot(toward, CircuitEye() - i.p) < 0.0 ? -1.0 : 1.0;
                float3 n = normalize(i.right * t.x * i.uv.w + float3(0, 1, 0) * t.z + toward * t.y);
                float3 view = normalize(CircuitEye() - i.p);
                // A tint above 1.6 is blossom: the leaves keep their light and shade and take its colour.
                half3 own = i.color.r > 1.6 ? lerp(leaf.rgb, dot(leaf.rgb, half3(0.4, 0.5, 0.1)) * 7.0 * (i.color.rgb - 1.0), smoothstep(0.0, 0.03, leaf.g - leaf.r * 0.9)) : leaf.rgb * i.color.rgb;
                half3 lit = own * 1.45 * CircuitLight(n, i.color.a, i.uv.z * saturate(1.25 - frac(i.uv.y * 2.0) * 0.7));
                // Sun coming through the leaves towards you.
                lit += own * half3(1.35, 1.45, 0.75) * pow(saturate(dot(-view, k_Sun) * 0.5 + 0.5), 3.0) * 0.45 * i.color.a * CircuitDay();
                return half4(CircuitFinish(lit, i.p, CircuitEye()), cover);
            }
            ENDHLSL
        }
    }
}
