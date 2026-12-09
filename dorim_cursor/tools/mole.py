import numpy as np, sys
from PIL import Image
X0,Y0,X1,Y1=250,215,1220,1370
MOLES=[(746.5,821.5),(743.5,838.5)]; MC=(121,59,87)
def fix(path,H,out=None):
    im=np.array(Image.open(path)).astype(int); S=(Y1-Y0)/H
    cells=[(int((x-X0)/S),int((y-Y0)/S)) for x,y in MOLES]
    (xa,ya),(xb,yb)=cells
    if yb-ya<2: yb=ya+2
    xm=round((xa+xb)/2)
    # clear old mole marks nearby -> surrounding skin
    for y in range(ya-2,yb+3):
        for x in range(xm-2,xm+3):
            if im[y,x,3] and im[y,x,:3].mean()<170:
                nb=[im[yy,xx,:3] for yy in range(y-2,y+3) for xx in range(x-3,x+4) if im[yy,xx,3] and im[yy,xx,:3].mean()>=200]
                if nb: im[y,x,:3]=np.median(nb,0)
    for x,y in ((xa if abs(xa-xm)<=1 else xm,ya),(xb if abs(xb-xm)<=1 else xm,yb)): im[y,x,:3]=MC
    Image.fromarray(im.astype(np.uint8)).save(out or path); return (xa,ya),(xb,yb)
if __name__=='__main__':
    for k in ('full','body'): print(fix(f'px/body104_{k}.png',104))
    im=Image.open('px/body104_full.png'); c=im.crop((40,30,80,60)).resize((400,300),Image.NEAREST)
    bg=Image.new('RGBA',c.size,'white'); bg.alpha_composite(c); bg.save('px/mole_zoom.png')
