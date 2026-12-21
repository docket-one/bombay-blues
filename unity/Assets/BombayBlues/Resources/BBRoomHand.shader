Shader "BombayBlues/RoomHand"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Overlay+100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BBRoomImage);
            SAMPLER(sampler_BBRoomImage);
            float4x4 _BBRoomCamera;
            float4 _BBRoomFrustum;
            float4 _BBRoomPlane;
            float _BBRoomVisible;
            struct Attributes { float4 pos : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; float3 cam : TEXCOORD0; half3 ink : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.pos.xyz);
                o.cam = mul(_BBRoomCamera, float4(world, 1)).xyz;
                // Put camera pixels on the same plane as the passthrough quad in both eyes.
                // Green vertices are the actual UI contact and stay at the hit depth.
                if (v.color.g < .01)
                {
                    float scale = _BBRoomPlane.w / max(o.cam.z, .001);
                    world = _BBRoomPlane.xyz + (world - _BBRoomPlane.xyz) * scale;
                    o.cam *= scale;
                }
                o.pos = TransformWorldToHClip(world);
                o.ink = v.color.rga;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(_BBRoomVisible - .5);
                if (i.ink.g > .01)
                    return half4(i.ink.g > .9 ? half3(1,.6,.18) : i.ink.g > .6 ? half3(.1,1,.86) : half3(.9,.95,1), 1);
                float2 uv = .5 + (i.cam.xy / max(i.cam.z,.001) - _BBRoomFrustum.xy) / _BBRoomFrustum.zw;
                clip(min(min(uv.x,uv.y),min(1-uv.x,1-uv.y)));
                half3 live = SAMPLE_TEXTURE2D(_BBRoomImage, sampler_BBRoomImage, uv).rgb;
                half3 color = lerp(live, half3(.78,.93,1), .78 * i.ink.r);
                return half4(color,i.ink.b);
            }
            ENDHLSL
        }
    }
}
