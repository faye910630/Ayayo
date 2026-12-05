import sys
from pathlib import Path
from PIL import Image
D = Path(sys.argv[1]); out = sys.argv[2]
views = ["front","right45","right","back","left","left45"]
def L(v, n):
    p = D / v / f"{n}.png"
    return Image.open(p) if p.exists() else None
def compose(v, body="body_idle", iris="iris_11", closed=False, hx=0, hy=0):
    c = Image.new("RGBA", (120, 120), (0,0,0,0))
    def put(im, dx=0, dy=0):
        if im: c.alpha_composite(im, (0,0)) if dx==dy==0 else c.alpha_composite(im.transform(im.size, Image.AFFINE, (1,0,-dx,0,1,-dy)))
    put(L(v,"head_outline"),hx,hy); put(L(v,body))
    put(L(v,"head"),hx,hy)
    if closed and L(v,"closed"): put(L(v,"closed"),hx,hy)
    else: put(L(v,iris),hx,hy); put(L(v,"lids"),hx,hy)
    put(L(v,"hair"),hx,hy)
    return c
rows = [[compose(v) for v in views],
        [compose("right", f"body_walk{i}") for i in range(4)] + [compose("front", closed=True), compose("front", iris="iris_00", hx=-1, hy=-1)],
        [compose("right", f"body_climb{i}") for i in range(4)] + [compose("front", iris="iris_22", hx=1, hy=1), compose("left", "body_walk0")]]
S = 3; bg = (205, 214, 228, 255)
sheet = Image.new("RGBA", (6*120*S + 7*8, 3*120*S + 4*8), bg)
for r, row in enumerate(rows):
    for i, im in enumerate(row):
        sheet.alpha_composite(im.resize((120*S, 120*S), Image.NEAREST), (8 + i*(120*S+8), 8 + r*(120*S+8)))
sheet.save(out)
