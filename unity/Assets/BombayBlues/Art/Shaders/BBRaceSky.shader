// The sky over the race: low cloud lit from beneath, drifting, with a far flicker of lightning.
Shader "BombayBlues/Race Sky"
{
    Properties { [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Geometry+450" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ BB_RACE_DAY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Race.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 d : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(GetCameraPositionWS() + positionOS.xyz);
                o.d = mul((float3x3)_RaceFrom, positionOS.xyz);
                return o;
            }
            // Even gradients this dark show steps on a phone: a grain finer than one step hides them.
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.d);
                half3 color = RaceSky(d);
#ifdef BB_RACE_DAY
                {
                    // Fair-weather cloud, lit from the sun's side.
                    float2 at = d.xz / (max(d.y, 0.0) + 0.22);
                    half big = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, at * 0.045 + _RaceTime * 0.0006).b, small = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, at * 0.17 + _RaceTime * 0.0011).a;
                    half thick = smoothstep(0.50 - 0.22 * _RaceAir, 0.80, big * 0.75 + small * 0.33) * smoothstep(0.03, 0.20, d.y);
                    half toward = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, (at + k_Sun.xz * 0.35) * 0.045 + _RaceTime * 0.0006).b;
                    color = lerp(color, lerp(half3(0.95, 0.93, 0.90), half3(0.50, 0.57, 0.68), saturate((toward - 0.42) * 2.2)), thick * 0.88);
                    float sun = dot(d, k_Sun);
                    color += half3(1.0, 0.9, 0.7) * (smoothstep(0.99935, 0.99965, sun) * 2.0 + pow(saturate(sun), 220.0) * 0.6) * (1.0 - thick * 0.8);
                    return half4(color * (1.0 - _BBEnvDim), 1);
                }
#endif
                float2 q = d.xz / (max(d.y, 0.0) + 0.16);
                half a = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.052 + _RaceTime * 0.0016).a;
                half b = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.021 - _RaceTime * 0.0007).b;
                half cloud = smoothstep(0.30, 0.85, a * 0.55 + b * 0.6) * smoothstep(0.02, 0.22, d.y);
                float storm = floor(_RaceTime * 0.19);
                float since = frac(_RaceTime * 0.19) / 0.19;
                half flash = step(0.45, RaceHash(float2(storm, 3.0))) * exp(-since * 7.0) * (0.6 + 0.4 * sin(since * 55.0));
                float3 where3 = normalize(float3(RaceHash(float2(storm, 1.0)) - 0.5, 0.25, -0.5));
                color += cloud * lerp(half3(0.045, 0.020, 0.052), half3(0.010, 0.018, 0.030), saturate(-d.z)) ;
                color += flash * half3(0.34, 0.36, 0.52) * pow(saturate(dot(d, where3)), 5.0) * (0.35 + cloud);
                color += (RaceHash(i.positionCS.xy) - 0.5) * 0.0025;
                return half4(max(color, 0.0) * (1.0 - _BBEnvDim), 1);
            }
            ENDHLSL
        }
    }
}
