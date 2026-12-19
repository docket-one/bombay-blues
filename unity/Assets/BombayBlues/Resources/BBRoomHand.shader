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
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BBRoomImage);
            SAMPLER(sampler_BBRoomImage);
            float4x4 _BBRoomCamera;
            float4 _BBRoomFrustum;
            float _BBRoomVisible;
            struct Attributes { float4 pos : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; float3 cam : TEXCOORD0; half2 ink : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(world);
                o.cam = mul(_BBRoomCamera, float4(world, 1)).xyz;
                o.ink = v.color.rg;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(_BBRoomVisible - .5);
                float2 uv = .5 + (i.cam.xy / max(i.cam.z,.001) - _BBRoomFrustum.xy) / _BBRoomFrustum.zw;
                clip(min(min(uv.x,uv.y),min(1-uv.x,1-uv.y)));
                half3 live = SAMPLE_TEXTURE2D(_BBRoomImage, sampler_BBRoomImage, uv).rgb;
                half3 color = lerp(live, half3(.25,.74,.94), .64 * i.ink.r);
                if (i.ink.g > .01) color = i.ink.g > .9 ? half3(1,.6,.18) : i.ink.g > .6 ? half3(.1,1,.86) : half3(.9,.95,1);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
