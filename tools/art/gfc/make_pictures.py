# Draws the light, crowd and screen pictures: python make_pictures.py <folder>
import os,sys
OUT=sys.argv[1]
# Silk: a tiling picture of glowing threads and smoke, made once so the phone only reads it. R threads, G smoke, B fine sparks
import numpy as np
from PIL import Image
from scipy import ndimage as nd
N=512; rng=np.random.default_rng(3)
def noise(f,seed):
    r=np.random.default_rng(seed); g=r.standard_normal((N,N)); F=np.fft.fft2(g); k=np.hypot(np.fft.fftfreq(N)[:,None]*N,np.fft.fftfreq(N)[None]*N); q=np.real(np.fft.ifft2(F*np.exp(-((k-f)/(f*.55))**2))); return q/q.std()
def warp(a,dx,dy):
    y,x=np.mgrid[0:N,0:N]; return nd.map_coordinates(a,[(y+dy)%N,(x+dx)%N],order=1,mode='wrap')
def threads(f,s,sharp):
    a=noise(f,s); a=warp(a,noise(f*.6,s+1)*N/f*.16,noise(f*.6,s+2)*N/f*.16); return np.exp(-np.abs(a)*sharp)
t=threads(5,1,5.5)*.9+threads(9,7,7)*.55*np.clip(noise(3,11)*.5+.5,0,1); t*=np.clip(.55+.4*noise(3,31),.05,1.2)
s=np.clip(.45+.23*noise(3,20)+.14*noise(7,21)+.07*noise(15,22),0,1); s=warp(s,noise(4,40)*14,noise(4,41)*14)
f=np.clip(noise(60,50)-2.1,0,1)
im=np.dstack([t.clip(0,1),s,nd.gaussian_filter(f,.6)*1.5]); Image.fromarray((im.clip(0,1)*255).astype('uint8')).save(os.path.join(OUT,'silk.png'))
# A crowd: 16 people in the dark, lit from the pitch and rimmed from the roof. alpha is the person, 4x4
import math
from PIL import ImageDraw,ImageFilter
C=256; sheet=Image.new('RGBA',(C*4,C*4)); R=np.random.default_rng(8); K=3
for i in range(16):
    im=Image.new('RGBA',(C*K,C*K)); d=ImageDraw.Draw(im); m=C*K/256; X=lambda x,y,w,h,c,rot=0:d.ellipse([(x-w)*m,(y-h)*m,(x+w)*m,(y+h)*m],fill=c)
    skin=[(94,58,40),(150,98,70),(214,160,126),(120,76,54)][i%4]; cloth=(255,255,255); hair=[(24,18,20),(60,34,20),(20,20,34),(110,70,34)][(i//2)%4]
    def arm(pts,w): d.line([(x*m,y*m) for x,y in pts],fill=cloth,width=int(w*m),joint='curve'); x,y=pts[-1]; X(x,y,11,12,skin)
    up=i%5 in(1,3); one=i%5==2; lean=int(R.integers(-8,9)); hx=128+lean
    if up: arm([(84,170),(60,112),(74,52)],25); arm([(172,170),(198,112),(182,52)],25)
    elif one: arm([(172,170),(200,120),(190,54)],25); arm([(84,170),(66,214),(92,238)],26)
    else: arm([(84,172),(64,214),(104,232)],27); arm([(172,172),(192,214),(152,232)],27)
    d.rounded_rectangle([76*m,142*m,180*m,300*m],radius=34*m,fill=cloth); d.rectangle([115*m,128*m,141*m,152*m],fill=tuple(int(c*.7) for c in skin))
    if i%7==4: d.polygon([(76*m,150*m),(180*m,150*m),(172*m,170*m),(84*m,170*m)],fill=(255,120,40))
    X(hx,104,27,34,skin); X(hx,86,30,22,hair); d.rectangle([(hx-29)*m,84*m,(hx+29)*m,92*m],fill=hair)
    if i%6==5: d.rounded_rectangle([(hx-31)*m,72*m,(hx+31)*m,94*m],radius=9*m,fill=(255,255,255))
    a=np.asarray(im).astype(float); y=np.mgrid[0:C*K,0:C*K][0]/(C*K); al=a[...,3]/255
    shade=(1.06-.62*y)[...,None]; blur=nd.gaussian_filter(al,5*K); rim=np.clip((al-np.roll(blur,6*K,0))*1.6,0,1)*al
    a[...,:3]=a[...,:3]*shade*(.55+.45*np.clip(blur*1.1,0,1))[...,None]+rim[...,None]*np.array([90,120,170])
    sheet.paste(Image.fromarray(a.clip(0,255).astype('uint8')).resize((C,C),Image.LANCZOS),((i%4)*C,(i//4)*C))
sheet=sheet.resize((1024,1024)); sheet.save(os.path.join(OUT,'crowd.png'))

# The screen that runs round the stadium, as wide as its words need
from PIL import Image,ImageDraw,ImageFont,ImageFilter
f=ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',92); f.set_variation_by_axes([700,85]); im=Image.new('RGB',(3060,128),(3,6,16)); d=ImageDraw.Draw(im)
for k in range(77): d.polygon([(k*40,128),(k*40+22,128),(k*40+70,0),(k*40+48,0)],fill=(6,12,30))
x=30
for t,c in(('GFC',(255,255,255)),('COMETS',(255,120,30)),('THE STARS ARE WATCHING',(255,40,90)),('GALACTIC FOOTBALL CENTER',(90,190,255)),('PULSE!',(120,240,255))): d.text((x,64),t,font=f,anchor='lm',fill=c); x+=d.textlength(t,font=f)+34; d.rectangle([x-10,24,x-2,104],fill=(40,90,200)); x+=26
a=np.maximum(np.asarray(im),np.asarray(im.filter(ImageFilter.GaussianBlur(6)))); Image.fromarray(a).resize((2048,128),Image.LANCZOS).save(os.path.join(OUT,'screens.png'))
