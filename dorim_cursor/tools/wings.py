import numpy as np
from PIL import Image
from skimage.morphology import skeletonize
SRC='D:/CODE/dream-god-desktop-pet/unity/DreamGodGames/Assets/Resources/Pet/wing.png'
SRC_VEIN=(232,236,255)
# recoloured to this artwork's palette (warm white / pink-lavender / plum)
FILL=(252,246,246,150); VEIN=(232,214,222,200); EDGE=(176,128,150,235)
def om(a):
    p=np.pad(a,1); return a&~(p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:])
def scaled_wing(k,angle=0.0):
    w=np.array(Image.open(SRC).convert('RGBA')).astype(np.float32)
    H,W=w.shape[:2]; nw,nh=round(W*k),round(H*k); P=nw          # pad for rotation
    rr=round(22*k)
    def up(m):
        im=Image.fromarray((m*255).astype(np.uint8)).resize((nw,nh),Image.BILINEAR)
        cv=Image.new('L',(nw+2*P,nh+2*P)); cv.paste(im,(P,P))
        cv=cv.rotate(angle,resample=Image.BILINEAR,center=(P,P+rr))   # rotate about the root
        return np.array(cv)/255.0
    shape=up((w[...,3]>0).astype(np.float32))>0.5
    vein=np.all(np.abs(w[...,:3]-SRC_VEIN)<6,-1)&(w[...,3]>0)
    v=skeletonize(up(vein.astype(np.float32))>0.35)&shape&~om(shape)
    out=np.zeros(shape.shape+(4,),np.uint8); out[shape]=FILL; out[v]=VEIN; out[om(shape)]=EDGE
    return out,(P,P+rr)          # root pixel inside the padded image
def compose(body,k=1.6,root=None,angle=0.0,facing=-1,near_k=0.6,near_a=0.85):
    """3/4 view like the pet's fl/fr pose: the wing on the side she faces is foreshortened."""
    wing,(rx,ry)=scaled_wing(k,angle); H,W=body.shape[:2]; cx,cy=root
    out=np.zeros_like(body)
    for side in (1,-1):
        img=wing if side==1 else wing[:,::-1]
        r_x=rx if side==1 else img.shape[1]-1-rx
        if side==facing:                      # squash horizontally about the root column
            hh,ww=img.shape[:2]; nw=max(1,round(ww*near_k))
            sq=np.array(Image.fromarray(img).resize((nw,hh),Image.NEAREST))
            m=sq[...,3]>0; sq[...,3]=np.where(m,(sq[...,3]*near_a).astype(np.uint8),0)
            # retrace the outline so it stays 1px after squashing
            sq[om(m)]=(*EDGE[:3],int(EDGE[3]*near_a))
            img=sq; r_x=round(r_x*near_k)
        x0=cx+side*2-r_x; y0=cy-ry
        ys,xs=np.nonzero(img[...,3]); Y=ys+y0; X=xs+x0
        ok=(Y>=0)&(Y<H)&(X>=0)&(X<W); out[Y[ok],X[ok]]=img[ys[ok],xs[ok]]
    m=body[...,3]>0; out[m]=body[m]
    return out
