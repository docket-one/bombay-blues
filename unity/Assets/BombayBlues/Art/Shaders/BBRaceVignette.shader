// Closes the edges of the view while the world swings round you, which is what makes flying uncomfortable.
// The same angles in both eyes, so it sits at no depth. Mesh: a flat ring, x and y in tangents of the angle
// from straight ahead, colour alpha from clear (inner) to dark (outer).
Shader "BombayBlues/Race Vignette"
{
    Properties { _Strength ("How dark", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half dark : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.positionCS = _Strength > 0.01 ? mul(UNITY_MATRIX_P, float4(positionOS.xy, -1, 1)) : float4(0, 0, -10, 1);
                o.dark = color.a;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(0.006, 0.006, 0.012, smoothstep(0.0, 1.0, i.dark) * _Strength); }
            ENDHLSL
        }
    }
}
