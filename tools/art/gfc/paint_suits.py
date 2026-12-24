# GFC's suits, painted straight onto the body in metres, so every line wraps round it.
# python paint_suits.py <folder make_player.py wrote> <folder for the pictures>. The alpha says what lights up with the Pulse.
import sys,numpy as np
from concurrent.futures import ThreadPoolExecutor
from PIL import Image,ImageDraw,ImageFont,ImageFilter
src,dst=sys.argv[1:3]; N=2048
import os
if os.path.exists(src+'/map.npz') and os.path.getmtime(src+'/map.npz')>os.path.getmtime(src+'/body.npz'): z=np.load(src+'/map.npz'); P,Q=z['P'],z['Q']; from scipy import ndimage as nd
else:
    z=np.load(src+'/body.npz'); P=np.zeros((N,N,3),np.float32); Q=np.zeros((N,N,3),np.float32); on=np.zeros((N,N),bool)
    for t,p,n in zip(z['uv'],z['p'],z['n']):
        q=np.c_[t[:,0]*N-.5,(1-t[:,1])*N-.5]; a,b=np.floor(q.min(0)).astype(int)-1,np.ceil(q.max(0)).astype(int)+2; a=a.clip(0,N); b=b.clip(0,N)
        if (b<=a).any(): continue
        x,y=np.meshgrid(np.arange(a[0],b[0]),np.arange(a[1],b[1])); d=(q[1]-q[0])[0]*(q[2]-q[0])[1]-(q[1]-q[0])[1]*(q[2]-q[0])[0]
        if abs(d)<1e-9: continue
        u=((x-q[0,0])*(q[2]-q[0])[1]-(y-q[0,1])*(q[2]-q[0])[0])/d; v=((y-q[0,1])*(q[1]-q[0])[0]-(x-q[0,0])*(q[1]-q[0])[1])/d
        i=(u>-.02)&(v>-.02)&(u+v<1.02); y,x,u,v=y[i],x[i],u[i,None],v[i,None]
        P[y,x]=p[0]*(1-u-v)+p[1]*u+p[2]*v; Q[y,x]=n[0]*(1-u-v)+n[1]*u+n[2]*v; on[y,x]=True
    from scipy import ndimage as nd
    where=nd.distance_transform_edt(~on,return_distances=False,return_indices=True); P=P[tuple(where)]; Q=Q[tuple(where)]
    np.savez(src+'/map.npz',P=P,Q=Q)
X,Y,Z=P[...,0],P[...,1],P[...,2]; A=np.abs(X); front=Q[...,1]>0; e=.0011
over=lambda d:np.clip(.5+d/(2*e),0,1)                 # d metres inside an edge
band=lambda v,a,b:np.minimum(over(v-a),over(b-v))
ao=np.asarray(Image.open(src+'/ao.png').convert('L').resize((N,N),Image.BICUBIC)).astype(np.float32)/255
skinpic=[np.asarray(Image.open(f'C:/Dev/gfc-src/characters/Universal Base Characters[Standard]/Base Characters/Textures/T_Superhero_Male_{k}.png').convert('RGB').resize((N,N),Image.LANCZOS)).astype(np.float32) for k in('Dark','Ligh')]
arm=A>.21; leg=(Z<.93)&~arm; foot=Z<.135; head=(Z>1.553)&~arm
legx=np.where(X>0,X-.114,-X-.114)                    # out from the middle of the leg
outer=np.where(leg,legx,0)
f=lambda s:ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',s)
def text(num,size,cx,cz,back):
    im=Image.new('L',(1400,800)); d=ImageDraw.Draw(im); q=f(700); q.set_variation_by_axes([700,85]); d.text((700,400),str(num),font=q,anchor='mm',fill=255)
    m=np.asarray(im).astype(np.float32)/255; k=700/size; u=((X-cx)*(1 if back else -1)*-1 if False else (cx-X if not back else X-cx))
    u=(u*k+700); v=(cz-Z)*k*.78+400
    return nd.map_coordinates(m,[v.clip(0,799),u.clip(0,1399)],order=1)*(front!=back)*~arm
