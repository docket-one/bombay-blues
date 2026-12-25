# The eight circuits' layouts (docs/references/night-circuit.md): makes each close on itself and draws maps.png here.
# With --code it prints them for CircuitPlaces.cs instead, the start line moved to where 200 m of straight lie behind it.
import numpy as np, sys
from PIL import Image, ImageDraw
# straight: a number (m). corner: (degrees, radius), right +.
M={}
M['Harbour Steps']=(9.5,[230,(18,260),60,(78,24),130,(-16,170),200,(-72,58),40,(82,34),95,(104,17),50,(-166,15),55,(88,17),40,(80,24),110,(34,190),260,(26,150),60,(-48,24),(48,24),110,(-76,38),60,(-36,60),(36,60),50,(42,34),(-42,34),70,(128,17),35,(52,26),60])
M['Marine Drive']=(10,[700,(90,20),190,(90,20),120,(-88,20),230,(-90,20),90,(88,18),110,(92,18),160,(-42,26),(46,26),90,(-80,20),60,(88,18),70,(-30,60),140,(-62,30),110,(52,70),90,(96,22),260,(20,220),330,(82,55),500])
M['Red Hills']=(12.5,[330,(164,19),260,(14,300),170,(-34,90),(58,75),(-26,140),620,(72,42),(-66,40),40,(66,44),210,(168,44),180,(-94,95),210,(82,48),50,(-78,58),130,(76,60),330,(22,400),260,(-38,330),230,(-20,300),190,(80,22),(-86,22),190])
M['Temple Esses']=(12.5,[330,(52,130),(98,62),90,(-48,95),(62,90),(-58,85),(66,80),(-60,95),170,(80,50),70,(50,34),220,(-70,45),170,(165,18),140,(-97,90),420,(-20,190),40,(60,190),260,(82,18),(-82,18),50,(80,60),160])
M['Old Aerodrome']=(12.5,[260,(62,170),120,(-24,190),160,(104,26),40,(-128,24),70,(-30,120),470,(-88,48),50,(162,40),150,(-10,300),240,(96,125),240,(-50,130),(78,95),(-72,75),(52,75),(-28,120),420,(112,110),330,(-88,26),30,(60,34),(92,50),120])
M['Lake Bowl']=(12.5,[230,(-52,34),(52,44),(-88,80),60,(-20,300),410,(-86,40),120,(-52,50),230,(98,46),30,(94,52),60,(-104,26),80,(96,22),70,(-148,30),160,(-72,44),180,(-30,300),160,(-48,260),200])
M['Neon Docks']=(9.5,[260,(-62,36),(64,34),(-104,18),130,(38,120),330,(88,19),240,(78,42),160,(-88,19),210,(-92,17),70,(90,17),110,(-140,18),190,(92,18),130,(92,20),100,(-84,18),90,(88,18),240,(90,20),150,(86,22),200,(-88,26),90,(56,60),(78,60),140])
M['Desert Star']=(12.5,[420,(124,22),(-36,60),(30,70),360,(98,28),230,(-54,80),(62,80),(-34,90),90,(148,22),180,(-20,120),(-92,34),420,(-78,36),(28,90),180,(88,80),70,(88,44),560,(78,34),(36,60),200])
def walk(seg,L=None,step=2.0):
    p=np.zeros(2);h=0.;P=[p.copy()];k=0
    for s in seg:
        if isinstance(s,tuple):
            d,r=np.radians(s[0]),s[1];n=max(2,int(abs(d)*r/step));
            for i in range(n):
                h+=d/n/2;p=p+np.array([np.sin(h),np.cos(h)])*abs(d)*r/n;h+=d/n/2;P.append(p.copy())
        else:
            l=s if L is None else L[k];k+=1;n=max(1,int(l/step))
            for i in range(n):p=p+np.array([np.sin(h),np.cos(h)])*l/n;P.append(p.copy())
    return np.array(P),h
