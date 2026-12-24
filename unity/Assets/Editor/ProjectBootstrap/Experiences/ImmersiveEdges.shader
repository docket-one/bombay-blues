// The film the moving-edge test plays (pass 0), its true depth and layers (pass 1), and where the shipped
// screen shader makes one eye look (pass 2). Editor only.
Shader "Hidden/BombayBlues/ImmersiveEdges"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Video", 2D) = "black" {}
        [NoScaleOffset] _StereoDepth ("Depth", 2D) = "black" {}
        _EyeShift ("Shift", Float) = 0
        _Clock ("Seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_StereoDepth); SAMPLER(sampler_StereoDepth);
        float4 _MainTex_TexelSize;
        float _EyeShift, _Clock;
        struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
        struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
        V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }

        float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f*f*(3-2*f);
            return lerp(lerp(Hash(i), Hash(i+float2(1,0)), f.x), lerp(Hash(i+float2(0,1)), Hash(i+1), f.x), f.y);
        }
        float Box(float2 p, float2 half_, float r) { float2 q = abs(p)-half_+r; return length(max(q,0))+min(max(q.x,q.y),0)-r; }
        float Limb(float2 p, float2 a, float2 b, float r) { float2 pa=p-a, ba=b-a; return length(pa-ba*saturate(dot(pa,ba)/dot(ba,ba)))-r; }

        // A walking figure about its hips, in screen heights.
        float Walker(float2 p, float t)
        {
            float s = sin(t*7);
            float d = Box(p-float2(0,.13), float2(.055,.13), .04);
            d = min(d, length(p-float2(0,.325))-.05);
            d = min(d, Limb(p, float2(0,.0), float2(.10*s,-.26), .026));
            d = min(d, Limb(p, float2(0,.0), float2(-.10*s,-.26), .026));
            d = min(d, Limb(p, float2(.05,.22), float2(.05-.11*s,.02), .018));
            return min(d, Limb(p, float2(-.05,.22), float2(-.05+.11*s,.02), .018));
        }
        // x: letter, y: its dark outline. Rows of made-up letters where subtitles sit.
        float2 Subtitle(float2 uv)
        {
            float2 g = (uv-float2(.28,.075))*float2(1280,720)/3;
            float inside = step(0,g.x)*step(g.x,186)*step(0,g.y)*step(g.y,20);
            float2 ink = 0;
            [unroll] for (int k=0;k<9;k++)
            {
                float2 q = floor(g+float2(k%3-1,k/3-1)*.7);
                float2 cell = floor(q/float2(6,11)), at = q-cell*float2(6,11);
                float on = step(at.x,4.5)*step(at.y,6.5)*step(.18,Hash(cell+3))*step(.42,Hash(at+cell*17));
                on = max(on, step(.18,Hash(cell+3))*step(at.y,6.5)*step(at.x,.5));
                if (k==4) ink.x = on;
                ink.y = max(ink.y,on);
            }
            return ink*inside;
        }
        // Returns the picture as it would be stored in a file. what = depth 0..1, layer.
        // Layers: 0 back, 1 thin posts, 2 right-walking figure, 3 left-walking figure, 4 near block, 5 subtitle.
        float3 Film(float2 uv, out float2 what)
        {
            float2 p = float2(uv.x*16/9.0, uv.y);
            float t = _Clock;
            float3 c; what = float2(.12,0);
            if (t < 3)
            {
                float2 b = p*float2(9,18); b.x += .5*fmod(floor(b.y),2);
                float mortar = step(.06,frac(b.x))*step(.1,frac(b.y));
                c = lerp(float3(.55,.52,.47), float3(.62,.33,.22)*(.7+.5*Hash(floor(b))), mortar)*(.85+.3*Noise(p*90));
                if (uv.y < .2) { c = float3(.36,.35,.37)*(.8+.4*Noise(p*60)); what.x = lerp(.6,.12,uv.y/.2); }
                if (abs(frac(p.x*2.2)-.5) < .011) { c = float3(.12,.15,.14); what = float2(.35,1); }
                float2 q = p-float2(1.62-.30*t,.42);
                if (Walker(q*1.15,t+.4) < 0) { c = q.y>.26 ? float3(.5,.35,.26) : q.y>0 ? float3(.85,.72,.2) : float3(.2,.22,.3); c *= .85+.3*Noise(q*50); what = float2(.6,3); }
                q = p-float2(.2+.42*t,.36);
                if (Walker(q*.85,t) < 0)
                {
                    c = q.y>.32 ? float3(.72,.52,.4) : q.y>0 ? lerp(float3(.12,.3,.55),float3(.88,.9,.92),step(.5,frac(q.y*22))) : float3(.13,.14,.2);
                    c *= .85+.3*Noise(q*50); what = float2(.92,2);
                }
            }
            else
            {
                bool second = t >= 4.5;
                float pan = second ? 0 : .22*(t-3);
                float2 w = p+float2(second ? 37 : pan,second ? 11 : 0);
                c = lerp(float3(.42,.5,.38),float3(.55,.6,.66),saturate(uv.y*1.6-.3))*(.75+.5*Noise(w*14))*(.85+.3*Noise(w*80));
                what.x = lerp(.55,.05,saturate(uv.y*1.7));
                float2 tree = float2(frac(w.x*1.4)-.5, p.y-.5);
                if (abs(tree.x) < .035 && !second) { c = float3(.3,.2,.13)*(.7+.6*Noise(w*float2(120,20))); what = float2(.4,1); }
                float2 n = second ? p-float2(1.35,.3) : p-float2(.28,.34);
                if (Box(n,float2(.2,.3),.05) < 0) { c = float3(.5,.24,.2)*(.75+.5*Noise(n*40)); what = float2(.95,4); }
                float2 q = p-float2(1.7-.55*(t-(second?4.2:3)),.42);
                if (!second && Walker(q,t) < 0) { c = q.y>0 ? float3(.8,.8,.75) : float3(.2,.2,.25); c *= .85+.3*Noise(q*50); what = float2(.7,3); }
                q = p-float2(.3+.5*(t-4.5),.4);
                if (second && Walker(q,t) < 0) { c = q.y>0 ? float3(.7,.25,.45) : float3(.2,.2,.25); c *= .85+.3*Noise(q*50); what = float2(.75,2); }
            }
            if ((t > .8 && t < 2.8) || (t > 3.3 && t < 5.4))
            {
                float2 s = Subtitle(uv);
                if (s.y > 0) { c = s.x > 0 ? .96 : .03; what.y = 5; }
            }
            return saturate(c);
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float2 what; return float4(SRGBToLinear(Film(i.uv, what)),1); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float2 what; Film(i.uv, what); return float4(what,0,1); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/BombayBlues/Art/Shaders/BBImmersive.hlsl"
            float4 frag(V i) : SV_Target
            {
                if (abs(_EyeShift) <= 0.000001) return 0;
                return float4(ImmersiveUV(i.uv, _EyeShift)-i.uv, 0, 1);
            }
            ENDHLSL
        }
    }
}
