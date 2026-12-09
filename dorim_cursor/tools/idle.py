# Idle (Normal) animation: blink + moonflowers blooming beside her
import sys, math, numpy as np
sys.path.insert(0,'tools')
from PIL import Image
from scipy import ndimage as ndi
exec(open('tools/design4.py',encoding='utf-8').read().split("if __name__")[0])
import wings
# --- moonflower stamp (white-toned, her palette) ---
FWHITE=(252,248,247); FSH=(236,226,228); FRIB=(212,194,206); FTHR1=(248,226,220); FTHR2=(232,196,198)
def moonflower(d,rot=0.0):
    r=d/2-0.5; c=(d-1)/2; img=np.zeros((d,d,4),np.uint8)
    ys,xs=np.mgrid[0:d,0:d]; dx,dy=xs-c,ys-c; rho=np.hypot(dx,dy); th=np.arctan2(dy,dx)-rot-math.pi/2
    R=r*(0.95+0.05*np.cos(5*th)); inside=rho<=R+0.25
    img[inside]=(*FWHITE,255)
    img[inside&(np.cos(th-0.9)<-0.2)&(rho>r*0.55)]=(*FSH,255)
    ang=th%(2*math.pi/5); ang=np.minimum(ang,2*math.pi/5-ang)
    if d>=9: img[inside&(ang*rho<0.5)&(rho>r*0.3)&(rho<R-0.8)]=(*FRIB,255)
    thr=rho<r*0.40*(0.72+0.28*np.cos(5*th)); img[thr&inside]=(*FTHR1,255); img[(rho<max(r*0.16,0.6))&inside]=(*FTHR2,255)
    img[om(inside)]=(*OUT,255)
    return Image.fromarray(img)
def bud(stage):
    # closed trumpet bud (white with plum outline), stage 0..1 small->tall
    rows=[[".o.","owo","owo",".o."],[".o.","owo","owo","owo",".o."],["..o..",".owo.","owwwo","owwwo",".owo.","..o.."]][stage]
    a=np.zeros((len(rows),len(rows[0]),4),np.uint8)
    for y,r in enumerate(rows):
        for x,ch in enumerate(r):
            if ch=='o': a[y,x]=(*OUT,255)
            elif ch=='w': a[y,x]=(*FWHITE,255)
    return Image.fromarray(a)
# bloom life per spot: vine grows (4 frames) -> bud -> bloom -> close
SEQ=['b0','b1','b2',7,9,11,13,15,17,17,17,17,17,15,13,11,9,'b2','b1','b0']
VG=4
import bubble as BB
VINE=BB.Col['v']; LEAF_DARK=BB.Col['g']
def stamp_img(rows,flip=False):
    a=np.zeros((len(rows),len(rows[0]),4),np.uint8)
    for y,r in enumerate(rows):
        r=r[::-1] if flip else r
        for x,ch in enumerate(r):
            if ch!='.': a[y,x]=(*BB.Col[ch],255)
    return Image.fromarray(a)
HEART=stamp_img(BB.Heart); HEARTS=stamp_img(BB.HeartS); HEART_F=stamp_img(BB.Heart,True); HEARTS_F=stamp_img(BB.HeartS,True)
# (flower x, flower y, rot, vine start, control point)
SPOTS=[(26,104,0.2,(46,112),(34,116)),(132,120,0.9,(112,128),(126,132)),(46,150,1.6,(64,142),(50,140))]
OFFS=[0,8,16]
def bez(p0,p1,p2,n=60):
    return [(round((1-t)**2*p0[0]+2*(1-t)*t*p1[0]+t*t*p2[0]),round((1-t)**2*p0[1]+2*(1-t)*t*p1[1]+t*t*p2[1])) for t in np.linspace(0,1,n)]
