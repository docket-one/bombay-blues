// Emissive geometry: the LED lines, the plinth under the screen, and the star ceiling.
// Additive, unlit, no texture. Vertex colour rgb is the colour, vertex alpha is brightness.
// _Tint is driven from the audio bands for the live LEDs and left at white for the stars.
Shader "BombayBlues/Emissive"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Twinkle ("Twinkle", Float) = 0
        _Intensity ("Intensity (above 1 reads as light)", Float) = 1.8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Tint;
            float  _Twinkle;
            float  _Intensity;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                // A slow global twinkle for the star field: 0.1 Hz, nothing per point.
                float twinkle = 1.0 + _Twinkle * 0.10 * sin(_Time.y * 0.6283);
                float3 c = i.color.rgb * i.color.a * _Tint.rgb * _Tint.a * twinkle * _Intensity;
                return float4(c, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
