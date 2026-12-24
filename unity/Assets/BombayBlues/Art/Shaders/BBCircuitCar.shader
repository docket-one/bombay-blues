// A car, yours and theirs. uv1.x = what (make_car.py): 0 paint, 1 carbon, 2 rubber, 3 metal, 4 cloth, 5 the wheel's face,
// 6 a light, 7 mirror glass, 8 rim cover, 9 the dash. Colour a = how open to the sky.
Shader "BombayBlues/Circuit Car"
{
    Properties { _Livery ("Paint", 2D) = "white" {}  _Face ("Steering wheel", 2D) = "black" {}  _Dash ("Dash", 2D) = "black" {}  _Rear ("Behind you", 2D) = "gray" {}  [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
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
            #include "Circuit.hlsl"
            TEXTURE2D(_Livery); SAMPLER(sampler_Livery); TEXTURE2D(_Face); SAMPLER(sampler_Face); TEXTURE2D(_Dash); SAMPLER(sampler_Dash); TEXTURE2D(_Rear); SAMPLER(sampler_Rear);
            float4 _CarAt;      // metres round, metres across, wheel speed (turns a second), revs 0..1
            float _CarSun, _CarBrake;
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float4 uv : TEXCOORD2; float3 local : TEXCOORD3; half4 color : COLOR; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv0 : TEXCOORD0, float2 uv1 : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.p = CircuitPlace(world);
                o.n = CircuitTurn(TransformObjectToWorldNormal(normalOS));
                o.uv = float4(uv0, uv1);
                o.local = positionOS.xyz;
                o.color = color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = CircuitEye();
                float3 view = normalize(eye - i.p);
                float3 n = normalize(i.n);
                n = dot(n, view) < 0.0 ? normalize(n - 2.0 * dot(n, view) * view) : n;
                int kind = (int)floor(i.uv.z);
                half3 color = i.color.rgb;
                half open = lerp(0.34, 1.0, i.color.a);
                half rough = 0.5, shine = 0.04, metal = 0.0;
                half3 glow = 0;
                if (kind == 0) { color = SAMPLE_TEXTURE2D(_Livery, sampler_Livery, i.uv.xy).rgb; rough = 0.03; shine = 0.05; }
                else if (kind == 1)
                {
                    float2 w = i.local.xz * 260.0;
                    half weave = lerp(step(0.5, frac((floor(w.x) + floor(w.y)) * 0.25)), 0.5, saturate(max(fwidth(w.x), fwidth(w.y)) - 0.3));
                    color = max(color, 0.030) * (0.75 + 0.6 * weave);
                    rough = 0.22;
                }
                else if (kind == 2) { rough = 0.62; shine = 0.045; color = max(color, 0.042); color *= 1.0 + 0.5 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.xy * float2(3, 1)).g; }
                else if (kind == 3) { rough = 0.3; metal = 1.0; }
                else if (kind == 4) { rough = 1.0; shine = 0.015; color *= 0.75 + 0.5 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xy * 14.0).a; }
                else if (kind == 5) { color = SAMPLE_TEXTURE2D(_Face, sampler_Face, i.uv.xy).rgb; rough = 0.45; shine = 0.03; }
                else if (kind == 6)
                {
                    // Red at the back, and the rev lights: green, red, then blue at the top.
                    half3 rev = i.uv.x < 0.4 ? half3(0.05, 2.2, 0.25) : i.uv.x < 0.75 ? half3(2.6, 0.10, 0.05) : half3(0.25, 0.45, 3.2);
                    bool back = i.color.g < 0.5;
                    glow = back ? half3(3.4, 0.05, 0.03) * max(_CarBrake, step(0.5, frac(_CircuitTime * 4.0)) * max(_CircuitWet, _CircuitNight * 0.6)) : rev * step(i.uv.x, _CarAt.w);
                    color = back ? half3(0.20, 0.01, 0.01) : 0.02;
                }
                else if (kind == 7)
                {
                    glow = SAMPLE_TEXTURE2D(_Rear, sampler_Rear, float2(1.0 - i.uv.x, i.uv.y)).rgb;
                    return half4(glow * (1.0 - _BBEnvDim), 1);
                }
                else if (kind == 8) { rough = 0.2; float ring = frac(atan2(i.local.y, i.local.z) / 6.2832 * 5.0); color *= lerp(lerp(1.0, 2.6, step(ring, 0.18)), 1.3, saturate(_CarAt.z * 0.2)); }
                else if (kind == 9) { glow = SAMPLE_TEXTURE2D(_Dash, sampler_Dash, i.uv.xy).rgb * 1.15; color = 0.01; rough = 0.08; shine = 0.03; }
                half lamp = CircuitPool(_CarAt.x + dot(i.p - eye, _CircuitWay.xyz) * 0.0, _CarAt.y);
                half3 light = CircuitLight(n, _CarSun, lamp) * open;
                // Water beads on the paint and softens it.
                float3 nn = n;
                if (kind == 0 || kind == 1)
                {
                    half2 bead = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.local.xz * 5.0 + i.local.y).rg - 0.5;
                    nn = normalize(n + float3(bead.x, 0, bead.y) * 0.22 * _CircuitWet);
                }
                half glance = pow(1.0 - saturate(dot(nn, view)), 5.0);
                half3 mirror = CircuitMirror(reflect(-view, nn), rough) * saturate(open * 1.5);
                half3 tint = lerp(shine.xxx, color, metal);
                half3 lit = color * (1.0 - metal) * light + mirror * (tint + (1.0 - rough) * (0.75 - tint * 0.75) * glance + (kind == 2 ? 0.05 : 0.0) * glance) * (1.0 - rough * 0.6);
                float gleam = saturate(dot(reflect(-view, nn), k_Sun));
                lit += half3(1.0, 0.9, 0.72) * (pow(gleam, lerp(900.0, 14.0, sqrt(rough))) * lerp(5.0, 0.12, sqrt(rough)) + (kind == 0 ? 0.10 * pow(gleam, 24.0) : 0.0)) * _CarSun * CircuitDay() * saturate(open * 1.6);
                return half4(CircuitFinish(lit + glow, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
