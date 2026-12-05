"""睡臉圖層 front/sleepface.png：以 closed.png 的膚色補丁為底，重畫成安穩的閉眼弧線＋小嘴（躺在床上時用）。"""
import sys
from PIL import Image
D = sys.argv[1]
c = Image.open(f"{D}/closed.png").convert("RGBA")
W, H = c.size
px = [c.getpixel((x, y)) for y in range(H) for x in range(W) if c.getpixel((x, y))[3] > 0]
skin = max(px, key=lambda p: sum(p[:3]))
skin2 = sorted(px, key=lambda p: -sum(p[:3]))[len(px) // 4]
out = Image.new("RGBA", (W, H))
for y in range(H):
    for x in range(W):
        if c.getpixel((x, y))[3] > 0: out.putpixel((x, y), skin)
LASH = (52, 26, 34, 255); LASH2 = (110, 70, 80, 255); MOUTH = (176, 96, 110, 255)
def eye(cx, cy, flip):
    pts = [(-3, 0), (-2, 1), (-1, 1), (0, 1), (1, 1), (2, 1), (3, 0)]
    for dx, dy in pts: out.putpixel((cx + dx, cy + dy), LASH)
    ox = 4 if not flip else -4                       # 外眼角的小睫毛
    out.putpixel((cx + ox, cy - 1), LASH2)
    for dx in (-1, 0, 1): out.putpixel((cx + dx, cy + 2), skin2)   # 弧線下淡淡的陰影
eye(52, 40, True)
eye(67, 40, False)
for x in (59, 60): out.putpixel((x, 47), MOUTH)
out.putpixel((58, 46), MOUTH); out.putpixel((61, 46), MOUTH)
out.save(f"{D}/sleepface.png")
print("skin", skin)
