import sys; sys.path.insert(0,'tools')
exec(open('tools/physics.py',encoding='utf-8').read())
import ani, os
b_=np.array(Image.open('px/body104_full.png'))[...,3]>0; ys_,xs_=np.nonzero(b_)
CENTER=(BX+(xs_.min()+xs_.max())//2, BY+(ys_.min()+ys_.max())//2)   # click point = her centre
print('center',CENTER)
FILES=['Normal','Help','Working','Busy','Precision','Text','Handwriting','Unavailable','Vertical','Horizontal','Diagonal1','Diagonal2','Move','Alternate','Link','Location','Person']
for i,n in enumerate(icons):
    fr=role_frames(n); hx,hy=CENTER
    p=f'ani/{i+1:02d}_{n.split()[0]}.ani'
    ani.write_ani(p,fr,(hx,hy),7,f'Dorim {FILES[i]}')
    print(p,len(fr),(hx,hy),os.path.getsize(p))
