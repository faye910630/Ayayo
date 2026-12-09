import numpy as np,sys
from PIL import Image
def L(i):
    a=np.array(Image.open(f'clip/layers/L{i}.png')).astype(np.float32)/255
    if a.shape[0]==3328: a=a[256:3256,256:3256]
    return a
OP={84:102,90:179,91:115,85:141,89:156,86:154}
def over(dst,src,op=1.0,mask=None):
    sa=src[...,3:4]*op
    if mask is not None: sa=sa*mask
    oa=sa+dst[...,3:4]*(1-sa)
    rgb=(src[...,:3]*sa+dst[...,:3]*dst[...,3:4]*(1-sa))/np.maximum(oa,1e-6)
    return np.concatenate([rgb,oa],-1)
def group(base,clips,canvas):
    b=L(base); g=np.zeros_like(b); g=over(g,b)
    for c in clips: g=over(g,L(c),OP.get(c,256)/256,None)
    g[...,3:4]=np.minimum(g[...,3:4],b[...,3:4])  # clip to base alpha
    return over(canvas,g)
def build(parts):
    cv=np.zeros((3000,3000,4),np.float32)
    for base,clips in parts: cv=group(base,clips,cv)
    return cv
def save(cv,p): Image.fromarray((cv*255+.5).astype(np.uint8)).save(p)
if __name__=='__main__':
    body=[(71,[]),(43,[84,88,90,91])]
    eyes=[(80,[78])]
    lids=[(75,[]),(42,[86,87])]
    save(build(body),'clip/body.png')
    save(build(eyes),'clip/eyes.png')
    save(build(lids),'clip/lids.png')
    save(build(body+eyes+lids+[(92,[])]),'clip/full.png')
