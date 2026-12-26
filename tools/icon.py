import numpy as np
from PIL import Image,ImageFilter,ImageDraw,ImageFont
import glob
N=1024
Y,X=np.mgrid[0:N,0:N].astype(np.float32)+.5
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def sd(x,y,cx,cy,hw,hh,r,rot=0,p=2.6):
    c,s=np.cos(rot),np.sin(rot);x=x-cx;y=y-cy;x,y=c*x+s*y,-s*x+c*y
    dx=np.abs(x)-hw+r;dy=np.abs(y)-hh+r;mx=np.maximum(dx,0);my=np.maximum(dy,0)
    return np.minimum(np.maximum(dx,dy),0)+(mx**p+my**p)**(1/p)-r
# закат над горами: фон значка
stops=[(0,(18,62,104)),(.34,(52,132,170)),(.56,(250,206,132)),(.68,(247,140,72)),(.8,(96,52,92)),(1,(24,20,48))]
def scene():
    t=(Y+.10*(X-N/2))/N; im=np.zeros((N,N,3),np.float32)
    for c in range(3): im[...,c]=np.interp(t,[s[0] for s in stops],[s[1][c] for s in stops])
    g=np.exp(-(((X-560)/330)**2+((Y-600)/170)**2)); im+=g[...,None]*np.array([70,46,10])
    m1=700+90*np.sin(X/150+.6)-.32*np.abs(X-800)+60; m2=800+60*np.sin(X/110+2)-.25*np.abs(X-230)+40
    for m,col in((m1,(70,40,84)),(m2,(26,20,46))): a=sm(-3,3,Y-m)[...,None]*.9; im=im*(1-a)+np.array(col,np.float32)*a
    return np.clip(im,0,255)
def sample(im,x,y):
    x=np.clip(x,0,N-1.01);y=np.clip(y,0,N-1.01);a=x.astype(int);b=y.astype(int);u=(x-a)[...,None];v=(y-b)[...,None]
    return (im[b,a]*(1-u)+im[b,a+1]*u)*(1-v)+(im[b+1,a]*(1-u)+im[b+1,a+1]*u)*v
def glass(base,cx,cy,hw,hh,r,rot,lw,tint,k):
    f=lambda x,y:sd(x,y,cx,cy,hw,hh,r,rot); d=f(X,Y); nx=f(X+1,Y)-f(X-1,Y);ny=f(X,Y+1)-f(X,Y-1);n=np.sqrt(nx*nx+ny*ny)+1e-4;nx/=n;ny/=n
    sh=np.exp(-np.maximum(f(X,Y-16),0)/26)*.42; base=base*(1-(sh*(d>-2))[...,None])
    t=np.clip(1+d/lw,0,1);lens=(1-np.sqrt(np.maximum(1-t*t,0)))*lw*2.4
    bl=np.asarray(Image.fromarray(base.astype(np.uint8)).filter(ImageFilter.GaussianBlur(26)),np.float32); o=np.zeros_like(base)
    for c in range(3):
        q=lens+(c-1)*-t*t*12; o[...,c]=(sample(bl,X-nx*q,Y-ny*q)*(1-.8*sm(.1,.8,t))[...,None]+sample(base,X-nx*q,Y-ny*q)*(.8*sm(.1,.8,t))[...,None])[...,c]
    g=o.mean(2,keepdims=True); o=g+(o-g)*1.35; o=o*(1-k)+np.array(tint,np.float32)*k
    nd=nx*-.5+ny*-.87; rim=sm(13,2,-d)*(.2+.8*np.abs(nd)**2.2)*np.where(nd>0,1,.6); glow=t**4*(.10+.25*np.maximum(nd,0)); top=.12*sm(.3,-.9,(Y-cy)/hh)
    o=o+255*(rim*.95+glow+top)[...,None]; a=sm(1,-1,d)[...,None]; return base*(1-a)+np.clip(o,0,255)*a
def letter(im,size,cy,rot=0):
    f=ImageFont.truetype(glob.glob('/usr/share/fonts/**/OpenSans-Bold.ttf',recursive=True)[0],size); L=Image.new('L',(N,N));ImageDraw.Draw(L).text((N/2,cy),'Я',font=f,fill=255,anchor='mm')
    sh=np.asarray(L.filter(ImageFilter.GaussianBlur(14)),np.float32)/255; im=im*(1-.38*np.roll(sh,10,0))[...,None]
    a=(np.asarray(L,np.float32)/255)[...,None]; g=np.clip(1-(Y-cy+size*.36)/(size*.72),0,1)[...,None]; return im*(1-a)+(np.array([226,236,250])*(1-g)+np.array([255,255,255])*g)*a
def make(small):
    S=scene()
    if small: im=glass(S,N/2,N/2,452,452,232,0,120,(40,70,120),.10); im=letter(im,860,N/2-4)
    else:
        im=glass(S,N/2,N/2,452,452,232,0,84,(20,40,80),.03)
        im=glass(im,574,486,250,300,104,.21,64,(255,255,255),.10); im=glass(im,488,524,262,312,112,-.07,72,(30,46,84),.22); im=letter(im,430,516)
    a=sm(1,-1,sd(X,Y,N/2,N/2,452,452,232)); sh=np.exp(-np.maximum(sd(X,Y-14,N/2,N/2,452,452,232),0)/18)*.35; A=a+sh*(1-a)
    o=np.dstack([im*(a/np.maximum(A,1e-4))[...,None],A*255]); return Image.fromarray(np.clip(o,0,255).astype(np.uint8),'RGBA')
big,sml=make(False),make(True); ims=[(sml if s<=40 else big).resize((s,s),Image.LANCZOS) for s in(16,20,24,32,40,48,64,96,128,256)]
ims[-1].save('web/app.ico',format='ICO',append_images=ims[:-1],sizes=[i.size for i in ims]); big.resize((512,512),Image.LANCZOS).save('out/icon.png')
sheet=Image.open('desk.jpg').convert('RGB').crop((500,300,1500,720)); x=20
for i in (big.resize((360,360),Image.LANCZOS),*[ims[k] for k in(9,6,5,3,0)]): sheet.paste(i,(x,30),i); x+=i.width+18
bar=Image.new('RGB',(200,60),(32,32,32)); 
for k,i in enumerate((ims[2],ims[0],ims[3])): bar.paste(i,(14+k*50,14),i)
sheet.paste(bar,(720,340)); sheet.save('icon_sheet.png')
