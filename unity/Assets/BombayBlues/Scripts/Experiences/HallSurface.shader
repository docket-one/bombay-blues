Shader "BombayBlues/HallSurface"
{
 Properties {
  _MainTex("Finish",2D)="white"{}
  _BumpMap("Grain",2D)="bump"{}
  _Color("Tint",Color)=(1,1,1,1)
  _Smoothness("Gloss",Float)=.3
  _BumpScale("Relief",Float)=1
  _Ambient("Fill",Float)=.05
 }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex, _BumpMap;
   half4 _Color, _HallLight;
   half _Smoothness, _Ambient, _BumpScale;
   struct v2f {
    float4 clip:SV_POSITION;
    float2 uv:TEXCOORD0;
    float3 p:TEXCOORD1;
    half3 n:TEXCOORD2;
    half3 tint:COLOR;
   };
   v2f vert(appdata_full v) {
    v2f o;
    o.clip=UnityObjectToClipPos(v.vertex);
    o.p=v.vertex.xyz;
    o.n=v.normal;
    o.tint=v.color.rgb * _Color.rgb;
    o.uv=v.texcoord.xy;
    return o;
   }
   half4 frag(v2f i):SV_Target {
    half3 base=tex2D(_MainTex,i.uv).rgb*i.tint;
    half2 grain=(tex2D(_BumpMap,i.uv).rg*2-1)*_BumpScale;
    half3 n=normalize(i.n+half3(grain.x,grain.y,grain.x)*.35);
    half3 L=normalize(float3(0,8.87,15)-i.p);
    half3 V=normalize(mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz-i.p);
    half spec=pow(saturate(dot(normalize(L+V),n)),24)*_Smoothness;
    half edge=pow(1-saturate(dot(n,V)),3)*_Smoothness;
    half3 blue=half3(.08,.52,.96);
    half cove=1/(1+abs(11.2-abs(i.p.x))*.65);
    half3 fill=half3(.15,.18,.25)+_Ambient+cove*half3(.45,.25,.11);
    half3 spill=_HallLight.rgb*(.28+saturate(dot(n,L)));
    return half4(base*(fill+spill)+blue*(.09*edge+.016*cove)+spec*_HallLight.rgb*.27,1);
   }
   ENDCG
  }
 }
}
