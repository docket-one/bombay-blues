// The pit crew. Every pose is a row in a picture of points (CircuitSetup makes it from crew.bytes), so nothing is worked out on
// the processor. uv0 = place on the overalls; uv1.x = which point; uv1.y = what: 0 overalls, 1 helmet or tool shell, 2 visor,
// 3 gloves, boots and rubber, 4 metal, 5 hose.
Shader "BombayBlues/Circuit Crew"
{
    Properties { [NoScaleOffset] _Points ("Points", 2D) = "black" {}  [NoScaleOffset] _Turns ("Normals", 2D) = "bump" {}  _Suit ("Overalls", 2D) = "gray" {}  _Main ("Colour", Color) = (0.05,0.1,0.3,1)  _Second ("Second colour", Color) = (0.8,0.1,0.05,1)  _Trim ("Trim", Color) = (0.9,0.88,0.8,1)  [NoScaleOffset] _Detail ("Grain", 2D) = "gray" {} }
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
            TEXTURE2D(_Points); TEXTURE2D(_Turns); TEXTURE2D(_Suit); SAMPLER(sampler_Suit);
            float4 _Points_TexelSize;
            half4 _Main, _Second, _Trim;
            float _CrewNow, _CrewSeed, _CarSun;     // which pose; so no two breathe together
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float3 local : TEXCOORD3; };
            Varyings vert(float4 positionOS : POSITION, float2 uv0 : TEXCOORD0, float2 uv1 : TEXCOORD1)
            {
                Varyings o;
                int which = (int)(uv1.x + 0.5), last = (int)_Points_TexelSize.w - 1, row = clamp((int)floor(_CrewNow), 0, last), next = min(row + 1, last);
                float t = saturate(_CrewNow - row);
                float3 p = lerp(LOAD_TEXTURE2D_LOD(_Points, int2(which, row), 0).xyz, LOAD_TEXTURE2D_LOD(_Points, int2(which, next), 0).xyz, t);
                float3 n = lerp(LOAD_TEXTURE2D_LOD(_Turns, int2(which, row), 0).xyz, LOAD_TEXTURE2D_LOD(_Turns, int2(which, next), 0).xyz, t) * 2.0 - 1.0;
                // Breath and balance.
                p.xz += float2(sin(_CircuitTime * 1.1 + _CrewSeed * 5.0), cos(_CircuitTime * 0.9 + _CrewSeed * 9.0)) * 0.006 * saturate(p.y - 0.3);
                float3 world = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(world);
                o.p = CircuitPlace(world);
                o.n = CircuitTurn(TransformObjectToWorldNormal(n));
                o.uv = float3(uv0, uv1.y);
                o.local = p;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = CircuitEye(), view = normalize(eye - i.p), n = normalize(i.n);
                n = dot(n, view) < 0.0 ? -n : n;
                int kind = (int)(i.uv.z + 0.5);
                half3 color;
                half rough = 0.9, shine = 0.02, metal = 0.0;
                if (kind == 0)
                {
                    half3 made = SAMPLE_TEXTURE2D(_Suit, sampler_Suit, i.uv.xy).rgb;
                    color = lerp(lerp(_Main.rgb, _Second.rgb, made.r), _Trim.rgb, made.g) * made.b * made.b * 4.0;
                    // Creases catch the light.
                    half4 cloth = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.xy * float2(3.2, 5.0));
                    n = normalize(n + float3(cloth.r - 0.5, (cloth.g - 0.5) * 1.6, cloth.b - 0.5) * 0.55);
                    color *= 0.86 + 0.28 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.xy * 40.0).a;
                }
                else if (kind == 1) { half2 q = i.uv.xy - 0.5; color = i.uv.x < 0.01 ? _Trim.rgb * 0.8 : abs(q.x) < 0.028 ? _Trim.rgb : q.y > 0.045 || q.y < -0.085 ? _Second.rgb : _Main.rgb; rough = 0.06; shine = 0.05; }
                else if (kind == 2) { color = 0.012; rough = 0.02; shine = 0.09; }
                else if (kind == 3) { color = 0.030; rough = 0.7; }
                else if (kind == 4) { color = half3(0.42, 0.43, 0.45); rough = 0.3; metal = 1.0; }
                else { color = 0.028 + 0.02 * step(0.5, frac(i.local.x * 9.0)); rough = 0.55; }
                // Low parts and the insides of a crouch get less sky.
                half open = lerp(0.55, 1.0, saturate(i.local.y * 0.9 + 0.1));
                half3 light = CircuitLight(n, _CarSun, 0.75) * open;
                half glance = pow(1.0 - saturate(dot(n, view)), 5.0);
                half3 mirror = CircuitMirror(reflect(-view, n), rough);
                half3 tint = lerp(shine.xxx, color, metal);
                half3 lit = color * (1.0 - metal) * light + mirror * (tint + (1.0 - rough) * 0.7 * glance) * (1.0 - rough * 0.6);
                lit += kind == 0 ? color * 0.20 * pow(1.0 - saturate(dot(n, view)), 3.0) * light : 0.0;
                return half4(CircuitFinish(lit, i.p, eye), 1);
            }
            ENDHLSL
        }
    }
}
