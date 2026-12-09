# Secondary motion: wing flap drives a 1px body bob and lagging twin-tail sway.
import sys, math; sys.path.insert(0,'tools')
exec(open('tools/idle.py',encoding='utf-8').read())
P=8                                            # flap period (frames @120ms)
FLAP_ANG=[25,31,36,31,25,19,15,19]
BOB=[0,0,0,-1,-1,-1,-1,0]                      # downstroke lifts her
TAILS=[(0,17,52,86,-1),(68,W_ if (W_:=b.shape[1]) else 0,55,89,1)]   # (x0,x1,y0,y1,outward dir)
def sway(t):                                   # tails lag the bob by ~2 frames
    return 1.6*math.sin(2*math.pi*(t-2)/P)
def bend(arr,t):
    a=arr.copy(); s=sway(t)
    for x0,x1,y0,y1,d in TAILS:
        for y in range(y0,y1):
            k=round(s*((y-y0)/(y1-y0))**1.5)*d   # tips move most
            if k==0: continue
            row=arr[y].copy()
            for x in range(x0,x1):
                src=x-k
                if d<0: src=min(src,arr.shape[1]-1)
                a[y,x]=row[src] if 0<=src<arr.shape[1] else 0
    return a
def phys_body(t):
    t%=P; arr=bend(b.astype(np.uint8),t)
    im=bodyw(arr,FLAP_ANG[t]); 
    if BOB[t]:
        c=Image.new('RGBA',(N,N)); c.alpha_composite(im,(0,BOB[t])); return c
    return im
PHYS=[phys_body(t) for t in range(P)]
def base_at(t): return PHYS[t%P]
NFR={'一般選取 Normal':40,'文字選取 Text':24}
def role_frames(n):
    nf=NFR.get(n,P); raw,ra=RAW[n]; out=[]
    for t in range(nf):
        base=base_at(t)
        if n=='一般選取 Normal':
            c=flowers_layer(t,nf); c.alpha_composite(base); out.append(c); continue
        if ra and n=='文字選取 Text': layer=ra[(t//3)%len(ra)]
        elif ra: layer=ra[t%len(ra)]
        else: layer=raw
        out.append(finish(n,layer,base))
    return out
