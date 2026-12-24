// The Pulse: strands of light round players and the ball (PulseLight), and the ball's own glow. Each strand turns
// to face each eye, white in the middle and coloured outside, with fire running along it. It only adds light.
// uv: x side, y how far along, z width in metres (below zero: a round glow of that size), w a seed.
Shader "BombayBlues/Football Light"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "BBFootball.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float3 along : NORMAL, half4 color : COLOR, float4 uv : TEXCOORD0)
            {
                Varyings o;
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 at = positionOS.xyz, toEye = normalize(eye - at);
                if (uv.z >= 0)
                {
                    // Narrow at the root, full in the middle, gone at the tip.
                    half wide = uv.z * saturate(uv.y * 4.0 + 0.25) * pow(1.0 - uv.y, 0.6);
                    at += normalize(cross(along, toEye) + 1e-5) * uv.x * wide;
                }
                else
                {
                    float3 right = normalize(cross(float3(0, 1, 0), toEye));
                    at += (right * uv.x + cross(toEye, right) * (uv.y * 2.0 - 1.0)) * -uv.z;
                }
                o.positionCS = TransformObjectToHClip(at);
                o.color = color;
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 total;
                if (i.uv.z >= 0)
                {
                    half flow = Noise(float2(i.uv.y * 7.0 - _PulseTime * 3.2, i.uv.x * 1.6 + i.uv.w * 40.0));
                    half middle = abs(i.uv.x + (flow - 0.5) * 0.7);
                    half fade = 1.0 - i.uv.y * i.uv.y;
                    half soft = saturate(1.0 - middle);
                    half core = saturate(1.0 - middle * 7.0);
                    half torn = smoothstep(0.25 + i.uv.y * 0.45, 0.85, flow + soft * 0.45);
                    total = (i.color.rgb * soft * soft * 0.55 * (0.4 + torn) + lerp(i.color.rgb, 1.0, 0.85) * core * (0.35 + torn) * 1.2) * i.color.a * fade;
                }
                else
                {
                    float2 p = float2(i.uv.x, i.uv.y * 2.0 - 1.0);
                    half r = length(p);
                    half halo = saturate(1.0 - r);
                    half rays = 0.7 + 0.3 * sin(atan2(p.y, p.x) * 7.0 + _PulseTime * 2.0 + i.uv.w * 9.0);
                    half cross_ = saturate(1.0 - abs(p.y) * 26.0) * halo * halo + saturate(1.0 - abs(p.x) * 34.0) * halo * halo * halo;
                    total = (i.color.rgb * halo * halo * halo * rays * 1.5 + lerp(i.color.rgb, 1, 0.7) * cross_ + saturate(1.0 - r * 5.0) * 1.1) * i.color.a;
                }
                return half4(total * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
