# every cursor = her FULL BODY + small simple symbol top-left (hotspot). No moonflowers except idle anim.
import sys, math, numpy as np
sys.path.insert(0,'tools')
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import binary_dilation
import bubble as B
N=128
body=Image.open('px/body120_full.png'); BX,BY=N-body.width,N-body.height   # 27,8
OUT=(85,44,63); WHITE=(250,247,246); SH1=(236,228,229); SH2=(214,198,202); MID=(150,104,124)
def canvas(): c=Image.new('RGBA',(N,N)); c.alpha_composite(body,(BX,BY)); return c
def om(a):
    p=np.pad(a,1); return a&~(p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:])
def shape(a,shade_x=None):
    im=np.zeros((N,N,4),np.uint8); im[a]=(*WHITE,255)
    if shade_x is not None: im[a&(np.mgrid[0:N,0:N][1]>shade_x)]=(*SH1,255)
    im[om(a)]=(*OUT,255); return Image.fromarray(im)
def poly(pts): m=Image.new('L',(N,N)); ImageDraw.Draw(m).polygon(pts,fill=255); return np.array(m)>0
def arrow_mask(s=1.0): return poly([(x*s,y*s) for x,y in [(0,0),(0,34),(8,26),(14,39),(20,36),(14,24),(25,24)]])
def dbl(cx,cy,ang,L=16,w=2,hw=6,hl=7):
    P=[(-L,0),(-L+hl,-hw),(-L+hl,-w),(L-hl,-w),(L-hl,-hw),(L,0),(L-hl,hw),(L-hl,w),(-L+hl,w),(-L+hl,hw)]
    ca,sa=math.cos(ang),math.sin(ang); return poly([(cx+x*ca-y*sa,cy+x*sa+y*ca) for x,y in P])
def put(c,img): c.alpha_composite(img)
def arrow(c): put(c,shape(arrow_mask(),12))
def spinner(cx,cy,R,k,NF=12,th_=1.3,ry=None):
    ys,xs=np.mgrid[0:N,0:N]; dx=xs-cx; dy=(ys-cy)*(R/ry if ry else 1)
    rho=np.hypot(dx,dy); ring=(rho>R-th_)&(rho<R+th_)
    th=(np.arctan2(dy,dx)+math.pi/2)%(2*math.pi); lead=2*math.pi*k/NF; rel=(lead-th)%(2*math.pi)
    arc=ring&(rel<2*math.pi*0.33)
    im=np.zeros((N,N,4),np.uint8); im[binary_dilation(ring)&~ring]=(*WHITE,255); im[ring]=(*SH2,255)
    im[arc]=(*OUT,255); im[arc&(rel>2*math.pi*0.18)]=(*MID,255); return Image.fromarray(im)
def glyph(ch,x,y,size):
    f=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',size); m=Image.new('L',(N,N)); ImageDraw.Draw(m).text((x,y),ch,font=f,fill=255,anchor='ma')
    q=np.array(m)>110; im=np.zeros((N,N,4),np.uint8); im[binary_dilation(q)&~q]=(*WHITE,255); im[q]=(*OUT,255); return Image.fromarray(im)
icons={}; hot={}; anim={}
def mk(n,hs,c,frames=None):
    icons[n]=c; hot[n]=hs
    if frames: anim[n]=frames
c=canvas(); arrow(c); mk('一般選取 Normal',(0,0),c)
c=canvas(); arrow(c); put(c,glyph('?',14,40,30)); mk('說明選取 Help',(0,0),c)
DOT=[".###.","#...#","#...#","#...#",".###."]
def dots(k,cx=14,cy=14,R=10,n=8):
    im=np.zeros((N,N,4),np.uint8)
    for i in range(n):
        a=2*math.pi*i/n; x0=round(cx+R*math.sin(a))-2; y0=round(cy-R*math.cos(a))-2
        on=(i==k%n); prev=(i==(k-1)%n)
        for dy,row in enumerate(DOT):
            for dx,ch in enumerate(row):
                if ch=='#': im[y0+dy,x0+dx]=(*OUT,255)
                elif dy and dx and dy<4 and dx<4: im[y0+dy,x0+dx]=(*(OUT if on else MID if prev else WHITE),255)
    return Image.fromarray(im)
def working(k): c=canvas(); put(c,dots(k)); return c
fr=[working(k) for k in range(8)]; mk('背景工作 Working',(14,14),fr[0],fr)
def busy(k): c=canvas(); put(c,spinner(BX+50,6,24,k,th_=1.2,ry=4)); return c
fr=[busy(k) for k in range(12)]; mk('忙碌 Busy',(BX+50,6),fr[2],fr)
c=canvas(); d=ImageDraw.Draw(c)
for (x0,y0,x1,y1) in ((16,1,16,11),(16,21,16,31),(1,16,11,16),(21,16,31,16)):
    d.rectangle((x0-1,y0-1,x1+1,y1+1),fill=(*WHITE,255),outline=(*OUT,255))
