// Everything built beside the road. uv1.x = what: 0 painted, 1 people, 2 a board from _Boards, 3 a lamp, 4 windows.
// uv1.y = how near the floodlights; colour a = sun let through.
Shader "BombayBlues/Circuit Side"
{
    Properties { _Boards ("Boards", 2D) = "white" {}  _Crowd ("People", 2D) = "black" {}  [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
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
            TEXTURE2D(_Boards); SAMPLER(sampler_Boards); TEXTURE2D(_Crowd); SAMPLER(sampler_Crowd);
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float4 uv : TEXCOORD2; half4 color : COLOR; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv0 : TEXCOORD0, float2 uv1 : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.p = CircuitPlace(world);
                o.n = CircuitTurn(TransformObjectToWorldNormal(normalOS));
                o.uv = float4(uv0, uv1);
                o.color = color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = CircuitEye();
                float3 n = normalize(i.n);
                n = dot(n, eye - i.p) < 0.0 ? -n : n;
                int kind = (int)(i.uv.z + 0.5);
                half3 color = i.color.rgb;
                half3 glow = 0;
                half grime = 0.82 + 0.36 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2(i.p.x + i.p.z, i.p.y) * 0.12).g;
                if (kind == 1)
                {
                    // One person to a seat, from a sheet of sixteen; some seats are empty and show their colour.
                    float2 cell = floor(i.uv.xy), f = i.uv.xy - cell;
                    float who = CircuitHash(cell);
                    float2 pick = floor(float2(who * 4.0, frac(who * 37.0) * 4.0));
                    float2 size = fwidth(i.uv.xy) * 0.25;
                    half4 person = SAMPLE_TEXTURE2D_GRAD(_Crowd, sampler_Crowd, (pick + saturate(float2(f.x, f.y * 1.5 - 0.5))) * 0.25, float2(size.x, 0), float2(0, size.y));
                    // White on the sheet is cloth; most of them came in our red.
                    float shop = frac(who * 91.0);
                    half3 shirt = shop < 0.42 ? half3(0.85, 0.10, 0.04) : shop < 0.60 ? half3(0.92, 0.88, 0.78) : shop < 0.74 ? half3(0.95, 0.55, 0.08) : shop < 0.88 ? half3(0.10, 0.45, 0.48) : half3(0.16, 0.22, 0.60);
                    half white = saturate(1.0 - (max(person.r, max(person.g, person.b)) - min(person.r, min(person.g, person.b))) * 7.0);
                    half here = step(0.07, frac(who * 53.0));
                    // Between heads you see the row behind, not a wall of seats.
                    clip(max(person.a * here - 0.35, 0.56 - f.y));
                    half3 dressed = person.rgb * lerp(1.5, shirt * 1.6, white);
                    color = lerp(color * 0.35, dressed, saturate(person.a * 1.6 - 0.3) * here);
                    // Far off, the people run together.
                    half far = saturate(max(size.x, size.y) * 9.0 - 0.8);
                    color = lerp(color, half3(0.30, 0.17, 0.12) * (0.55 + 0.9 * who), far * 0.75);
                    glow = step(0.9985, frac(who * 7.0 + _CircuitTime * 0.31)) * step(length((f - float2(0.5, 0.72)) * float2(0.56, 0.98)), 0.06) * half3(1.4, 1.5, 1.7);
                    n = normalize(n + float3(0, 0.4, 0));
                }
                else if (kind == 2)
                {
                    color = SAMPLE_TEXTURE2D(_Boards, sampler_Boards, i.uv.xy).rgb;
                    glow = color * 0.22 * _CircuitNight;
                }
                else if (kind == 3)
                    glow = lerp(half3(0.10, 0.10, 0.10), half3(7.0, 6.6, 5.8), _CircuitNight);
                else if (kind == 4)
                {
                    float2 pane = abs(frac(i.uv.xy) - 0.5);
                    half glass = step(max(pane.x, pane.y), 0.44);
                    half3 seen = CircuitMirror(reflect(normalize(i.p - eye), n), 0.05);
                    half on = step(0.35, CircuitHash(floor(i.uv.xy)));
                    color = lerp(color, 0.02, glass);
                    glow = glass * (seen * 0.55 + on * half3(1.1, 0.80, 0.45) * lerp(0.10, 0.85, _CircuitNight));
                }
                half3 lit = color * (kind == 1 ? 1.0 : grime) * CircuitLight(n, i.color.a, i.uv.w) + glow;
                return half4(CircuitFinish(lit, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
