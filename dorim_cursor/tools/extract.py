import sys
import sqlite3,struct,zlib,sys,numpy as np
sys.stdout.reconfigure(encoding='utf-8')
from PIL import Image
clip,dbp,out=sys.argv[1:4]
d=open(clip,'rb').read()
exta={}
pos=24
while pos<len(d):
    t=d[pos:pos+8]; ln=struct.unpack('>Q',d[pos+8:pos+16])[0]
    if t==b'CHNKExta':
        b=d[pos+16:pos+16+ln]; nl=struct.unpack('>Q',b[:8])[0]
        exta[b[8:8+nl]]=b[8+nl+8:]
    pos+=16+ln
BEGIN='BlockDataBeginChunk'.encode('utf-16-be')
def blocks(b):
    res={}; i=0
    while True:
        j=b.find(BEGIN,i)
        if j<0: break
        k=j+len(BEGIN)
        idx,unc,w,h,ne=struct.unpack('>5I',b[k:k+20]); k+=20
        if ne:
            L=struct.unpack('>I',b[k:k+4])[0]; k+=8
            res[idx]=(unc,zlib.decompress(b[k:k+L-4]))
        i=k
    return res
c=sqlite3.connect(dbp); c.text_factory=bytes
W=H=3000; T=12
info=[]
for mid,name,typ,vis,op,folder,rm,ox,oy,clipf,nxt,child in c.execute('select MainId,LayerName,LayerType,LayerVisibility,LayerOpacity,LayerFolder,LayerRenderMipmap,LayerOffsetX,LayerOffsetY,LayerClip,LayerNextIndex,LayerFirstChildIndex from Layer'):
    name=name.decode('utf-8') if isinstance(name,bytes) else name
    info.append((mid,name,typ,vis,op,folder,clipf,nxt,child))
    if not rm or folder: continue
    base=c.execute('select BaseMipmapInfo from Mipmap where MainId=?',(rm,)).fetchone()[0]
    off=c.execute('select Offscreen from MipmapInfo where MainId=?',(base,)).fetchone()[0]
    ext,attr=c.execute('select BlockData,Attribute from Offscreen where MainId=?',(off,)).fetchone()
    q=attr.find('Parameter'.encode('utf-16-be'))+18
    W,H,TX,TY=struct.unpack('>4I',attr[q:q+16])
    if ext not in exta: print(mid,name,"no data"); continue
    bl=blocks(exta[ext])
    img=np.zeros((TY*256,TX*256,4),np.uint8)
    kinds=set()
    for idx,(unc,raw) in bl.items():
        ty,tx=divmod(idx,TX); kinds.add(unc)
        if unc==0x50000:
            a=np.frombuffer(raw[:65536],np.uint8).reshape(256,256)
            bgra=np.frombuffer(raw[65536:],np.uint8).reshape(256,256,4)
            tile=np.dstack([bgra[...,2],bgra[...,1],bgra[...,0],a])
        else:
            g=np.frombuffer(raw[:65536],np.uint8).reshape(256,256)
            tile=np.dstack([g,g,g,np.full_like(g,255)])
        img[ty*256:ty*256+256,tx*256:tx*256+256]=tile
    Image.fromarray(img[:H,:W]).save(f'{out}/L{mid}.png'); print(' size',W,H,'off',ox,oy)
    print(mid,name,'type',typ,'vis',vis,'op',op,'clip',clipf,'blocks',len(bl),kinds)
print('---tree')
for r in info: print(r)
