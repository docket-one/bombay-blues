// Players and the ball in GFC, drawn as animation draws them: two clean tones, an ink line, the arena's lights along
// the edges, suit lines that light up with the Pulse (the picture's alpha), and hair that bends (vertex colour).
Shader "BombayBlues/Football Player"
{
    Properties
    {
        _BaseMap ("Picture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _PulseColor ("Pulse light", Color) = (0.2, 0.8, 1, 1)
        _Pulse ("Pulse", Range(0, 1)) = 0
        _Ink ("Ink line, metres", Float) = 0.0045
        _Hair ("Hair", Range(0, 1)) = 0
        _Plain ("Ball or eyes: nothing lights up", Range(0, 1)) = 0
        _Middle ("Hair middle", Vector) = (0, 0, 0, 0)
        _Tip ("Hair tip", Vector) = (0, 0, 0, 0)
        _HeadAt ("Own head, not drawn from inside", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "BBFootball.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _Tint, _PulseColor; half _Pulse, _Hair, _Plain; float _Ink; float4 _Middle, _Tip, _HeadAt;
        CBUFFER_END
        float3 Bend(float3 world, half4 loose)
        {
            // Root stiff, tip free; each lock a little differently.
            half t = loose.r * _Hair;
            return world + (_Middle.xyz * (2.0 * t * (1.0 - t)) + _Tip.xyz * t * t) * (0.8 + 0.4 * loose.g) * 1.5;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _INSIDE
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normal : TEXCOORD1; float3 at : TEXCOORD2; half loose : TEXCOORD3; };
            Varyings vert(float4 positionOS : POSITION, half3 normal : NORMAL, float2 uv : TEXCOORD0, half4 loose : COLOR)
            {
                Varyings o;
                o.at = Bend(TransformObjectToWorld(positionOS.xyz), loose);
                o.positionCS = TransformWorldToHClip(o.at);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.loose = loose.r;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                #if _INSIDE
                clip(min(distance(i.at, _HeadAt.xyz + float3(0, 0.05, 0)) - 0.27, distance(i.at, GetCameraPositionWS()) - 0.30));
                #endif
                half3 n = normalize(i.normal), eye = normalize(GetCameraPositionWS() - i.at);
                half4 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 base = picture.rgb * _Tint.rgb;
                half key = dot(n, half3(0.40, 0.82, -0.40));
                half lit = smoothstep(-0.05, 0.09, key), high = smoothstep(0.62, 0.72, key);
                half3 color = base * lerp(half3(0.20, 0.23, 0.42), half3(0.88, 0.90, 0.96), lit) + base * high * 0.16;
                color += base * half3(0.02, 0.09, 0.04) * saturate(-n.y);
                // Two rims from the light bars, cool on one side and warm on the other.
                half edge = 1.0 - saturate(dot(n, eye));
                half rim = smoothstep(0.60, 0.72, edge);
                color += rim * (half3(0.42, 0.62, 1.0) * saturate(n.y * 0.5 + 0.35 - n.x * 0.6) + half3(1.0, 0.55, 0.30) * 0.35 * saturate(n.x * 0.9)) * 0.8;
                // In the city the signs do it: one side cold, the other hot.
                color += rim * _Neon * (half3(0.05, 0.75, 1.0) * saturate(0.25 - n.x) + half3(1.0, 0.08, 0.60) * saturate(n.x + 0.1)) * 0.75;
                // Cloth with a tight gloss; hair with a band of shine.
                half3 half_ = normalize(eye + half3(0.40, 0.82, -0.40));
                half shine = saturate(dot(n, half_));
                color += smoothstep(0.965 - 0.05 * _Rain, 0.985, shine) * (0.35 + 0.25 * _Rain) * (1.0 - _Hair) * (1.0 - _Plain);
                color += _Hair * base * smoothstep(0.80, 0.86, shine) * smoothstep(0.97, 0.90, shine) * 1.4;
                // The Pulse: thrown from outside, along the outline, and in the suit's own lines.
                half line_ = picture.a * (1.0 - _Hair) * (1.0 - _Plain);
                color += (base * 0.8 + 0.05) * PulseLight(i.at, n, 0.12) * 0.8;
                half glow = _Pulse * smoothstep(0.35, 0.95, edge);
                color += _PulseColor.rgb * glow * 0.9 + glow * glow * 0.35;
                color = lerp(color, _PulseColor.rgb * 1.2 + 0.55, line_ * saturate(_Pulse * 1.5));
                color += _Hair * _Pulse * _PulseColor.rgb * i.loose * 0.8;
                return half4(color * (1.0 - _BBEnvDim * 0.8), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ink"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION, half3 normal : NORMAL, half4 loose : COLOR) : SV_POSITION
            {
                float3 at = Bend(TransformObjectToWorld(positionOS.xyz), loose);
                // Steady on the screen: a little thicker in metres further off, up to a limit.
                float wide = _Ink * clamp(distance(at, GetCameraPositionWS()) * 0.30, 0.45, 2.2);
                return TransformWorldToHClip(at + TransformObjectToWorldNormal(normal) * wide);
            }
            half4 frag() : SV_Target { return half4(lerp(half3(0.012, 0.012, 0.03), _PulseColor.rgb * 0.9, _Pulse * 0.75) * (1.0 - _BBEnvDim * 0.8), 1); }
            ENDHLSL
        }
    }
}
