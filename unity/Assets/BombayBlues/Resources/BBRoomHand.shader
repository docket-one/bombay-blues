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
            float4x4 _BBRoomCamera;
            float4 _BBRoomPlane;
            float _BBRoomVisible;
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 ink : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.pos.xyz);
                // Finger markers share the camera plane in stereo. The target
                // ring instead converges on the actual window in both eyes.
                if (v.color.r < .9)
                {
                    float z = mul(_BBRoomCamera, float4(world,1)).z;
                    world = _BBRoomPlane.xyz + (world - _BBRoomPlane.xyz) * (_BBRoomPlane.w / max(z,.001));
                }
                o.pos = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.ink = v.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(_BBRoomVisible * i.ink.a - .001);
                float r = length(i.uv);
                float aa = max(fwidth(r) * .65, .02);
                bool target = i.ink.r > .9;
                bool thumb = i.ink.r > .2 && i.ink.r < .5;
                float dist = target ? abs(r-.68)-.105 : thumb ? abs(r-.49)-.17 : r-.54;
                half fill = 1-smoothstep(-aa,aa,dist);
                half outline = 1-smoothstep(.135-aa,.135+aa,dist);
                half3 tint = i.ink.r > .5 ? half3(.12,1,.51) :
                    lerp(half3(.21,.74,1),half3(.86,1,1),i.ink.g);
                half3 color = lerp(half3(.006,.018,.045),tint,fill);
                return half4(color,outline*i.ink.a);
            }
            ENDHLSL
        }
    }
}
