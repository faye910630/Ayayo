import numpy as np, math
from PIL import Image, ImageDraw, ImageFont
head=Image.open('px/head80_full.png')            # 110x80
ha=np.array(head); op=ha[...,3]>0
lum=ha[...,:3].mean(-1); dk=ha[op&(lum<lum[op].min()+40)][:,:3]
OUT=tuple(int(v) for v in np.median(dk,0)); print('OUT',OUT)
WHITE=(250,247,246); SH1=(236,228,229); SH2=(214,198,202); SH3=(196,176,182)
RIB=(210,194,206); THR1=(248,226,220); THR2=(236,202,200)
N=128
def canvas(): return Image.new('RGBA',(N,N),(0,0,0,0))
def outline_mask(a):
    p=np.pad(a,1); inner=p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:]
    return a&~inner
def moonflower(d,rot=0.0):
    r=d/2-0.5; c=(d-1)/2; img=np.zeros((d,d,4),np.uint8)
    ys,xs=np.mgrid[0:d,0:d]; dx,dy=xs-c,ys-c; rho=np.hypot(dx,dy); th=np.arctan2(dy,dx)-rot-math.pi/2
    R=r*(0.95+0.05*np.cos(5*th))
    inside=rho<=R+0.25
    img[inside]=(*WHITE,255)
    # soft shading on lower-right petals
    sh=inside&(np.cos(th-0.9)<-0.2)&(rho>r*0.55); img[sh]=(*SH1,255)
    # ribs (star)
    ang=(th%(2*math.pi/5)); ang=np.minimum(ang,2*math.pi/5-ang)
    rib=inside&(ang*rho<0.5)&(rho>r*0.3)&(rho<R-0.8); img[rib]=(*RIB,255)
    thr=rho<r*0.40*(0.72+0.28*np.cos(5*th)); img[thr&inside]=(*THR1,255); img[(rho<r*0.16)&inside]=(*THR2,255)
    img[outline_mask(inside)]=(*OUT,255)
    return Image.fromarray(img)
def poly_shape(pts,fill=WHITE,shade=True):
    m=Image.new('L',(N,N),0); ImageDraw.Draw(m).polygon(pts,fill=255)
    a=np.array(m)>0; img=np.zeros((N,N,4),np.uint8); img[a]=(*fill,255)
    if shade:
        xs=np.array([p[0] for p in pts]); cx=xs.mean()
        X=np.mgrid[0:N,0:N][1]; img[a&(X>cx+2)]=(*SH1,255)
    img[outline_mask(a)]=(*OUT,255); return Image.fromarray(img)
def arrow(s=1.0,ox=0,oy=0):
    P=[(0,0),(0,34),(8,26),(14,39),(20,36),(14,24),(25,24)]
    return poly_shape([(ox+x*s,oy+y*s) for x,y in P])
def paste(base,im,x,y): base.alpha_composite(im,(int(x),int(y)))
def dbl_arrow(angle):
    L=52; w=5; hw=13; hl=14
    pts=[(-L,0),(-L+hl,-hw),(-L+hl,-w),(L-hl,-w),(L-hl,-hw),(L,0),(L-hl,hw),(L-hl,w),(-L+hl,w),(-L+hl,hw)]
    ca,sa=math.cos(angle),math.sin(angle)
    return [(64+x*ca-y*sa,64+x*sa+y*ca) for x,y in pts]
def bubble_q(img,x,y):
    d=ImageDraw.Draw(img); d.rounded_rectangle((x,y,x+30,y+26),8,fill=(*WHITE,255),outline=(*OUT,255))
    d.polygon([(x+6,y+25),(x+4,y+33),(x+14,y+25)],fill=(*WHITE,255)); d.line([(x+6,y+26),(x+4,y+33),(x+13,y+26)],fill=(*OUT,255))
    f=ImageFont.truetype('C:/Windows/Fonts/consolab.ttf',22); m=Image.new('L',(30,26)); ImageDraw.Draw(m).text((8,0),'?',font=f,fill=255)
    a=np.array(m)>128; q=np.zeros((26,30,4),np.uint8); q[a]=(*OUT,255); img.alpha_composite(Image.fromarray(q),(x,y))
