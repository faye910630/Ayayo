import sys; sys.path.insert(0,'tools')
exec(open('tools/physics.py',encoding='utf-8').read())
from PIL import ImageDraw, ImageFont
BG=(246,244,248)
Z=2
T=120
seq={n:(role_frames(n),T) for n in icons}
def flat(im,z=Z):
    b=Image.new('RGBA',(N*z,N*z),(*BG,255)); b.alpha_composite(im.resize((N*z,N*z),Image.NEAREST)); return b.convert('RGB')
names=list(icons)
for i,n in enumerate(names):
    fr,d=seq[n]; fl=[flat(f) for f in fr]
    fn=f'gif/{i+1:02d}_{n.split()[0]}.gif'
    fl[0].save(fn,save_all=True,append_images=fl[1:],duration=d,loop=0) if len(fl)>1 else fl[0].save(fn)
# overview sheet animated
f=ImageFont.truetype('C:/Windows/Fonts/msjh.ttc',16); ft=ImageFont.truetype('C:/Windows/Fonts/msjhbd.ttc',26)
cols=6; cw=N*Z+16; ch=N*Z+34; top=50
W=cols*cw+16; H=top+((len(names)+cols-1)//cols)*ch+10
total=120
frames=[]
for t in range(total):
    sh=Image.new('RGB',(W,H),(236,232,240)); d=ImageDraw.Draw(sh)
    d.text((W//2,12),'朵莉姆鼠標・全部效果',font=ft,fill=(110,66,88),anchor='ma')
    for i,n in enumerate(names):
        fr,dur=seq[n]; k=int(t*T/dur)%len(fr)
        x=16+(i%cols)*cw; y=top+(i//cols)*ch
        d.rounded_rectangle((x-4,y-4,x+N*Z+4,y+N*Z+28),8,fill=(*BG,),outline=(214,198,210))
        sh.paste(flat(fr[k]),(x,y)); d.text((x+N*Z//2,y+N*Z+4),n.split()[0],font=f,fill=(110,66,88),anchor='ma')
    frames.append(sh)
frames[0].save('gif/00_全部效果.gif',save_all=True,append_images=frames[1:],duration=T,loop=0)
print('ok',len(names))
