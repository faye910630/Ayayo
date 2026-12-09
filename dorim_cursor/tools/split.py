from PIL import Image; import numpy as np
from scipy import ndimage as ndi
full=np.array(Image.open('px/H192_fixed.png')).astype(int)
eyeA=np.array(Image.open('px/H192_eyes.png'))[...,3]>0
browA=np.array(Image.open('px/H192_lids.png'))[...,3]>0
op=full[...,3]>0
ring=ndi.binary_dilation(eyeA|browA,iterations=4)&~(eyeA|browA)&op
# skin reference: cells near eyes that are light & warm
c=full[...,:3]
def notskin(px):
    r,g,b=px[...,0],px[...,1],px[...,2]
    return ~((r>=225)&(r-b>=4)&(g>=195))
cand=op&notskin(c)
brows=ndi.binary_dilation(browA,iterations=2)&cand
brows=ndi.binary_propagation(browA&cand,mask=brows)|(browA&~eyeA)
eyes=ndi.binary_dilation(eyeA,iterations=2)&cand&~brows
eyes=ndi.binary_propagation(eyeA&cand&~brows,mask=eyes)|(eyeA&~brows)
def layer(m): L=np.zeros_like(full); L[m]=full[m]; return L.astype(np.uint8)
hole=eyes|brows
body=full.copy()
src=op&~hole&~notskin(c)
_,(iy,ix)=ndi.distance_transform_edt(~src,return_indices=True)
body[hole]=full[iy[hole],ix[hole]]; body[hole,3]=255
out=dict(full=full.astype(np.uint8),body=body.astype(np.uint8),eyes=layer(eyes),brows=layer(brows))
for k,v in out.items(): Image.fromarray(v).save(f'px/split_{k}.png')
# check recombination equals approved image
rec=out['body'].copy()
for k in ('eyes','brows'):
    m=out[k][...,3]>0; rec[m]=out[k][m]
print('recombine identical:',(rec==out['full']).all())
r=[Image.fromarray(out[k]) for k in ('full','body','eyes','brows')]
# face close-up of each
x0,y0,x1,y1=22,68,112,112; z=6
sh=Image.new('RGBA',((x1-x0)*z*2+10,(y1-y0)*z*2+10),'white')
for i,im in enumerate(r):
    cc=im.crop((x0,y0,x1,y1)).resize(((x1-x0)*z,(y1-y0)*z),Image.NEAREST)
    sh.alpha_composite(cc,((i%2)*((x1-x0)*z+10),(i//2)*((y1-y0)*z+10)))
sh.save('px/split_face.png')
