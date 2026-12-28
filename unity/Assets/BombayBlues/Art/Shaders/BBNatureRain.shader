// Falling rain or snow round the seat: one mesh of drops that wrap round for ever, moved in the vertex
// shader, never through the shelter. _NatRain sets how many fall. Mesh: vertex = the drop's place in the
// box (0..1); uv0 = corner (-1..1); uv1.x = seed; uv1.y = 1 for water running off the eaves (placed in metres).
Shader "BombayBlues/Nature Rain"
{
    Properties
    {
        _Color ("Colour", Color) = (0.5, 0.55, 0.6, 1)
        _Speed ("Falls at (m/s)", Float) = 9
        _Size ("Half width, half length (m)", Vector) = (0.0022, 0.16, 0, 0)
        _Box ("Box: across, tall", Vector) = (16, 9, 0, 0)
        _Shelter ("Half width kept dry (m)", Float) = 0
        _Drift ("Blown sideways (m/s)", Vector) = (0.6, 0, 0.2, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Size, _Box, _Drift;
                float _Speed, _Shelter;
            CBUFFER_END
            float _NatRain;
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; half level : TEXCOORD1; };
            Varyings vert(float4 place : POSITION, float2 corner : TEXCOORD0, float2 seed : TEXCOORD1)
            {
                Varyings o;
                float speed = _Speed * (0.85 + 0.3 * frac(seed.x * 37.0));
                float3 fall = float3(_Drift.x, -speed, _Drift.z);
                float3 p;
                float shown = step(seed.x, _NatRain);
                if (seed.y > 0.5)
                {
                    float drop = frac(_EscapeTime * (0.7 + seed.x) + seed.x * 9.0);
                    p = place.xyz - float3(0, drop * drop * 2.6, 0);
                    fall = float3(0, -1, 0);
                    shown = step(seed.x * 0.8, _NatRain) * 1.6;
                }
                else
                {
                    float wobble = _Speed < 3.0 ? 1.0 : 0.0;
                    float3 q = frac(place.xyz + _EscapeTime * fall / _Box.xyx + 0.5) - 0.5;
                    p = q * _Box.xyx + wobble * 0.25 * float3(sin(_EscapeTime * 0.9 + seed.x * 50.0), 0, cos(_EscapeTime * 0.7 + seed.x * 80.0));
                    p.y += _Box.y * 0.28;
                    shown *= max(abs(p.x), abs(p.z)) > _Shelter || p.y > 2.2 ? 1.0 : 0.0;
                    // Nothing right at the eyes.
                    shown *= saturate((length(p) - 0.7) * 2.0);
                }
                float3 along = normalize(fall);
                float3 toEye = normalize(p - GetCameraPositionWS());
                float3 across = normalize(cross(along, toEye) + float3(1e-4, 0, 0));
                if (_Size.y < _Size.x * 1.5)
                    along = normalize(cross(toEye, across));
                float far = length(p);
                // Never thinner than a pixel or so: dimmer instead.
                float width = max(_Size.x, far * 0.0009);
                p += across * corner.x * width + along * corner.y * _Size.y * (seed.y > 0.5 ? 0.35 : 1.0);
                o.positionCS = shown > 0.0 ? TransformWorldToHClip(p) : float4(0, 0, -10, 1);
                o.corner = corner;
                o.level = shown * _Size.x / width * saturate(1.3 - far / _Box.x * 1.6);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half shape = saturate(1.0 - abs(i.corner.x)) * saturate(1.0 - i.corner.y * i.corner.y);
                return half4(_Color.rgb * shape * i.level * (1.0 - _BBEnvDim), 1);
            }
            ENDHLSL
        }
    }
}