def suit(path,num,base,panel,accent,dark,skin,size):
    C=np.zeros((N,N,3),np.float32)+base; G=np.zeros((N,N),np.float32)
    def put(m,c):
        nonlocal C; C=C*(1-m[...,None])+np.float32(c)*m[...,None]
    def glow(m): 
        nonlocal G; put(m,(235,245,255)); G=np.maximum(G,m)
    T=~arm&~leg; T=T.astype(np.float32); L=(leg&~foot).astype(np.float32); R=arm.astype(np.float32)
    # Body: a side panel that sweeps from the armpit into the hip, a yoke over the shoulders, a dark middle on the back
    sweep_=.098+.55*(Z-1.13)**2; put(T*over(A-sweep_),panel); glow(T*band(A-sweep_,-.006,-.001))
    yoke=1.405-.30*A+.0*Z; put(T*over(Z-yoke)*(1-0*Z),accent); put(T*band(Z-yoke,-.016,-.009),dark)
    v=np.where(front,1.30+1.05*A,1.34+.8*A); put(T*over(Z-np.maximum(v,yoke)),dark); glow(T*band(Z-np.maximum(v,yoke),.004,.009)*over(.13-A))
    put(T*band(Z,1.505,1.57),dark); put(T*band(Z,1.547,1.553),accent)
    put(T*band(Z,.955,1.0),dark); put(T*band(Z,.972,.983)*over(A-.03),accent)
    chev=Z-(1.225-.55*A); put(T*front*band(chev,-.010,.010)*over(.075-A)*over(A-.012),accent)
    # Arms: accent cap, a dark elbow, a guard in the panel colour, dark gloves
    put(R*over(.315-A),accent); put(R*band(A,.315,.335),dark); glow(R*band(A,.341,.346))
    put(R*band(A,.425,.51),dark); put(R*over(A-.51)*over(.66-A),panel); front_arm=Z-1.456
    put(R*band(A,.53,.645)*over(.018-np.abs(front_arm-.0)),base); glow(R*band(A,.512,.517)); put(R*over(A-.66),accent); put(R*over(A-.70),dark)
    # Legs: a long side stripe, dark inside, knee and shin guards
    put(L*over(outer-(.030+.05*np.clip(Z-.6,0,1))),panel); glow(L*band(outer-(.030+.05*np.clip(Z-.6,0,1)),-.007,-.002)*over(Z-.60))
    put(L*over(-.045-outer)*over(Z-.6),dark)
    knee=np.abs(Z-.535)-.045+.35*np.abs(outer); put(L*over(-knee)*front,dark); put(L*(~front)*band(Z,.47,.60),dark); put(L*over(.47-Z),panel)
    shin=np.abs(outer)-.030*np.clip((Z-.13)/.2,0,1); put(L*front*over(-shin)*band(Z,.15,.455),base); put(L*front*band(shin,0,.005)*band(Z,.15,.455),accent)
    put(L*band(Z,.435,.452),accent); glow(L*band(Z,.462,.467))
    F=foot.astype(np.float32); put(F,accent); put(F*over(.112-Z)*over(.0-Y-0*Z),dark); put(F*band(Z-.25*Y,.045,.056),base); put(F*over(.022-Z),(236,240,250)); glow(F*band(Z,.120,.126))
    n=text(num,.27,0,1.235,True); w=text(num,.27,0,1.235,True); rim=np.clip(nd.gaussian_filter(n,5)*4,0,1); put(rim,dark if base[0]>120 else accent); put(n,accent if base[0]>120 else base)
    put(text(num,.075,.062,1.335,False),(250,252,255))
    # Seams between the panels, and a fine knit
    seam=np.zeros((N,N),np.float32)
    for q in(np.abs(Z-1.09-.2*A),): seam=np.maximum(seam,T*over(.0008-q)*.5)
    C*=1-.45*seam[...,None]; C*=(1+.015*np.sin(X*2600)*np.sin(Z*2600))[...,None]
    # Head: the painted face, calmer and warmer, as animation colours skin
    s=skinpic[skin]; soft=np.stack([nd.gaussian_filter(s[...,k],7) for k in range(3)],-1); lum=s.mean(-1,keepdims=True); tone=np.float32([(150,92,62),(226,164,126)][skin])
    fine=np.clip((lum-soft.mean(-1,keepdims=True))/60,-.6,.25); wide=np.clip((soft.mean(-1,keepdims=True)-150)/150,-.16,.12); face=tone*(1+fine*.9+wide)
    lips=np.exp(-((X/.021)**2+((Z-1.632)/.006)**2))*(Y>.05); face=face*(1-lips[...,None]*.30*np.float32([.5,1,.9]))
    lid=np.exp(-(((A-.033)/.022)**4+((Z-1.7125)/.0042)**2))*(Y>.045); face*=1-.75*lid[...,None]
    hm=over(Z-1.553)*~arm; C=C*(1-hm[...,None])+face*hm[...,None]; G*=1-hm
    C*=(.50+.50*np.clip(ao*1.12,0,1)**1.2)[...,None]
    im=Image.merge('RGBA',[Image.fromarray(q.clip(0,255).astype(np.uint8)).resize((size,size),Image.LANCZOS) for q in(C[...,0],C[...,1],C[...,2],255*G)]); im.save(path); return path
W=(238,241,248)
home=dict(base=W,panel=(30,72,214),accent=(255,106,20),dark=(20,24,52)); homekeep=dict(base=(255,196,30),panel=(24,28,60),accent=(255,106,20),dark=(18,20,40))
away=dict(base=(40,42,56),panel=(196,16,62),accent=(236,232,238),dark=(15,15,24)); awaykeep=dict(base=(24,190,150),panel=(18,30,44),accent=(236,232,238),dark=(12,18,28))
jobs=[(f'{dst}/{t}-{i}.png',n,c if n!=1 else k,(i*2+o)%3==1) for t,c,k,ns,o in(('kit',home,homekeep,(10,7,4,9,3,11,1),0),('rival',away,awaykeep,(8,5,2,6,10,14,1),1)) for i,n in enumerate(ns)]
if len(sys.argv)>3: jobs=[j for j in jobs if any(k in j[0] for k in sys.argv[3].split(','))]
for p,n,c,s in jobs: print(suit(p,n,skin=int(s),size=2048 if 'kit-0' in p else 1024,**c))