def spot_layer(i,k):
    fx,fy,rot,v0,vc=SPOTS[i]
    life=VG+len(SEQ)
    if k>=life: return None
    c=Image.new('RGBA',(N,N)); a=np.zeros((N,N,4),np.uint8)
    g=min(1.0,(k+1)/VG)
    pts=bez(v0,vc,(fx,fy)); m=max(2,int(len(pts)*g))
    for x,y in pts[:m]:
        if 0<=x<N and 0<=y<N: a[y,x]=(*VINE,255)
    c.alpha_composite(Image.fromarray(a))
    side=1 if fx<N//2 else -1
    for frac,big in ((0.35,True),(0.7,False)):
        if g>=frac+0.1:
            x,y=pts[int(len(pts)*frac)]
            st=(HEART if side==1 else HEART_F) if big else (HEARTS if side==1 else HEARTS_F)
            c.alpha_composite(st,(x+(1 if side==1 else -st.width),y-st.height//2))
    j=k-VG
    if j>=0:
        s_=SEQ[j]; st=bud(int(s_[1])) if isinstance(s_,str) else moonflower(s_,rot)
        c.alpha_composite(st,(fx-st.width//2,fy-st.height//2))
    return c
def flowers_layer(t,NF=36):
    c=Image.new('RGBA',(N,N))
    for i,off in enumerate(OFFS):
        L=spot_layer(i,(t-off)%NF)
        if L: c.alpha_composite(L)
    return c
# --- blink: close both eyes on the body sprite ---
b=np.array(Image.open('px/body104_full.png')).astype(int)
eyeM=np.array(Image.open('px/body104_eyes.png'))[...,3]>0
browM=np.array(Image.open('px/body104_lids.png'))[...,3]>0
def closed_body(half=False):
    a=b.copy(); c=a[...,:3]; op=a[...,3]>0
    hole=ndi.binary_dilation(eyeM,iterations=1)&op&~browM
    skin=op&~hole&~browM&(c[...,0]>=225)&(c[...,1]>=195)
    _,(iy,ix)=ndi.distance_transform_edt(~skin,return_indices=True)
    lab,n=ndi.label(eyeM)
    if half:   # keep lower half of the eye open
        for sl in ndi.find_objects(lab):
            y0,y1=sl[0].start,sl[0].stop; top=hole.copy(); top[(y0+y1)//2:]=False; top[:,:sl[1].start]=False; top[:,sl[1].stop:]=False
            a[top]=a[iy[top],ix[top]]
        lidc=(128,78,100)
        for sl in ndi.find_objects(lab):
            y=(sl[0].start+sl[0].stop)//2; 
            for x in range(sl[1].start,sl[1].stop): a[y,x,:3]=lidc
        return a
    a[hole]=a[iy[hole],ix[hole]]
    lidc=(128,78,100)
    for sl in ndi.find_objects(lab):
        y0,y1=sl[0].start,sl[0].stop; x0,x1=sl[1].start,sl[1].stop
        yl=y0+int((y1-y0)*0.62)
        for x in range(x0,x1):
            t=(x-x0)/max(1,x1-1-x0); dy=0 if 0.2<t<0.8 else -1      # gentle ‿ curve
            a[yl+dy,x,:3]=lidc; a[yl+dy,x,3]=255
        a[yl,x1,:3]=lidc; a[yl,x1,3]=255   # outer lash
    return a
def bodyw(arr,ang=None):
    pad=np.zeros((N,N,4),np.uint8); pad[BY:BY+arr.shape[0],BX:BX+arr.shape[1]]=arr
    return Image.fromarray(wings.compose(pad,WK,(BX+arr.shape[1]//2-1,BY+int(arr.shape[0]*ROOTF)),WANG if ang is None else ang))
OPEN=BODYW; HALF=bodyw(closed_body(True).astype(np.uint8)); SHUT=bodyw(closed_body().astype(np.uint8))
NF=36; BLINK={}   # blink removed per user
FLAP_ANG=[25,31,36,31,25,19,15,19]          # gentle flutter, 8 frames x 120ms
_b=b.astype(np.uint8); FLAP=[bodyw(_b,a) for a in FLAP_ANG]
def base_at(t): return FLAP[t%len(FLAP)]
def idle_frame(f):
    c=flowers_layer(f,NF)
    c.alpha_composite(base_at(f))
    return c
IDLE=[idle_frame(f) for f in range(NF)]
