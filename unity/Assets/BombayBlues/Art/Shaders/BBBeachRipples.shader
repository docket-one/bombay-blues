// One step of the beach's ripples (BeachWater): R height, G the height before, B plankton light.
Shader "BombayBlues/Beach Ripples"
{
    Properties { _MainTex ("Before", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Splats[8];
            float _SplatGlow[8];

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_img input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 e = float3(_MainTex_TexelSize.xy, 0);
                float4 c = tex2D(_MainTex, input.uv);
                float4 l = tex2D(_MainTex, input.uv - e.xz), r = tex2D(_MainTex, input.uv + e.xz);
                float4 d = tex2D(_MainTex, input.uv - e.zy), u = tex2D(_MainTex, input.uv + e.zy);
                float around = l.r + r.r + d.r + u.r - 4.0 * c.r;
                float height = (2.0 * c.r - c.g + around * 0.10) * 0.988;
                float glow = c.b * 0.984 + (l.b + r.b + d.b + u.b - 4.0 * c.b) * 0.05;
                for (int i = 0; i < 8; i++)
                {
                    if (_Splats[i].z <= 0.0)
                        continue;
                    float2 away = (input.uv - _Splats[i].xy) / _Splats[i].z;
                    float f = exp(-dot(away, away) * 2.0);
                    height -= f * _Splats[i].w;
                    glow = max(glow, f * _SplatGlow[i]);
                }
                // Quiet at the edges, so nothing bounces back off the square.
                float2 edge = min(input.uv, 1.0 - input.uv);
                height *= saturate(min(edge.x, edge.y) * 14.0);
                return float4(height, c.r, max(glow - 0.0015, 0.0), 1);
            }
            ENDHLSL
        }
    }
}
