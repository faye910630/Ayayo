"""火焰魔王床（點陣）：bed.png（床架、床墊、枕頭）、bed_blanket.png（被子，蓋在她身上）、bed_fire0..3.png（火焰動畫）。
全部 160×84，放在房間畫布左上 (106, 112)，床腳落在 y=196。"""
import sys, random
from PIL import Image
OUT = sys.argv[1]
W, H = 160, 84
K = (18, 6, 10, 255)
OB = (38, 14, 24, 255); OB2 = (62, 24, 38, 255); OB3 = (96, 42, 58, 255)
GD = (230, 168, 80, 255); GD2 = (150, 92, 40, 255)
R1 = (176, 28, 40, 255); R2 = (118, 14, 28, 255); R3 = (226, 74, 70, 255)
P1 = (96, 46, 120, 255); P2 = (146, 86, 176, 255); P3 = (58, 24, 78, 255)
MW = (226, 196, 196, 255); MW2 = (170, 132, 144, 255)
F = [(255, 248, 200, 255), (255, 214, 96, 255), (255, 146, 40, 255), (224, 64, 22, 255), (136, 22, 22, 255)]
MT = 44          # 床墊頂（區域座標）

def new(): return Image.new("RGBA", (W, H), (0, 0, 0, 0))
def px(im, x, y, c):
    if 0 <= x < W and 0 <= y < H: im.putpixel((x, y), c)
def rect(im, x0, y0, x1, y1, c):
    for y in range(y0, y1):
        for x in range(x0, x1): px(im, x, y, c)
def outline(im):
    a = im.copy()
    for y in range(H):
        for x in range(W):
            if a.getpixel((x, y))[3]: continue
            for dx, dy in ((1,0),(-1,0),(0,1),(0,-1)):
                xx, yy = x+dx, y+dy
                if 0 <= xx < W and 0 <= yy < H and a.getpixel((xx, yy))[3] and a.getpixel((xx, yy)) != K:
                    im.putpixel((x, y), K); break

bed = new()
# 底座（龍鱗紋＋金線）與爪足
rect(bed, 6, 56, 154, 70, OB); rect(bed, 6, 56, 154, 58, OB3); rect(bed, 6, 68, 154, 70, OB2)
rect(bed, 6, 59, 154, 60, GD)
for i, x in enumerate(range(10, 152, 6)):
    y = 63 + (i % 2)
    px(bed, x, y, GD2); px(bed, x+1, y-1, GD2); px(bed, x+2, y, GD2)
for fx in (8, 142):
    rect(bed, fx, 70, fx+10, 79, OB2); rect(bed, fx+1, 70, fx+4, 79, OB3)
    for i in range(3): rect(bed, fx - 1 + i * 4, 79, fx + 2 + i * 4, 83, (232, 222, 210, 255))
# 床頭板（左）：哥德尖拱、紅寶石、兩支彎角
rect(bed, 0, 14, 18, 70, OB); rect(bed, 2, 16, 16, 68, OB2)
for i in range(9): rect(bed, i, 14 - i, 18 - i, 15 - i, OB)
rect(bed, 6, 22, 12, 50, P3); rect(bed, 7, 24, 11, 46, R2); rect(bed, 8, 26, 10, 30, R3)
rect(bed, 0, 14, 18, 15, GD)
for i in range(10):   # 左右彎角
    px(bed, max(0, 2 - i // 3), 12 - i, P1); px(bed, 15 + min(2, i // 3), 12 - i, P1)
    px(bed, 1 + max(0, 2 - i // 3), 12 - i, P2)
# 床尾板（右，較低）
rect(bed, 144, 30, 160, 70, OB); rect(bed, 146, 32, 158, 68, OB2)
for i in range(6): rect(bed, 144 + i, 30 - i, 160 - i, 31 - i, OB)
rect(bed, 149, 36, 155, 54, P3); rect(bed, 150, 38, 154, 52, R2); px(bed, 151, 40, R3)
rect(bed, 144, 30, 160, 31, GD)
# 床墊
rect(bed, 16, MT, 146, 56, MW2); rect(bed, 16, MT, 146, MT + 4, MW)
for x in range(20, 144, 10): px(bed, x, MT + 8, (150, 108, 120, 255))
outline(bed)
bed.save(f"{OUT}/bed.png")

# 紅枕頭（前層：她的頭枕在上面，頭的下緣藏在枕頭後面）
pil = new()
rect(pil, 17, MT - 6, 47, MT + 3, R1); rect(pil, 18, MT - 5, 46, MT - 3, R3); rect(pil, 17, MT + 2, 47, MT + 3, R2)
for x in range(20, 45, 6): px(pil, x, MT, R2)
for (x, y) in ((16, MT - 6), (47, MT - 6), (16, MT + 2), (47, MT + 2)): px(pil, x, y, GD)
outline(pil)
pil.save(f"{OUT}/bed_pillow.png")

# 鋪好的被子（醒著時）：平整地蓋在床墊上，龍鱗紋、金邊、流蘇
bl = new()
x0, x1 = 52, 146
for x in range(x0, x1):
    t = MT - 3
    for y in range(t, 60): px(bl, x, y, R1)
    px(bl, x, t, R3); px(bl, x, t + 1, R3)
for y in range(MT + 1, 58, 4):
    off = 3 if (y // 4) % 2 else 0
    for x in range(x0 + 4 + off, x1 - 2, 6):
        px(bl, x, y, R2); px(bl, x + 1, y + 1, R2); px(bl, x - 1, y + 1, R2)
rect(bl, x0 - 3, MT - 3, x0, 61, (236, 214, 196, 255)); rect(bl, x0 - 4, MT - 3, x0 - 3, 61, GD)   # 翻摺的被緣
rect(bl, x0, 58, x1, 60, GD)
for x in range(x0, x1, 5): px(bl, x, 61, GD2); px(bl, x, 62, GD2)
outline(bl)
bl.save(f"{OUT}/bed_blanket.png")

def flame(im, cx, base, h, w, seed):
    rnd = random.Random(seed)
    for y in range(h):
        k = y / h
        half = int(round(w * (1 - k) ** 0.75 * (0.85 + 0.3 * rnd.random())))
        sway = int(round((rnd.random() - 0.5) * 3 * k))
        for dx in range(-half, half + 1):
            d = abs(dx) / (half + 0.01)
            px(im, cx + dx + sway, base - y, F[min(4, int(d * 2.0 + k * 2.4))])
for f in range(4):
    im = new()
    flame(im, 9, 6, 6 + [0, 3, 1, 4][f], 3, 100 + f)          # 床頭尖頂（往上蓋到畫布外會被切，所以矮一點）
    flame(im, 2, 16, 10 + [2, 0, 3, 1][f], 3, 200 + f)        # 床頭左角
    flame(im, 16, 16, 10 + [0, 3, 1, 2][f], 3, 300 + f)       # 床頭右角
    flame(im, 152, 25, 12 + [3, 1, 0, 2][f], 5, 400 + f)      # 床尾
    for x in range(12, 150, 8):                                # 床底熔火
        flame(im, x + (f * 2) % 8, 76, 4 + ((x // 8 + f) % 4) * 2, 3, x * 7 + f)
    im.save(f"{OUT}/bed_fire{f}.png")
print("ok")
