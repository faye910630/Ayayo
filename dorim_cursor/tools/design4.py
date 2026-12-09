# Layout like the user's 白仙菊 set: her full body (104px) bottom-right, symbols top-left, ring/bubble above head.
import sys, math, numpy as np
sys.path.insert(0,'tools')
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import binary_dilation
import bubble as B
N=160
body=Image.open('px/body104_full.png'); BX,BY=(N-body.width)//2,N-body.height
bodyA=np.zeros((N,N),bool); bodyA[BY:BY+body.height,BX:BX+body.width]=np.array(body)[...,3]>0
ys_,xs_=np.nonzero(bodyA); HEADX=int(xs_[ys_<BY+40].mean())
OUT=(85,44,63); WHITE=(250,247,246); SH1=(236,228,229); SH2=(214,198,202); MID=(150,104,124)
def canvas(): return Image.new('RGBA',(N,N))
def om(a):
    p=np.pad(a,1); return a&~(p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:])
def shape(a,shade_x=None):
    im=np.zeros((N,N,4),np.uint8); im[a]=(*WHITE,255)
    if shade_x is not None: im[a&(np.mgrid[0:N,0:N][1]>shade_x)]=(*SH1,255)
    im[om(a)]=(*OUT,255); return Image.fromarray(im)
def poly(pts): m=Image.new('L',(N,N)); ImageDraw.Draw(m).polygon(pts,fill=255); return np.array(m)>0
def dbl(cx,cy,ang,L=12,w=2,hw=5,hl=6):
    P=[(-L,0),(-L+hl,-hw),(-L+hl,-w),(L-hl,-w),(L-hl,-hw),(L,0),(L-hl,hw),(L-hl,w),(-L+hl,w),(-L+hl,hw)]
    ca,sa=math.cos(ang),math.sin(ang); return poly([(cx+x*ca-y*sa,cy+x*sa+y*ca) for x,y in P])
def put(c,img): c.alpha_composite(img)
def grid(rows,x0,y0):
    im=np.zeros((N,N,4),np.uint8); cm={'o':OUT,'w':WHITE,'s':SH1}
    for dy,r in enumerate(rows):
        for dx,ch in enumerate(r):
            if ch in cm: im[y0+dy,x0+dx]=(*cm[ch],255)
    return Image.fromarray(im)
DOT=[".###.","#...#","#...#","#...#",".###."]
DOT7=["..###..",".#...#.","#.....#","#.....#","#.....#",".#...#.","..###.."]
def dots(k,cx,cy,R=10,n=8,pat=None):
    pat=pat or DOT; hs=len(pat)//2
    im=np.zeros((N,N,4),np.uint8)
    for i in range(n):
        a=2*math.pi*i/n; x0=round(cx+R*math.sin(a))-hs; y0=round(cy-R*math.cos(a))-hs
        on=(i==k%n); prev=(i==(k-1)%n)
        L=len(pat)
        for dy,row in enumerate(pat):
            inside=[dx for dx,ch in enumerate(row) if ch=='#']
            for dx,ch in enumerate(row):
                if ch=='#': im[y0+dy,x0+dx]=(*OUT,255)
                elif inside and min(inside)<dx<max(inside): im[y0+dy,x0+dx]=(*(OUT if on else MID if prev else WHITE),255)
    return Image.fromarray(im)
icons={}; hot={}; anim={}
def mk(n,hs,c,frames=None):
    icons[n]=c; hot[n]=hs
    if frames: anim[n]=frames
mk('一般選取 Normal',(1,1),canvas())
QM=["..oooo..",".owwwwo.","owwoowwo","owo..owo",".o..owwo","...owwo.","..owwo..","..owo...","..owo...","...o....","..ooo...","..owo...","..ooo..."]
c=canvas(); put(c,grid(QM,2,1)); mk('說明選取 Help',(5,1),c)
fr=[]; 
for k in range(8): c=canvas(); put(c,dots(k,13,13)); fr.append(c)
mk('背景工作 Working',(13,13),fr[0],fr)
fr=[]
for k in range(8): c=canvas(); put(c,dots(k,HEADX,BY-30,R=16,pat=DOT7)); fr.append(c)
mk('忙碌 Busy',(HEADX,BY-30),fr[0],fr)
c=canvas(); d=ImageDraw.Draw(c)
for (x0,y0,x1,y1) in ((12,1,12,8),(12,16,12,23),(1,12,8,12),(16,12,23,12)):
    d.rectangle((x0-1,y0-1,x1+1,y1+1),fill=(*WHITE,255),outline=(*OUT,255))
