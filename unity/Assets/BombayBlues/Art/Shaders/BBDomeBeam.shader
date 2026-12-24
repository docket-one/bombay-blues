// Light in the hall's air. Beams from the stage and rim, turned to face the eye and swung with the music;
// and lanterns that leave the screen and rise past the seats. All added on, so nothing needs sorting.
// normal = which way a beam points at rest. uv0.x = across (-1..1), uv0.y = along (0..1).
// uv1.x = its phase; uv1.y: 0 a beam, 1 a lantern (normal = where it starts).
Shader "BombayBlues/Dome Beam"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dome.hlsl"
            float4 _DomeShine;   // how strong beams and lanterns are
            struct Varyings { float4 positionCS : SV_POSITION; float3 across : TEXCOORD0; half3 color : TEXCOORD1; };
            Varyings vert(float4 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                Varyings o;
                float t = _DomeScene.w;
                o.across = float3(uv, kind.y);
                float3 world;
                if (kind.y < 0.5)
                {
                    float swing = sin(t * 0.33 + kind.x * 6.28) * 0.34, lift = sin(t * 0.21 + kind.x * 11.0) * 0.22;
                    float3 way = normalize(normal + float3(swing, lift, 0.0));
                    float3 from = TransformObjectToWorld(positionOS.xyz);
                    float3 dir = TransformObjectToWorldDir(way);
                    world = from + dir * uv.y * 58.0;
                    float3 eye = GetCameraPositionWS() - world;
                    float3 right = normalize(cross(dir, eye));
                    world += right * uv.x * (0.10 + uv.y * 1.5);
                    // Gone where it passes close to your face.
                    half close = saturate((length(eye) - 3.0) * 0.14);
                    o.color = (color.rgb * 0.4 + _DomeLight.rgb * 0.9) * _DomeShine.x * (0.25 + 0.9 * _DomeBeat.x) * close;
                }
                else
                {
                    float rise = frac(kind.x + t * 0.011 * (0.7 + frac(kind.x * 13.0) * 0.6));
                    float3 at = normal + float3(sin(t * 0.25 + kind.x * 50.0) * 1.2, rise * 44.0, cos(t * 0.19 + kind.x * 31.0) * 1.2);
                    float3 centre = TransformObjectToWorld(at);
                    float3 eye = normalize(GetCameraPositionWS() - centre);
                    float3 right = normalize(cross(float3(0, 1, 0), eye));
                    world = centre + (right * uv.x + float3(0, 1, 0) * uv.y * 1.25) * 1.05;
                    o.color = color.rgb * _DomeShine.y * saturate(rise * 9.0) * saturate((1.0 - rise) * 5.0) * (0.85 + 0.15 * sin(t * 3.7 + kind.x * 70.0));
                }
                o.positionCS = dot(o.color, 1) > 0.003 ? TransformWorldToHClip(world) : float4(0, 0, -10, 1);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (i.across.z < 0.5)
                {
                    half core = 1.0 - abs(i.across.x);
                    half fade = 1.0 - i.across.y;
                    return half4(i.color * core * core * fade * fade * smoothstep(0.0, 0.02, i.across.y) * 0.34, 1);
                }
                // A paper lantern: brighter at the flame, narrower at the foot, in a soft halo.
                float2 c = i.across.xy;
                float body = max(abs(c.x) * (1.0 + c.y * 0.22) - 0.26, abs(c.y) - 0.36);
                half paper = smoothstep(0.03, -0.03, body), halo = pow(saturate(1.0 - length(c)), 3.0);
                return half4(i.color * (paper * (0.55 + 0.9 * saturate(0.3 - c.y * 1.6)) + halo * 0.22), 1);
            }
            ENDHLSL
        }
    }
}
