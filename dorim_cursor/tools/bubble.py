# Port of MoonBubble.cs (desktop-pet dialog box), recoloured to this artwork's palette
import numpy as np, math
from PIL import Image
M=6
OUT=(85,44,63)
Col={'o':OUT,'W':(255,251,250),'s':(228,216,224),'y':(248,230,224),'Y':(240,210,206),'c':(226,186,190),
     'S':(214,198,202),'L':(212,194,204),'D':(180,156,172),'v':(176,150,166),'g':(132,98,118),'x':(242,234,236)}
Edge=(128,86,106); Gap=(255,251,250); Inner=(234,222,226); Fill0=(255,251,250); Fill1=(250,243,243)
FA=["....ooo....","..ooWWWoo..",".oWWWsWWWo.","oWsWWsWWsWo","oWWsyYysWWo","osWsYcYsWso","oWWsyYysWWo",".oWsWsWsWo.","..oWWoWWo..","...ooSSo...",".....oSSo..","......oSo..",".......o..."]
FS=["..ooo..",".oWsWo.","oWyYyWo","osYcYso","oWsysWo",".oWWWo.","..oSo..","...oSo.","....o.."]
Heart=[".gg.gg.","gLLgLLg","gLDLLLg",".gLDLg.","..gLg..","...g..."]
HeartS=[".g.g.","gLgLg","gLDLg",".gLg.","..g.."]
Bud=["..g.",".gWg",".gWg","gSg.",".g.."]
ShadowHeart=[".xx.xx.","xxxxxxx","xxxxxxx",".xxxxx.","..xxx..","...x..."]
Bayer=[[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]]
def get(w,h,tail=True,deco=True,body=True):
    W=w+2*M; H=h+2*M+3; a=np.zeros((H,W,4),np.uint8)
    def put(x,y,c):
        if 0<=x<W and 0<=y<H: a[y,x]=(*c,255)
    def stamp(rows,x0,y0,flip=False):
        for dy,row in enumerate(rows):
            for dx in range(len(row)):
                ch=row[len(row)-1-dx] if flip else row[dx]
                if ch!='.': put(x0+dx,y0+dy,Col[ch])
    def line(*pts):
        for p,q in zip(pts,pts[1:]):
            n=max(abs(q[0]-p[0]),abs(q[1]-p[1]),1)
            for k in range(n+1): put(round(p[0]+(q[0]-p[0])*k/n),round(p[1]+(q[1]-p[1])*k/n),Col['v'])
    r=4
    if body:
        for y in range(h):
            for x in range(w):
                cx=min(max(x,r),w-1-r); cy=min(max(y,r),h-1-r)
                if x!=cx or y!=cy:
                    d=r-math.sqrt((x-cx)**2+(y-cy)**2)
                    if d<-0.2: continue
                    depth=int(max(d,0)+0.35)
                else: depth=min(x,y,w-1-x,h-1-y)
                c=Edge if depth==0 else Gap if depth==1 else Inner if depth==2 else (Fill0 if y/h<0.55+0.25*(Bayer[y%4][x%4]/16-0.5) else Fill1)
                put(M+x,M+y,c)
    tx=M+w//2
    if tail:
        for i in range(4):
            for dx in range(-(3-i),4-i): put(tx+dx,M+h-1+i,Edge if abs(dx)==3-i else Fill1)
        for dx in range(-2,3): put(tx+dx,M+h-1,Fill1)
    if body: stamp(ShadowHeart,M+w-12,M+4); stamp(ShadowHeart,M+4,M+h-9,True)
    if deco:
        line((M+3,M+8),(M+1,M+12),(M+3,M+15)); line((M+9,M+2),(M+16,M-1),(M+19,M+1))
        stamp(Heart,M+14,M-4); stamp(HeartS,M-4,M+9,True); stamp(FS,M+7,M-6); stamp(FA,M-6,M-5)
        R=M+w; B=M+h
        line((R-3,B-12),(R-1,B-16),(R+1,B-17),(R+2,B-15)); line((R-16,B+1),(R-20,B+2),(R-22,B),(R-21,B-1))
        stamp(Heart,R-7,B-2); stamp(HeartS,R-1,B-9); stamp(Bud,R-1,B-19); stamp(FS,R-15,B-6,True); stamp(FA,R-9,B-13,True)
    return a, (tx, M+h+2)
DOT_ON=(110,66,88); DOT_DIM=(214,196,204)
def text_cursor_frames(w=50,h=30,N=128):
    base,(tx,ty)=get(w,h)
    bh,bw=base.shape[:2]; ox=(N-bw*2)//2; oy=(N-bh*2)//2
    frames=[]
    cx=M+w//2; cy=M+h//2
    pos=[cx-6,cx-1,cx+4]
    for f in range(4):           # dots light up one by one, then rest
        a=base.copy()
        for i,px in enumerate(pos):
            on=(i<f) if f<4 else False
            c=DOT_ON if i<f else DOT_DIM
            lift=1 if (i==f-1) else 0
            for yy in range(2):
                for xx in range(2): a[cy-1+yy-lift,px+xx]=(*c,255)
        big=Image.fromarray(a).resize((bw*2,bh*2),Image.NEAREST)
        cv=Image.new('RGBA',(N,N)); cv.alpha_composite(big,(ox,oy)); frames.append(cv)
    hot=(ox+tx*2+1,oy+ty*2+1)
    return frames,hot
if __name__=='__main__':
    fr,hot=text_cursor_frames(); print('hotspot',hot)
    for i,f in enumerate(fr): f.save(f'cur/text_f{i}.png')
    z=4; strip=Image.new('RGBA',(128*z*4+30,128*z),(236,236,238,255))
    for i,f in enumerate(fr): strip.alpha_composite(f.resize((128*z,128*z),Image.NEAREST),(i*(128*z+10),0))
    strip.save('cur/text_frames.png')
    bg=[Image.new('RGBA',(256,256),(236,236,238,255)) for _ in fr]
    for b,f in zip(bg,fr): b.alpha_composite(f.resize((256,256),Image.NEAREST))
    bg[0].convert('RGB').save('cur/text_preview.gif',save_all=True,append_images=[b.convert('RGB') for b in bg[1:]],duration=[300,300,300,450],loop=0)
