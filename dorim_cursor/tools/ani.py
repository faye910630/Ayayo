import struct, numpy as np, os
def cur_bytes(im,hx,hy):
    a=np.array(im.convert('RGBA')); h,w=a.shape[:2]
    bgra=a[::-1][...,[2,1,0,3]].tobytes()
    rowb=((w+31)//32)*4; mask=bytearray()
    for y in range(h-1,-1,-1):
        bits=np.packbits(a[y,:,3]==0); mask+=bits.tobytes()+b'\0'*(rowb-len(bits))
    bih=struct.pack('<IiiHHIIiiII',40,w,h*2,1,32,0,len(bgra)+len(mask),0,0,0,0)
    img=bih+bgra+bytes(mask)
    return struct.pack('<HHH',0,2,1)+struct.pack('<BBBBHHII',w&255,h&255,0,0,hx,hy,len(img),22)+img
def chunk(tag,data):
    d=tag+struct.pack('<I',len(data))+data
    return d+(b'\0' if len(data)%2 else b'')
def write_ani(path,frames,hot,jiffies,title='',artist=''):
    hx,hy=hot
    icons=b''.join(chunk(b'icon',cur_bytes(f,hx,hy)) for f in frames)
    anih=struct.pack('<9I',36,len(frames),len(frames),0,0,0,0,jiffies,1)
    info=b''
    if title: info+=chunk(b'INAM',title.encode('utf-8')+b'\0')
    if artist: info+=chunk(b'IART',artist.encode('utf-8')+b'\0')
    body=b'ACON'+(chunk(b'LIST',b'INFO'+info) if info else b'')+chunk(b'anih',anih)+chunk(b'LIST',b'fram'+icons)
    open(path,'wb').write(b'RIFF'+struct.pack('<I',len(body))+body)
