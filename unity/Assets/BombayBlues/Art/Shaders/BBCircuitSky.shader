// The sky: sun and drifting cloud, a lid of rain, or stars over a glow; hills all round, or open water, or a city.
Shader "BombayBlues/Circuit Sky"
{
    Properties { [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 d : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.d = CircuitTurn(world - GetCameraPositionWS());
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.d);
                half3 color = CircuitSky(d);
                float2 q = d.xz / (abs(d.y) + 0.13);
                half4 a = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.045 + _CircuitTime * 0.0006);
                half4 b = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.13 - _CircuitTime * 0.0009);
                half body = a.b * 0.62 + b.g * 0.27 + a.r * 0.18;
                half cloud = smoothstep(lerp(0.53, 0.20, _CircuitWet), lerp(0.74, 0.80, _CircuitWet), body) * smoothstep(0.0, 0.10, d.y);
                half lit = saturate(0.5 + (a.g - b.b) * 1.3 + 0.35 * dot(d, k_Sun));
                half3 white = lerp(half3(0.60, 0.66, 0.76), half3(1.45, 1.36, 1.22), lit);
                half3 grey = lerp(half3(0.17, 0.19, 0.22), half3(0.46, 0.49, 0.53), lit);
                color = lerp(color, lerp(lerp(white, grey, _CircuitWet), half3(0.030, 0.028, 0.045), _CircuitNight), cloud * lerp(0.80, 0.9, _CircuitWet));
                float sun = saturate(dot(d, k_Sun));
                color += half3(1.0, 0.88, 0.68) * (smoothstep(0.99965, 0.9998, sun) * 9.0 + pow(sun, 380.0) * 1.2) * (1.0 - cloud * 0.8) * CircuitDay();
                float2 at = d.xz / (d.y + 0.35) * 110.0, star = floor(at);
                float2 off = frac(at) - 0.3 - 0.4 * float2(CircuitHash(star + 3.0), CircuitHash(star + 5.0));
                color += step(0.985, CircuitHash(star)) * saturate(1.0 - length(off) * 6.0) * pow(CircuitHash(star + 7.0), 3.0) * 1.3 * saturate(d.y * 5.0) * (1.0 - cloud) * _CircuitNight * (1.0 - _CircuitWet);
                // Two rows of hills, the far one paler.
                float turn = atan2(d.x, d.z);
                float far = 0.052 + 0.030 * sin(turn * 3.0 + 1.0) + 0.016 * sin(turn * 7.0) + 0.006 * sin(turn * 19.0 + 2.0);
                float near = 0.026 + 0.016 * sin(turn * 4.0 + 4.0) + 0.009 * sin(turn * 11.0) + 0.004 * a.r;
                half wood = 0.7 + 0.6 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2(turn * 5.0, d.y * 9.0)).g;
                // Each circuit's own height; none toward open water.
                half open = _CircuitSea.w > 0.0 ? smoothstep(1.0 - _CircuitSea.w - 0.10, 1.0 - _CircuitSea.w + 0.10, dot(normalize(d.xz + 1e-5), _CircuitSea.xz)) : 0.0;
                far = far * _CircuitHills.a * (1.0 - open);
                near = near * _CircuitHills.a * (1.0 - open);
                half city = _CircuitSea.y;
                if (city > 0.5)
                {
                    // Towers, two rows deep.
                    float block = floor(turn * 34.0), row2 = floor(turn * 21.0 + 0.4);
                    far = max(far, (0.012 + 0.085 * pow(CircuitHash(float2(row2, 5.0)), 2.2)) * (1.0 - open));
                    near = max(near, (0.010 + 0.050 * pow(CircuitHash(float2(block, 2.0)), 2.0)) * (1.0 - open));
                }
                half3 hill = lerp(lerp(lerp(_CircuitHills.rgb * 1.6, half3(0.30, 0.38, 0.46), 0.55), half3(0.25, 0.28, 0.30), _CircuitWet), half3(0.020, 0.020, 0.034), _CircuitNight);
                half3 slope = lerp(lerp(city > 0.5 ? half3(0.20, 0.24, 0.29) : _CircuitHills.rgb, half3(0.14, 0.165, 0.16), _CircuitWet), half3(0.010, 0.011, 0.018), _CircuitNight);
                float soft = fwidth(d.y) + 0.0006;
                color = lerp(color, hill * wood, 1.0 - smoothstep(far - soft, far + soft, d.y));
                color = lerp(color, slope * wood, 1.0 - smoothstep(near - soft, near + soft, d.y));
                half lights = step(lerp(0.985, 0.80, city), CircuitHash(floor(float2(turn * 260.0, d.y * 260.0)))) * step(d.y, max(far, near) - 0.004) * step(0.002, d.y);
                color += lights * half3(1.2, 0.8, 0.4) * _CircuitNight;
                color *= lerp(0.80, 1.05, _CircuitNight);
                color = saturate(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14));
                return half4(color * (1.0 - _BBEnvDim), 1);
            }
            ENDHLSL
        }
    }
}
