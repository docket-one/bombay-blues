// Everything in the Dome that isn't the screen, lit only by it: steps, chairs, stage and crowd.
// uv0.x = how far it sways (0..1), uv0.y = its own phase. uv1.x = what: 0 plain, 1 a person, 2 a light on the
// stage, 3 a raised phone; uv1.y = 1 at the edge of a shape, which catches the light behind it.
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dome.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 sway : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                Varyings o;
                float3 at = positionOS.xyz;
                float t = _DomeScene.w;
                // Heads move a little with the music; nobody moves as one.
                at.x += sin(t * (1.1 + sway.y * 0.7) + sway.y * 40.0) * 0.035 * sway.x;
                at.y += (sin(t * 2.1 + sway.y * 25.0) * 0.4 + _DomeBeat.x) * 0.030 * sway.x;
                // The screen is a huge soft light: strongest from the front and above.
                float3 to = normalize(float3(0, 26, 46) - at);
                half facing = saturate(dot(normal, to) * 0.6 + 0.4), sky = saturate(normal.y * 0.5 + 0.5);
                half3 light = _DomeLight.rgb * _DomeLevel;
                half3 lit = color.rgb * (light * (facing * 0.20 + sky * 0.16) + 0.004);
                if (kind.x > 2.5)
                {
                    half on = step(frac(sway.y * 7.31), 0.25 + 0.5 * _DomeBeat.y);
                    lit = color.rgb * (0.5 + 0.2 * sin(t * 1.3 + sway.y * 60.0));
                    at = on > 0.5 ? at : float3(0, -50, 0);
                }
                else if (kind.x > 1.5)
                    lit = color.rgb * (light * 1.1 + 0.05) * (0.7 + 0.8 * _DomeBeat.x);
                else
                    lit += light * kind.y * 0.20;
                o.positionCS = TransformObjectToHClip(at);
                o.color = lit * (1.0 - _BBEnvDim * 0.8);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(i.color, 1); }
            ENDHLSL
        }
    }
}
