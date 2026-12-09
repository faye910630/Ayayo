import sys; sys.path.insert(0,'tools')
import pix4
for H in (112,120):
    r=pix4.run(H)
    for k,im in r.items(): im.save(f'px/body{H}_{k}.png')
    print(H,r['full'].size)
