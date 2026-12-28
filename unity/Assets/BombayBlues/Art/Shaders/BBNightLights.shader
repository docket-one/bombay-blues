// Small lights in a night: stars that twinkle, fireflies that wander
// and blink, embers rising from a fire, a lighthouse's turning beam, and now and then a shooting star. One mesh, one draw call, all moved in the vertex shader.
// Mesh: vertex = the light's centre; uv0 = corner (-1..1); uv1 = size (m), seed 0..1; uv2.x = kind
// (0 star, 1 firefly, 2 shooting star, 3 ember, 4 beam, 5 steady lamp). Colour from the vertex.
Shader "BombayBlues/Night Lights"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Lights"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _EscapeTime;
            float _EscapeSwell;
            float _BBEnvDim;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 corner : TEXCOORD0;
                float2 light : TEXCOORD1;
                float2 kind : TEXCOORD2;
            };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : COLOR; float2 corner : TEXCOORD0; };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 centre = TransformObjectToWorld(input.positionOS.xyz);
                float seed = input.light.y, size = input.light.x;
                float t = _EscapeTime;
                float level;
                float3 viewPosition;
                if (input.kind.x > 3.5 && input.kind.x < 4.5)
                {
                    // Seen from the side it is a long soft wedge; it brightens as it swings toward you.
                    float yaw = t * 0.55 + seed * 6.2832;
                    float3 along = float3(sin(yaw), 0.0, cos(yaw));
                    float reach = input.corner.x * 0.5 + 0.5;
                    float3 q = centre + along * reach * 70.0;
                    float3 toEye = normalize(GetCameraPositionWS() - centre);
                    float3 across = normalize(cross(along, toEye) + float3(0, 0.001, 0));
                    viewPosition = TransformWorldToView(q + across * input.corner.y * (0.5 + reach * size));
                    level = (1.0 - reach) * (0.35 + 2.5 * pow(saturate(dot(along, toEye)), 6.0));
                }
                else if (input.kind.x > 1.5 && input.kind.x < 2.5)
                {
                    // Every 26 s, a 0.9 s streak somewhere high ahead or to a side. Not under Reduce motion.
                    float beat = floor(t / 26.0 + seed);
                    float s = frac(t / 26.0 + seed) * 26.0 / 0.9;
                    float yaw = lerp(-1.4, 1.2, Hash(beat + 3.0)), pitch = lerp(0.55, 0.95, Hash(beat + 7.0));
                    float3 from = float3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch));
                    float3 along = normalize(cross(from, float3(0, 1, 0)) * (Hash(beat + 11.0) > 0.5 ? 1.0 : -1.0) - float3(0, 0.45, 0));
                    float head = saturate(s) * 0.42, tail = max(head - 0.16, 0.0);
                    float at = lerp(tail, head, input.corner.x * 0.5 + 0.5);
                    float3 a = normalize(from + along * at) * 300.0;
                    float3 across = normalize(cross(along, from));
                    viewPosition = TransformWorldToView(a + across * input.corner.y * size);
                    level = s < 1.0 && _EscapeSwell > 0.75 ? sin(s * PI) * (input.corner.x * 0.5 + 0.5) : 0.0;
                }
                else
                {
                    if (input.kind.x > 4.5)
                        level = 1.0;
                    else if (input.kind.x > 2.5)
                    {
                        float life = frac(t * (0.28 + 0.2 * seed) + seed * 17.0);
                        centre += float3(sin(life * 9.0 + seed * 30.0) * 0.10 * life + life * 0.25, life * 1.5, cos(life * 7.0 + seed * 50.0) * 0.12 * life);
                        level = (1.0 - life) * saturate(life * 12.0);
                    }
                    else if (input.kind.x > 0.5)
                    {
                        float3 wander = float3(sin(t * 0.31 + seed * 40.0) + 0.5 * sin(t * 0.83 + seed * 91.0),
                            0.5 * sin(t * 0.47 + seed * 63.0), cos(t * 0.27 + seed * 77.0));
                        centre += wander * 0.45;
                        level = pow(saturate(sin(t * (0.9 + seed * 0.7) + seed * 50.0)), 3.0);
                    }
                    else
                        level = 0.62 + 0.38 * sin(t * (1.3 + 3.0 * seed) + seed * 120.0) * sin(t * 0.7 + seed * 31.0);
                    viewPosition = TransformWorldToView(centre) + float3(input.corner * size, 0);
                }
                output.positionCS = TransformWViewToHClip(viewPosition);
                output.color = input.color.rgb * level * (1.0 - _BBEnvDim);
                output.corner = (input.kind.x > 1.5 && input.kind.x < 2.5) || (input.kind.x > 3.5 && input.kind.x < 4.5) ? float2(0, input.corner.y) : input.corner;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float r2 = dot(input.corner, input.corner);
                half shape = saturate(1.0 - r2);
                return half4(input.color * (shape * shape * 0.35 + pow(shape, 12.0)), 1);
            }
            ENDHLSL
        }
    }
}