d.point((12,12),fill=(*OUT,255)); mk('精確選取 Precision',(12,12),c)
# text: user's chosen recoloured pet bubble (with its flowers/leaves), above her head, not covering her
def textf(k):
    base,(tx,ty)=B.get(40,12); a=base.copy(); cx=B.M+20; cy=B.M+6
    for i,px in enumerate((cx-5,cx-1,cx+3)): a[cy-1:cy+1,px:px+2]=(*(B.DOT_ON if i<k else B.DOT_DIM),255)
    bh,bw=a.shape[:2]; big=np.array(Image.fromarray(a).resize((bw*2,bh*2),Image.NEAREST)); bA=big[...,3]>0
    ox=min(max(HEADX-bw,0),N-bw*2); oy=0
    m=np.zeros((N,N),bool); m[oy:oy+bh*2,ox:ox+bw*2]=bA
    assert not (m&bodyA).any(), 'bubble covers her'
    c=canvas(); c.alpha_composite(Image.fromarray(big),(ox,oy)); return c,(ox+tx*2+1,oy+ty*2+1)
fr=[textf(k) for k in range(4)]; mk('文字選取 Text',fr[0][1],fr[3][0],[f for f,_ in fr])
c=canvas(); put(c,shape(poly([(1,24),(3,18),(17,4),(21,8),(7,22)]),11)); ImageDraw.Draw(c).line((2,23,4,21),fill=(*OUT,255)); mk('手寫 Handwriting',(1,24),c)
c=canvas(); d=ImageDraw.Draw(c); d.ellipse((1,1,23,23),fill=(*OUT,255)); d.ellipse((4,4,20,20),fill=(0,0,0,0))
d.polygon([(6,16),(16,6),(18,8),(8,18)],fill=(*OUT,255)); d.ellipse((0,0,24,24),outline=(*WHITE,255)); mk('無法使用 Unavailable',(12,12),c)
for n,ang in (('垂直調整 Vertical',math.pi/2),('水平調整 Horizontal',0),('對角調整1 Diagonal1',math.pi/4),('對角調整2 Diagonal2',-math.pi/4)):
    c=canvas(); put(c,shape(dbl(13,13,ang))); mk(n,(13,13),c)
c=canvas(); put(c,shape(dbl(13,13,0)|dbl(13,13,math.pi/2))); mk('移動 Move',(13,13),c)
c=canvas(); put(c,shape(poly([(9,1),(18,10),(12,10),(12,25),(6,25),(6,10),(0,10)]),9)); mk('替代選取 Alternate',(9,1),c)
HAND=["....oo......","...owwo.....","...owwo.....","...owwoooo..","...owwowwooo",".ooowwowwowwo","owwowwwwwowwo","owwwwwwwwwwwo","owwwwwwwwwwso",".owwwwwwwwwso",".owwwwwwwwsso","..owwwwwwsso.","..owwwwwwsso.","...oooooooo.."]
c=canvas(); put(c,grid(HAND,1,1)); mk('連結選取 Link',(6,1),c)
c=canvas(); m=Image.new('L',(N,N)); dd=ImageDraw.Draw(m); dd.ellipse((1,1,19,19),fill=255); dd.polygon([(2,13),(10,27),(18,13)],fill=255)
put(c,shape(np.array(m)>0)); ImageDraw.Draw(c).ellipse((7,7,13,13),outline=(*OUT,255)); mk('位置選取 Location',(10,27),c)
PERSON=["...oooo...","..owwwwo..","..owwwwo..","..owwwwo..","...oooo...","..oooooo..",".owwwwwwo.","owwwwwwsso","owwwwwwsso","oooooooooo"]
c=canvas(); put(c,grid(PERSON,2,2)); mk('人員選取 Person',(7,2),c)

