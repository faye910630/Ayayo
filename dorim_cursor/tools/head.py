import sys; sys.path.insert(0,'tools')
import pix4
from PIL import Image
# head + hat + upper hair (preview coords)
pix4.X0,pix4.Y0,pix4.X1,pix4.Y1=270,215,1190,885
for H in (72,80):
    r=pix4.run(H)
    for k,im in r.items(): im.save(f'px/head{H}_{k}.png')
    print(H,r['full'].size)
