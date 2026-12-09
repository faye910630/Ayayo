import numpy as np
from PIL import Image
from skimage.morphology import skeletonize
H=192; W=161; S=6
X0,Y0,X1,Y1=250,215,1220,1370
pv=np.array(Image.open('clip/preview.png').convert('RGBA').crop((X0,Y0,X1,Y1)).resize((W*S,H*S),Image.LANCZOS)).astype(np.float32)/255
blk=lambda a: a[:H*S,:W*S].reshape(H,S,W,S,*a.shape[2:]).swapaxes(1,2).reshape(H,W,S*S,*a.shape[2:])
rgb=pv[...,:3]; A=pv[...,3]; lum=rgb.mean(-1)
dark=(lum<0.5)&(A>0.5)
cnt=blk(dark).sum(-1); am=blk(A).mean(-1)
dc=(blk(rgb)*blk(dark)[...,None]).sum(-2)/np.maximum(cnt[...,None],1)
img=np.array(Image.open('px/keep_H192_full.png')).astype(np.float32)/255
ys,ye,xs,xe=163,192,52,108
reg=np.zeros((H,W),bool); reg[ys:ye,xs:xe]=True
sil=(am>0.45)|((cnt>=3)&(am>0.12))
# light fill for newly opaque cells: mean colour of opaque pixels
fc=(blk(rgb)*blk(A)[...,None]).sum(-2)/np.maximum(blk(A).sum(-1)[...,None],1e-6)
new=img.copy()
m=reg&sil&(img[...,3]==0); new[m,:3]=fc[m]; new[m,3]=1
m=reg&~sil; new[m]=0                       # gap between legs stays transparent
ln=skeletonize(reg&sil&(cnt>=3))
new[ln,:3]=dc[ln]*0.75+new[ln,:3]*0.25; new[ln,3]=1
# close outer contour in region
s=new[...,3]>0; p=np.pad(s,1); inner=p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:]
e=reg&s&~inner&~ln; med=np.median(dc[cnt>=6],0); new[e,:3]=med*0.7+new[e,:3]*0.3
Image.fromarray((new*255+.5).astype(np.uint8)).save('px/H192_fixed.png')
x0,y0,x1,y1=55,160,105,192
px=Image.open('px/H192_fixed.png').crop((x0,y0,x1,y1)); z=12; px=px.resize((px.width*z,px.height*z),Image.NEAREST)
SS=1155/192; ref=Image.open('clip/preview.png').crop((int(250+x0*SS),int(215+y0*SS),int(250+x1*SS),int(215+y1*SS))).resize(px.size,Image.LANCZOS)
sh=Image.new('RGBA',(px.width*2+10,px.height),'white'); sh.alpha_composite(px,(0,0)); sh.alpha_composite(ref,(px.width+10,0)); sh.save('px/feet_cmp.png')
