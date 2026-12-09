# Pixelize from the ORIGINAL flattened PNG (CanvasPreview); eyes/lids exported as aligned layers
import numpy as np,sys
from PIL import Image
from skimage.morphology import skeletonize
from scipy import ndimage as ndi
sys.path.insert(0,'tools')
from comp import build
MIX=0.5
X0,Y0,X1,Y1=250,215,1220,1370          # in 1500px preview coords
def u8(a): return (np.clip(a,0,1)*255+.5).astype(np.uint8)
def blk(a,H,W):
    s=a.shape[0]//H
    return a[:H*s,:W*s].reshape(H,s,W,s,*a.shape[2:]).swapaxes(1,2).reshape(H,W,s*s,*a.shape[2:])
def mode_q(rgb,mask,H,W,K):
    q=Image.fromarray(u8(rgb)).quantize(K,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE)
    pal=np.array(q.getpalette()[:K*3]).reshape(-1,3); idx=np.array(q); idx[~mask]=K
    b=blk(idx,H,W); cnt=np.stack([(b==k).sum(-1) for k in range(K+1)],-1)
    return pal[cnt[...,:K].argmax(-1)]/255, cnt[...,K]/b.shape[-1]
def wavg(rgb,m,H,W):
    a=blk(m[...,None].astype(np.float32),H,W); c=blk(rgb,H,W)
    return (c*a).sum(-2)/np.maximum(a.sum(-2),1e-6), a.mean(-2)[...,0]
def run(H,S=None):
    S=S or max(4,1150//H)
    W=round(H*(X1-X0)/(Y1-Y0))
    pv=Image.open('clip/preview.png').convert('RGBA').crop((X0,Y0,X1,Y1)).resize((W*S,H*S),Image.LANCZOS)
    pv=np.array(pv).astype(np.float32)/255
    def lay(parts):
        a=build(parts)[...,3]
        im=Image.fromarray(u8(a)).resize((1500,1500),Image.BOX).crop((X0,Y0,X1,Y1)).resize((W*S,H*S),Image.BILINEAR)
        return np.array(im).astype(np.float32)/255>0.5
    eyeM=lay([(80,[78])]); lidM=lay([(75,[]),(42,[86,87])])
    rgb=pv[...,:3]; A=pv[...,3]>0.5; lum=rgb.mean(-1)
    from scipy.ndimage import gaussian_filter
    bl=gaussian_filter(np.where(A,lum,1.0),S*1.5)
    lineM=A&((lum<0.55)|(lum<bl-0.16))
    # ---- body (whole original picture) ----
    fill,tr=mode_q(rgb,A,H,W,32)
    lc,lcov=wavg(rgb,lineM,H,W)
    am=blk(pv[...,3],H,W).mean(-1)
    sil=(am>0.5)|((lcov>0.06)&(am>0.12))     # transparent in the original stays transparent
    body=np.zeros((H,W,4),np.float32); body[...,:3]=fill; body[...,3]=sil
    def line(dst,m,t,within,mix=MIX,skel=True):
        c,cov=wavg(rgb,m,H,W); k=(skeletonize(cov>t) if skel else cov>t)&within
        dst[k,:3]=c[k]*mix+dst[k,:3]*(1-mix); return k
    lk=line(body,lineM&~eyeM&~lidM,0.04,sil)
    p=np.pad(sil,1); inner=p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:]
    chroma=rgb.max(-1)-rgb.min(-1)
    line(body,A&(chroma>0.22)&(lum<0.80)&~eyeM&~lidM,0.05,sil,mix=1.0,skel=False)
    e=sil&~inner&~lk; body[e,:3]=np.median(lc[lcov>0.3],0)*0.7+body[e,:3]*0.3
    # ---- eyes layer ----
    def edge_of(on):
        q=np.pad(on,1); inn=q[:-2,1:-1]&q[2:,1:-1]&q[1:-1,:-2]&q[1:-1,2:]
        return on&~inn
    def part(M,dark,mix):
        c,cov=wavg(rgb,M,H,W)                   # keep the original gradient
        on=(cov>0.4)&sil; L=np.zeros((H,W,4),np.float32); L[on,:3]=c[on]; L[on,3]=1
        dc,dcov=wavg(rgb,M&(lum<dark),H,W)
        ring=edge_of(on)|(skeletonize(dcov>0.15)&on)
        rc=np.where(dcov[...,None]>0.02,dc,np.median(dc[dcov>0.2],0))
        L[ring,:3]=rc[ring]*mix+L[ring,:3]*(1-mix)
        return L
    eyes=part(eyeM,0.66,1.0)
    for thr,cv in ((0.95,0.22),):
        hc=blk((eyeM&(lum>thr)).astype(np.float32),H,W).mean(-1)
        k=(hc>cv)&(eyes[...,3]>0)&~edge_of(eyes[...,3]>0); eyes[k,:3]=1
    lids=part(lidM,0.6,1.0)
    full=body.copy()
    for L in (eyes,lids):
        m=(L[...,3]>0)&sil; full[m]=L[m]
    return {k:Image.fromarray(u8(v),'RGBA') for k,v in dict(full=full,body=body,eyes=eyes,lids=lids).items()}
for H in (192,):
    r=run(H)
    for k,im in r.items(): im.save(f'px/H{H}_{k}.png')
    z=max(1,768//H); zz=r['full'].resize((r['full'].width*z,H*z),Image.NEAREST); zz.save(f'px/H{H}_zoom.png')
    ck=Image.new('RGBA',zz.size)
    for y in range(0,zz.height,16):
        for x in range(0,zz.width,16): ck.paste((200,200,200,255) if (x//16+y//16)%2 else (255,255,255,255),(x,y,x+16,y+16))
    ck.alpha_composite(zz); ck.save(f'px/H{H}_check.png')
