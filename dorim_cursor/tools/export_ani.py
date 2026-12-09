import sys; sys.path.insert(0,'tools')
exec(open('tools/physics.py',encoding='utf-8').read())
import ani, os
FILES=['Normal','Help','Working','Busy','Precision','Text','Handwriting','Unavailable','Vertical','Horizontal','Diagonal1','Diagonal2','Move','Alternate','Link','Location','Person']
for i,n in enumerate(icons):
    fr=role_frames(n); hx,hy=hot[n]
    p=f'ani/{i+1:02d}_{n.split()[0]}.ani'
    ani.write_ani(p,fr,(hx,hy),7,f'Dorim {FILES[i]}')
    print(p,len(fr),(hx,hy),os.path.getsize(p))