d.point((16,16),fill=(*OUT,255)); mk('精確選取 Precision',(16,16),c)
def textf(k):
    base,(tx,ty)=B.get(26,12,deco=False); a=base.copy(); cx=B.M+13; cy=B.M+6
    for i,px in enumerate((cx-5,cx-1,cx+3)):
        a[cy-1:cy+1,px:px+2]=(*(B.DOT_ON if i<k else B.DOT_DIM),255)     # flat dots
    c=canvas(); c.alpha_composite(Image.fromarray(a),(0,0)); return c,(tx,ty)
fr=[textf(k) for k in range(4)]; mk('文字選取 Text',fr[0][1],fr[3][0],[f for f,_ in fr])
c=canvas(); put(c,shape(poly([(2,34),(4,27),(24,7),(29,12),(9,32)]),16)); ImageDraw.Draw(c).line((3,33,6,30),fill=(*OUT,255)); mk('手寫 Handwriting',(2,34),c)
c=canvas(); d=ImageDraw.Draw(c); d.ellipse((1,1,31,31),fill=(*OUT,255)); d.ellipse((5,5,27,27),fill=(0,0,0,0))
d.polygon([(8,22),(22,8),(25,11),(11,25)],fill=(*OUT,255)); d.ellipse((0,0,32,32),outline=(*WHITE,255)); mk('無法使用 Unavailable',(16,16),c)
for n,ang in (('垂直調整 Vertical',math.pi/2),('水平調整 Horizontal',0),('對角調整1 Diagonal1',math.pi/4),('對角調整2 Diagonal2',-math.pi/4)):
    c=canvas(); put(c,shape(dbl(17,17,ang))); mk(n,(17,17),c)
c=canvas(); put(c,shape(dbl(17,17,0)|dbl(17,17,math.pi/2))); mk('移動 Move',(17,17),c)
c=canvas(); put(c,shape(poly([(13,1),(25,14),(17,14),(17,34),(9,34),(9,14),(1,14)]),13)); mk('替代選取 Alternate',(13,1),c)
c=canvas(); arrow(c); d=ImageDraw.Draw(c)
for (x0,y0) in ((3,44),(13,44)): d.rounded_rectangle((x0,y0,x0+14,y0+8),4,fill=(*WHITE,255),outline=(*OUT,255))
d.rounded_rectangle((7,46,23,50),2,outline=(*OUT,255)); mk('連結選取 Link',(0,0),c)
c=canvas(); m=Image.new('L',(N,N)); dd=ImageDraw.Draw(m); dd.ellipse((1,1,25,25),fill=255); dd.polygon([(3,18),(13,36),(23,18)],fill=255)
put(c,shape(np.array(m)>0)); ImageDraw.Draw(c).ellipse((9,9,17,17),outline=(*OUT,255)); mk('位置選取 Location',(13,36),c)
c=canvas(); arrow(c); d=ImageDraw.Draw(c); d.ellipse((7,42,17,52),fill=(*WHITE,255),outline=(*OUT,255)); d.pieslice((3,53,21,71),180,360,fill=(*WHITE,255),outline=(*OUT,255)); mk('人員選取 Person',(0,0),c)
if __name__=='__main__':
    f=ImageFont.truetype('C:/Windows/Fonts/msjh.ttc',15); cols=6; Z=2; cw=N*Z+24; ch=N*Z+44; names=list(icons)
    sheet=Image.new('RGBA',(cols*cw,((len(names)+cols-1)//cols)*ch),(255,255,255,255)); d=ImageDraw.Draw(sheet)
    for i,nm in enumerate(names):
        x=(i%cols)*cw+12; y=(i//cols)*ch+8
        for yy in range(0,N*Z,16):
            for xx in range(0,N*Z,16):
                if (xx//16+yy//16)%2: d.rectangle((x+xx,y+yy,x+xx+15,y+yy+15),fill=(236,236,238))
        sheet.alpha_composite(icons[nm].resize((N*Z,N*Z),Image.NEAREST),(x,y))
        pass
        d.text((x,y+N*Z+4),f'{i+1}. {nm}'+('（動畫）' if nm in anim else ''),font=f,fill=(60,50,60))
        icons[nm].save(f'cur/{i+1:02d}.png')
    sheet.save('cur/design_sheet.png'); print(sheet.size, 'body at',BX,BY)