def close(seg):
    tot=sum(s[0] for s in seg if isinstance(s,tuple));want=360*np.sign(tot);
    # spread what the corners miss over the gentle ones
    if abs(tot-want)>.01:
        c=[i for i,s in enumerate(seg) if isinstance(s,tuple)];w=np.array([abs(seg[i][0]) for i in c]);
        seg=list(seg)
        for i,x in zip(c,w): seg[i]=(round(seg[i][0]+(want-tot)*x/w.sum(),2),seg[i][1])
    st=np.array([s for s in seg if not isinstance(s,tuple)],float);h=0;D=[]
    for s in seg:
        if isinstance(s,tuple):h+=np.radians(s[0])
        else:D.append([np.sin(h),np.cos(h)])
    D=np.array(D).T;e=walk(seg)[0][-1];W=np.sqrt(st);
    lo,hi=np.maximum(18,st*.3),st*2.4;L=st.copy();free=np.ones(len(st),bool);need=-e
    for _ in range(40):
        A=D[:,free]*W[free];x=np.linalg.lstsq(A,need,rcond=None)[0];L[free]+=x*W[free];bad=(L<lo-1e-6)|(L>hi+1e-6);L=np.clip(L,lo,hi);need=-e-D@(L-st)
        if np.abs(need).max()<.01:break
        free=(L>lo+1e-3)&(L<hi-1e-3)
        if free.sum()<2:break
    k=0;out=[]
    for s in seg:
        if isinstance(s,tuple):out.append(s)
        else:out.append(round(L[k],1));k+=1
    return out,tot
def code(n,seg):
    s,_=close(seg)
    if n=='Neon Docks':       # its first straight is too short for a grid: start on the long one
        i=max((k for k,q in enumerate(s) if not isinstance(q,tuple)),key=lambda k:s[k])
        s=[s[i]/2]+s[i+1:-1]+[s[-1]+s[0]]+s[1:i]+[s[i]/2]
    whole=s[0]+s[-1]; back=min(205,whole*.62); s=[whole-back]+s[1:-1]+[back]
    return ', '.join(f'C({a[0]:g}, {a[1]:g})' if isinstance(a,tuple) else f'S({a:.1f})' for a in s)
if __name__=='__main__' and '--code' in sys.argv:
    for n,(wall,seg) in M.items(): print(n,wall); print('   ',code(n,seg))
elif __name__=='__main__':
    im=Image.new('RGB',(2000,1080),'white');dr=ImageDraw.Draw(im)
    for c,(n,(wall,seg)) in enumerate(M.items()):
        seg,tot=close(seg);P,h=walk(seg);d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))];gap=np.linalg.norm(P[-1]-P[0])
        Q=P[::3];q=d[::3];D=np.linalg.norm(Q[:,None]-Q[None],axis=2);sep=np.abs(q[:,None]-q[None]);sep=np.minimum(sep,d[-1]-sep);D[sep<110]=999;i=np.unravel_index(D.argmin(),D.shape)
        lo,hi=P.min(0),P.max(0);k=440/max(hi-lo);ox,oy=c%4*500+30,c//4*540+40
        T=lambda p:(ox+(p[0]-lo[0])*k,oy+460-(p[1]-lo[1])*k)
        dr.line([T(p) for p in P],fill=(40,60,200),width=max(3,int(13*k)));x,y=T(P[0]);dr.ellipse((x-6,y-6,x+6,y+6),fill='green')
        for z in i:
            x,y=T(Q[z]);dr.ellipse((x-7,y-7,x+7,y+7),outline='red',width=3)
        for m in range(0,int(d[-1]),250):dr.text(T(P[np.searchsorted(d,m)]),str(m),fill='black')
        s=f'{n} {d[-1]:.0f} m gap {gap:.1f} turns {tot:.0f} near {D.min():.0f}';dr.text((ox,oy-30),s,fill='black');print(s,'at',round(q[i[0]]),round(q[i[1]]))
    im.save('maps.png')