import wings
WK,ROOTF,WANG=2.2,0.58,25
_pad=np.zeros((N,N,4),np.uint8); _pad[BY:BY+body.height,BX:BX+body.width]=np.array(body)
BODYW=Image.fromarray(wings.compose(_pad,WK,(BX+body.width//2-1,BY+int(body.height*ROOTF)),WANG))
bodyA=np.array(BODYW)[...,3]>0
SK=1.6; SOX,SOY=BX-34,BY-34          # symbols: enlarged, tucked next to her hat (top-left)
def retrace(layer,k):
    a=np.array(layer); m=a[...,3]>0
    h,w=m.shape; nh,nw=int(h*k),int(w*k)
    big=np.array(Image.fromarray((m*255).astype(np.uint8)).resize((nw,nh),Image.BILINEAR))>110
    col=np.array(layer.resize((nw,nh),Image.NEAREST))
    out=np.zeros((nh,nw,4),np.uint8); out[big]=col[big]; out[big&(col[...,3]==0)]=(*WHITE,255)
    edge=om(big); out[edge]=(*OUT,255)
    return Image.fromarray(out)
STATIC_POS={'忙碌 Busy','文字選取 Text'}
SMALL={'說明選取 Help','連結選取 Link','人員選取 Person'}
def symk(n): return SK*1.8 if n in SMALL else SK
def glyph_solid(ch,x,y,size):
    f=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',size); m=Image.new('L',(N,N)); ImageDraw.Draw(m).text((x,y),ch,font=f,fill=255,anchor='ma')
    q=np.array(m)>110; im=np.zeros((N,N,4),np.uint8); im[binary_dilation(q)&~q]=(*WHITE,255); im[q]=(*OUT,255); return Image.fromarray(im),q
def finish(n,layer,base=None):
    c=Image.new('RGBA',(N,N)); c.alpha_composite(base or BODYW)
    if n=='說明選取 Help':
        g,q=glyph_solid('?',SOX+16,SOY,46); c.alpha_composite(g)
        ys,xs=np.nonzero(q); hot[n]=(int(xs[ys==ys.min()].mean()),int(ys.min())); return c
    if n in STATIC_POS: c.alpha_composite(layer); return c
    a=np.array(layer); ys,xs=np.nonzero(a[...,3])
    if len(xs)==0: return c
    crop=layer.crop((0,0,xs.max()+2,ys.max()+2)); big=retrace(crop,symk(n))
    c.alpha_composite(big,(SOX,SOY)); return c
RAW={n:(icons[n],anim.get(n)) for n in icons}
for n in list(icons):
    hx,hy=hot[n]
    if n not in STATIC_POS and n not in ('一般選取 Normal','說明選取 Help'): hot[n]=(SOX+int(hx*symk(n)),SOY+int(hy*symk(n)))
    if n in anim: anim[n]=[finish(n,f) for f in anim[n]]
    icons[n]=finish(n,icons[n])
if __name__=='__main__':
    f=ImageFont.truetype('C:/Windows/Fonts/msjh.ttc',15); cols=6; Z=2; cw=N*Z+24; ch=N*Z+44; names=list(icons)
    sheet=Image.new('RGBA',(cols*cw,((len(names)+cols-1)//cols)*ch),(255,255,255,255)); d=ImageDraw.Draw(sheet)
    for i,nm in enumerate(names):
        x=(i%cols)*cw+12; y=(i//cols)*ch+8
        for yy in range(0,N*Z,16):
            for xx in range(0,N*Z,16):
                if (xx//16+yy//16)%2: d.rectangle((x+xx,y+yy,x+xx+15,y+yy+15),fill=(236,236,238))
        sheet.alpha_composite(icons[nm].resize((N*Z,N*Z),Image.NEAREST),(x,y))
        d.text((x,y+N*Z+4),f'{i+1}. {nm}'+('（動畫）' if nm in anim else ''),font=f,fill=(60,50,60))
        icons[nm].save(f'cur/{i+1:02d}.png')
    sheet.save('cur/design_sheet.png'); print(sheet.size,'body',BX,BY,'headx',HEADX,'text hot',hot['文字選取 Text'])
