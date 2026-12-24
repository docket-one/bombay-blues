# Kit pictures for GFC: front on the left, back on the right, socks, boots and soles along the bottom.
from PIL import Image,ImageDraw,ImageFont,ImageFilter
import sys,numpy as np
N=1024
def kit(path,main,second,shorts,boots,num,style):
    im=Image.new('RGB',(N,N),main); d=ImageDraw.Draw(im)
    y=lambda z:int(N*(1-(.25+(z-.55)*.75)))          # metres up the body to pixels
    cx=(N//4,3*N//4)
    for c in cx:
        if style=='comet':
            for i,(w,a) in enumerate(((46,1),(20,.8),(8,.6))):
                o=i*58
                d.polygon([(c-190+o,y(.9)),(c-190+o+w,y(.9)),(c+150+o+w,y(1.56)),(c+150+o,y(1.56))],fill=tuple(int(m+(s-m)*a) for m,s in zip(main,second)))
        else:
            for k in range(5):
                z=1.36-k*.085; h=int(26*(1-k*.16)); d.polygon([(c-140,y(z)+60),(c,y(z)),(c+140,y(z)+60),(c+140,y(z)+60+h),(c,y(z)+h),(c-140,y(z)+60+h)],fill=second)
    d.rectangle([0,y(.94),N,y(.55)],fill=shorts)
    for c in cx:
        for s in(-1,1): d.rectangle([c+s*88-7,y(.94),c+s*88+7,y(.55)],fill=second)
    f=ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',190); f.set_variation_by_axes([700,85]) if hasattr(f,'set_variation_by_axes') else None
    d.text((cx[1],y(1.24)),str(num),font=f,anchor='mm',fill='white',stroke_width=7,stroke_fill=tuple(int(m*.35) for m in main))
    g=ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',44); d.text((cx[0]+46,y(1.33)),str(num),font=g,anchor='mm',fill='white')
    d.ellipse([cx[0]-66,y(1.36),cx[0]-26,y(1.36)+40],fill='white'); d.ellipse([cx[0]-60,y(1.36)+6,cx[0]-32,y(1.36)+32],fill=second)
    # a knit you can see up close, and soft folds
    a=np.asarray(im).astype(float); r=np.random.default_rng(num)
    yy,xx=np.mgrid[0:N,0:N]; knit=1+.025*np.sin(xx*1.6)*np.sin(yy*1.6)
    n=Image.fromarray((r.random((24,24))*255).astype('uint8')).resize((N,N),Image.BICUBIC).filter(ImageFilter.GaussianBlur(8)); fold=.90+.18*np.asarray(n)/255
    top=yy<N*.75; a=np.where(top[...,None],a*(knit*fold)[...,None],a)
    im=Image.fromarray(a.clip(0,255).astype('uint8')); d=ImageDraw.Draw(im)
    b=N*3//4
    d.rectangle([0,b+0,N//4,N],fill=main); d.rectangle([0,b+58,N//4,b+76],fill=second); d.rectangle([0,b+88,N//4,b+98],fill=second)
    d.rectangle([N//4,b,N//2,N],fill=boots); d.rectangle([N//2,b,N,N],fill=(24,24,30))
    im.save(path)
A=dict(main=(255,96,20),second=(255,214,64),shorts=(28,24,66),boots=(40,230,240),style='comet')
B=dict(main=(20,120,118),second=(190,250,225),shorts=(232,244,240),boots=(250,60,120),style='chevron')
for i,n in enumerate((10,7,4,9,3,11,1)): kit(f'C:/Dev/gfc-src/kit{i}.png',num=n,**(A if n!=1 else {**A,'main':(120,60,220),'second':(255,214,64)}))
for i,n in enumerate((8,5,2,6,10,14,1)): kit(f'C:/Dev/gfc-src/rival{i}.png',num=n,**(B if n!=1 else {**B,'main':(240,200,40),'second':(30,40,60)}))
