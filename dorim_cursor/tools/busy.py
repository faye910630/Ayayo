import sys, math, numpy as np
sys.argv=['x']
exec(open('tools/design.py',encoding='utf-8').read().split('icons={}')[0])
from scipy.ndimage import binary_dilation
CX,CY,R=64,24,17
NF=12
def busy_frame(k):
    c=canvas(); paste(c,head,9,46)
    ys,xs=np.mgrid[0:N,0:N]; dx,dy=xs-CX,ys-CY; rho=np.hypot(dx,dy)
    ring=(rho>R-1.6)&(rho<R+1.6)
    th=(np.arctan2(dy,dx)+math.pi/2)%(2*math.pi)          # 0 at top, clockwise
    lead=2*math.pi*k/NF
    rel=(lead-th)%(2*math.pi)
    arc=ring&(rel<2*math.pi*0.33)
    im=np.zeros((N,N,4),np.uint8)
    edge=binary_dilation(ring,iterations=1)&~ring
    im[edge]=(*WHITE,255); im[ring]=(*SH2,255); im[arc]=(*OUT,255)
    # fade tail of arc
    tail=arc&(rel>2*math.pi*0.2); im[tail]=(150,104,124,255)
    c.alpha_composite(Image.fromarray(im))
    fx=CX+R*math.sin(lead); fy=CY-R*math.cos(lead)
    paste(c,moonflower(11,lead),round(fx-5),round(fy-5))
    return c
frames=[busy_frame(k) for k in range(NF)]
for i,f in enumerate(frames): f.save(f'cur/busy_f{i:02d}.png')
bg=[]
for f in frames:
    b=Image.new('RGBA',(384,384),(236,236,238,255)); b.alpha_composite(f.resize((384,384),Image.NEAREST)); bg.append(b.convert('RGB'))
bg[0].save('cur/busy_preview.gif',save_all=True,append_images=bg[1:],duration=80,loop=0)
