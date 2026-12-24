// Starlit Beach's sea: waves that rise, break and run up the sand, mirroring the sky, moon, lighthouse and
// fire, with foam, hand and stone ripples, and plankton that glows where it's touched. Clear over the
// shallows, so the sand shows through. One pass, no depth or colour copy.
// Mesh (EscapeBeachSetup): uv0 = metres offshore, run-up reach.
Shader "BombayBlues/Beach Water"
{
    Properties
    {
        _Deep ("Deep water", Color) = (0.02, 0.10, 0.16, 1)
        _Shallow ("Shallow water", Color) = (0.07, 0.24, 0.27, 1)
        _Foam ("Foam", Color) = (0.62, 0.68, 0.74, 1)
        _Glow ("Plankton", Color) = (0.05, 0.55, 1, 1)
        _Lamp ("Lighthouse direction", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+150" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Nature.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Foam, _Glow;
                float4 _Lamp;
            CBUFFER_END
            #include "BeachWaves.hlsl"
            TEXTURE2D(_BeachRipples);
            SAMPLER(sampler_BeachRipples);
            float4 _BeachRippleArea;

            struct Attributes { float4 positionOS : POSITION; float2 shore : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 shore : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float beat = BeachBeat(p.xz);
                p.y += BeachHeight(input.shore.x, BeachCrest(input.shore.x, beat));
                output.positionWS = p;
                output.positionCS = TransformWorldToHClip(p);
                output.shore = input.shore;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float offshore = input.shore.x;
                float beat = BeachBeat(p.xz);
                float phase = frac(beat);
                // Depth of the thin sheet running over the sand.
                float inWater = offshore + BeachRunup(p.xz, beat, input.shore.y);
                clip(inWater);

                float3 view = GetCameraPositionWS() - p;
                float range = length(view);
                view /= range;

                float2 drift = _EscapeTime * float2(0.021, 0.013);
                half4 fine = NatDetail(p.xz * 0.31 + drift);
                half4 broad = NatDetail(p.zx * 0.093 - drift * 0.6);
                float crest = BeachCrest(offshore, beat);
                // The crest's slope along the direction the shore lies in, from its height either side.
                float slope = (BeachHeight(offshore + 0.1, crest + 0.1) - BeachHeight(offshore - 0.1, crest - 0.1)) * 5.0;
                float2 out2 = float2(ddx(offshore), ddy(offshore));
                float3 px = ddx(p), py = ddy(p);
                float2 seaward = normalize(out2.x * px.xz / max(dot(px.xz, px.xz), 1e-6) + out2.y * py.xz / max(dot(py.xz, py.xz), 1e-6) + 1e-5);
                float2 tilt = ((fine.rg - 0.5) * 0.22 + (broad.rg - 0.5) * 0.26) * saturate(inWater * 2.0 + 0.25) - seaward * slope;

                // Hand and stone ripples.
                float2 area = (p.xz - _BeachRippleArea.xy) * _BeachRippleArea.z + 0.5;
                float2 texel = float2(_BeachRippleArea.w, 0.0);
                half4 here = SAMPLE_TEXTURE2D_LOD(_BeachRipples, sampler_BeachRipples, area, 0);
                half right = SAMPLE_TEXTURE2D_LOD(_BeachRipples, sampler_BeachRipples, area + texel.xy, 0).r;
                half up = SAMPLE_TEXTURE2D_LOD(_BeachRipples, sampler_BeachRipples, area + texel.yx, 0).r;
                float2 ring = float2(right - here.r, up - here.r);
                tilt -= ring * 2.6;
                float3 normal = normalize(float3(tilt.x, 1.0, tilt.y));

                float3 mirror = reflect(-view, normal);
                mirror.y = abs(mirror.y) + 0.02;
                mirror = normalize(mirror);
                float facing = saturate(dot(view, normal));
                float fresnel = 0.03 + 0.97 * pow(1.0 - facing, 5.0);
                half3 sky = NatSkyBase(mirror);

                float depth = saturate(offshore / 6.0);
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, depth);
                // Moonlight through a rising crest's thin face.
                body += _Shallow.rgb * saturate(-slope * 3.0) * 0.9;
                half3 color = lerp(body, sky, fresnel);

                // Moon and lighthouse, broken into glints by the ripples.
                float moon = pow(saturate(dot(mirror, _NatSun.xyz)), 260.0);
                float lamp = pow(saturate(dot(mirror, _Lamp.xyz)), 420.0);
                color += moon * _NatSunColor.rgb * 1.7 + lamp * half3(1.9, 1.05, 0.38);

                // The fire's light on the shallows nearest it.
                float3 toFire = _NatFire.xyz - p;
                float fireFar = length(toFire);
                color += _NatFireColor.rgb * pow(saturate(dot(mirror, toFire / fireFar)), 60.0) * saturate(1.0 - fireFar / 9.0) * NatFlicker() * 0.35;

                // Foam: the breaking crest, lace left behind it, and the bright lip of the run-up. Large
                // patches come and go, so it never reads as a pattern.
                float2 pull = tilt * 0.10 + (broad.rg - 0.5) * 0.16;
                float lace = NatDetail(p.xz * 0.42 + pull - drift * 0.4).b;
                float lace2 = NatDetail(p.zx * 1.15 - pull + drift).b;
                float web = lace * 0.55 + lace2 * 0.45;
                float patches = smoothstep(0.34, 0.66, NatDetail(p.xz * 0.071 + 0.3).r * 0.6 + fine.a * 0.4);
                float shallows = 1.0 - smoothstep(2.0, 4.8, offshore + (broad.r - 0.5) * 5.0);
                float ragged = crest + (lace2 - 0.5) * 0.35;
                float breaking = shallows * exp(-pow((ragged - 0.04) / (ragged < 0.0 ? 0.14 : 0.42), 2.0));
                float trail = shallows * saturate(1.0 - crest / 3.2) * step(0.0, crest) * patches;
                float s = phase * BEACH_PERIOD;
                float lip = 1.0 - smoothstep(0.02, 0.10, inWater + (lace2 - 0.5) * 0.07);
                float wash = (1.0 - smoothstep(0.15, 1.9, inWater)) * saturate(1.15 - s / 6.5) * (0.35 + 0.65 * patches);
                float foam = breaking * (0.62 + 0.75 * web)
                    + trail * smoothstep(0.30, 0.75, web) * 0.45
                    + wash * smoothstep(0.24, 0.74, web) * 0.8 + lip * 0.55 * saturate(1.3 - s / 7.0);
                foam = saturate(foam) * _EscapeSwell;
                half3 lit = _Foam.rgb * NatLight(normalize(float3(tilt.x, 1.0, tilt.y)), p, 1.0) * 1.5;
                color = lerp(color, lit * (0.7 + 0.5 * web), foam);

                // Plankton: a soft light in the water and bright flecks in it; a trace in each breaking wave.
                float glow = here.b + abs(here.r) * 0.6;
                float fleck = smoothstep(0.62, 0.8, NatDetail(p.xz * 0.83 + drift).a);
                color += _Glow.rgb * (glow * (0.55 + 2.8 * fleck) + breaking * (0.05 + 0.35 * fleck));

                float depthOver = max(offshore, 0.0) * 0.12 + inWater * 0.02;
                float alpha = saturate(0.30 + 0.70 * (1.0 - exp(-depthOver * 5.5)) + fresnel * 0.6) * smoothstep(0.0, 0.05, inWater);
                alpha = saturate(max(alpha, foam) + glow * 0.5);
                return half4(NatHaze(color, p, GetCameraPositionWS()), alpha);
            }
            ENDHLSL
        }
    }
}
