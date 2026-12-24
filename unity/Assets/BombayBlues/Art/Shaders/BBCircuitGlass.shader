// The low clear screen round the driver: you only see it by what lands on it. Rain gathers in beads that each hold a
// small upside-down picture of the world, and at speed the air drives them up and away over the edge.
// uv0 = metres round it and up it; normal points out. _CircuitGlass: x = how far the drops have been blown (m), y = speed 0..1.
Shader "BombayBlues/Circuit Glass"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Circuit.hlsl"
            float4 _CircuitGlass;
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = _CircuitWet > 0.01 ? TransformWorldToHClip(world) : float4(0, 0, -10, 1);
                o.p = CircuitPlace(world);
                o.n = CircuitTurn(TransformObjectToWorldNormal(normalOS));
                o.uv = uv;
                return o;
            }
            // One bead at c: xy = how its surface leans, z = how much of the pixel it covers.
            float3 Bead(float2 q, float2 c, float2 size, float soft)
            {
                float2 d = (q - c) / size;
                float r = dot(d, d);
                return float3(d, 1.0 - smoothstep(1.0 - soft / size.x, 1.0 + soft / size.x, r));
            }
            void Over(inout float3 best, float3 bead) { if (bead.z > best.z) best = bead; }
            half4 frag(Varyings i) : SV_Target
            {
                float soft = max(length(fwidth(i.uv)), 1e-5);
                float3 best = 0;
                // Small beads that land, sit and dry.
                [unroll] for (int layer = 0; layer < 2; layer++)
                {
                    float cell = layer ? 0.021 : 0.012;
                    float2 q = i.uv / cell + layer * 17.3, id = floor(q);
                    float a = CircuitHash(id), b = CircuitHash(id + 31.7);
                    float age = frac(_CircuitTime * (0.05 + 0.10 * a + 0.12 * _CircuitGlass.y) + b);
                    float size = cell * (0.13 + 0.17 * a) * smoothstep(0.0, 0.04, age) * smoothstep(1.0, 0.7, age);
                    float2 at = (id - layer * 17.3 + 0.5 + (float2(a, b) - 0.5) * 0.45) * cell;
                    if (frac(a * 7.0) < lerp(0.30, 0.66, saturate(abs(i.uv.x) * 2.2)) && size > soft * 0.6) Over(best, Bead(i.uv, at, float2(size, size * (1.0 + 0.4 * _CircuitGlass.y)), soft));
                }
                // Big ones driven up the screen, wandering a little, each leaving a string of small ones behind.
                float2 lane = float2(0.046, 0.30);
                float column = floor(i.uv.x / lane.x), own = CircuitHash(float2(column, 3.0));
                float v = i.uv.y - _CircuitGlass.x * (0.55 + 0.9 * own) + own * 7.0, row = floor(v / lane.y);
                float c = CircuitHash(float2(column, row)), inside = v - (row + 0.72 + 0.2 * (c - 0.5)) * lane.y;
                float wander = (own - 0.5) * 0.016 + 0.0045 * sin(v * 55.0 + own * 40.0) + 0.0025 * sin(v * 131.0);
                float x = i.uv.x - (column + 0.5) * lane.x - wander;
                if (c > 0.42)
                {
                    float size = 0.0030 + 0.0030 * frac(c * 13.0);
                    Over(best, Bead(float2(x, inside), 0, float2(size, size * (1.15 + 0.9 * _CircuitGlass.y)), soft));
                    if (inside < 0.0 && inside > -0.17)
                    {
                        float bit = 0.0105, k = floor(inside / bit), h = CircuitHash(float2(k + row * 19.0, column));
                        float small = size * 0.45 * h * (1.0 + inside / 0.17);
                        if (small > soft * 0.5) Over(best, Bead(float2(x, inside), float2((h - 0.5) * 0.003, (k + 0.5) * bit), small.xx, soft));
                        // The wet line it draws.
                        float wetLine = (1.0 - smoothstep(size * 0.55, size * 0.55 + soft, abs(x))) * (1.0 + inside / 0.17) * 0.32;
                        if (wetLine > best.z) best = float3(x / size, 0, wetLine);
                    }
                }
                float3 ray = normalize(i.p - CircuitEye());
                float3 n = normalize(i.n), right = normalize(cross(float3(0, 1, 0), n)), up = cross(n, right);
                half3 veil = CircuitSky(float3(ray.x, 0.2, ray.z)) * 0.025 * _CircuitWet;
                if (best.z < 0.004) return half4(veil * (1.0 - _BBEnvDim), 0.02 * _CircuitWet);
                float edge = saturate(dot(best.xy, best.xy));
                // A bead is a tiny lens: the world in it is upside down.
                float3 bent = normalize(ray * 0.75 - (right * best.x + up * best.y) * 0.95 + float3(0, 0.12, 0));
                half3 seen = CircuitMirror(bent, 0.12) * (1.15 - 0.75 * edge * edge);
                seen += half3(1.0, 0.98, 0.94) * pow(saturate(1.0 - length(best.xy - float2(-0.35, 0.45)) * 2.6), 2.0) * lerp(0.75, 0.55, _CircuitNight);
                seen = saturate(seen * (2.51 * seen + 0.03) / (seen * (2.43 * seen + 0.59) + 0.14));
                half cover = best.z * (0.62 + 0.30 * edge) * _CircuitWet;
                return half4((seen * cover + veil) * (1.0 - _BBEnvDim), cover);
            }
            ENDHLSL
        }
    }
}