icons={}; hot={}
def mk(name,hs): c=canvas(); icons[name]=c; hot[name]=hs; return c
c=mk('一般選取 Normal',(0,0)); paste(c,head,18,48); paste(c,arrow(),0,0)
c=mk('說明選取 Help',(0,0)); paste(c,head,18,48); paste(c,arrow(),0,0)
fq=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',34)
m=Image.new('L',(N,N)); ImageDraw.Draw(m).text((104,6),'?',font=fq,fill=255,anchor='ma')
q=np.array(m)>110
from scipy.ndimage import binary_dilation
ring=binary_dilation(q,iterations=1)&~q
im=np.zeros((N,N,4),np.uint8); im[ring]=(*WHITE,255); im[q]=(*OUT,255); c.alpha_composite(Image.fromarray(im))
c=mk('背景工作 Working',(0,0)); paste(c,head,18,48); paste(c,arrow(),0,0); paste(c,moonflower(25,0.3),96,16)
c=mk('忙碌 Busy',(64,24)); paste(c,Image.open('cur/busy_f02.png'),0,0)
c=mk('精確選取 Precision',(64,64)); d=ImageDraw.Draw(c)
for (x0,y0,x1,y1) in ((64,14,64,52),(64,76,64,114),(14,64,52,64),(76,64,114,64)):
    d.rectangle((min(x0,x1)-2,min(y0,y1)-2,max(x0,x1)+2,max(y0,y1)+2),fill=(*WHITE,255),outline=(*OUT,255))
    d.line((x0,y0,x1,y1),fill=(*SH3,255))
paste(c,moonflower(15),57,57)
c=mk('文字選取 Text',(65,96)); paste(c,Image.open('cur/text_f3.png'),0,0)
c=mk('手寫 Handwriting',(20,108))
pen=[(20,108),(26,88),(84,30),(98,44),(40,102)]; paste(c,poly_shape(pen),0,0)
d=ImageDraw.Draw(c); d.line((24,104,30,98),fill=(*OUT,255)); paste(c,moonflower(29,0.8),82,10)
c=mk('無法使用 Unavailable',(30,30)); paste(c,head,18,48)
d=ImageDraw.Draw(c); d.ellipse((4,4,56,56),fill=(*WHITE,255),outline=(*OUT,255)); d.ellipse((11,11,49,49),fill=(*OUT,255)); d.ellipse((12,12,48,48),fill=(0,0,0,0),outline=(*OUT,255))

c2=Image.new('RGBA',(N,N)); ImageDraw.Draw(c2).polygon([(14,40),(40,14),(46,20),(20,46)],fill=(*THR2,255),outline=(*OUT,255)); c.alpha_composite(c2)
for nm,ang in (('垂直調整 Vertical',math.pi/2),('水平調整 Horizontal',0),('對角調整1 Diagonal1',math.pi/4),('對角調整2 Diagonal2',-math.pi/4)):
    c=mk(nm,(64,64)); paste(c,poly_shape(dbl_arrow(ang),shade=False),0,0); paste(c,moonflower(19),55,55)
c=mk('移動 Move',(64,64))
paste(c,poly_shape(dbl_arrow(0),shade=False),0,0); paste(c,poly_shape(dbl_arrow(math.pi/2),shade=False),0,0)
paste(c,moonflower(23),53,53)
c=mk('替代選取 Alternate',(64,8))
up=[(64,8),(84,36),(70,36),(70,96),(58,96),(58,36),(44,36)]; paste(c,poly_shape(up),0,0); paste(c,moonflower(23,0.2),53,92)
c=mk('連結選取 Link',(0,0)); paste(c,arrow(),0,0); paste(c,moonflower(41,0.25),40,40)
c=mk('位置選取 Location',(64,120))
pin=Image.new('L',(N,N)); dd=ImageDraw.Draw(pin); dd.ellipse((36,16,92,72),fill=255); dd.polygon([(40,58),(64,120),(88,58)],fill=255)
a=np.array(pin)>0; im=np.zeros((N,N,4),np.uint8); im[a]=(*WHITE,255); im[outline_mask(a)]=(*OUT,255); paste(c,Image.fromarray(im),0,0); paste(c,moonflower(35,0.1),46,26)
c=mk('人員選取 Person',(0,0)); paste(c,head,18,48); paste(c,arrow(),0,0); paste(c,moonflower(19,0.6),100,30)
# sheet
f=ImageFont.truetype('C:/Windows/Fonts/msjh.ttc',15)
cols=6; Z=2; cw=N*Z+24; ch=N*Z+44; names=list(icons)
sheet=Image.new('RGBA',(cols*cw,((len(names)+cols-1)//cols)*ch),(255,255,255,255)); d=ImageDraw.Draw(sheet)
for i,nm in enumerate(names):
    x=(i%cols)*cw+12; y=(i//cols)*ch+8
    for yy in range(0,N*Z,16):
        for xx in range(0,N*Z,16):
            if (xx//16+yy//16)%2: d.rectangle((x+xx,y+yy,x+xx+15,y+yy+15),fill=(236,236,238))
    sheet.alpha_composite(icons[nm].resize((N*Z,N*Z),Image.NEAREST),(x,y))
    hx,hy=hot[nm]; d.ellipse((x+hx*Z-4,y+hy*Z-4,x+hx*Z+4,y+hy*Z+4),outline=(230,60,60),width=2)
    d.text((x,y+N*Z+4),f'{i+1}. {nm}',font=f,fill=(60,50,60))
    icons[nm].save(f'cur/{i+1:02d}.png')
sheet.save('cur/design_sheet.png'); print(sheet.size)
