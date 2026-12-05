# 長槍：直接把 Faye 的參考圖點陣化（去掉藍色背景、藍色光邊改成黃光）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage
SRC, OUT = sys.argv[1], Path(sys.argv[2]); OUT.mkdir(parents=True, exist_ok=True)
LEN = 112                         # 水平時的槍長（點陣格）
im = np.array(Image.open(SRC).convert("RGBA")).astype(int)
r, g, b = im[..., 0], im[..., 1], im[..., 2]
# 背景是平滑的藍色漸層：用大範圍中值濾波估背景，跟背景差很多的才是槍（細槍身也抓得到）
est = np.stack([ndimage.median_filter(im[..., k].astype(float), size=13) for k in range(3)], -1)
diff = np.abs(im[..., :3] - est).sum(-1)
fg = (diff > 55) | ((r > b) & (diff > 25))
bg = ~fg
lab, n = ndimage.label(fg)
sizes = ndimage.sum(fg, lab, range(1, n + 1))
# 去掉四角圓角框的碎塊，其餘保留（槍身很細，可能斷成好幾段）
keep = np.zeros_like(fg)
for i in range(1, n + 1):
    ys_, xs_ = np.where(lab == i)
    corner = any(((xs_ < 14) | (xs_ > 113)) & ((ys_ < 14) | (ys_ > 113))) and len(xs_) < 60
    if sizes[i - 1] >= 2 and not corner: keep |= lab == i
a = im.copy(); a[..., 3] = np.where(keep, 255, 0)
# 偏藍的邊（原圖的藍光）改成黃光
# 原圖背景滲進來的藍色邊：改成銀色（去飽和），光暈另外加黃色
blue = keep & (b > r + 25)
lum = (0.3 * r + 0.59 * g + 0.11 * b)
for k in range(3): a[..., k] = np.where(blue, np.clip(lum * 1.05 + 10, 0, 255), a[..., k])
ys, xs = np.where(keep)
# 槍尖（左上）到槍尾（右下）
tip = np.array([xs[np.argmin(xs + ys)], ys[np.argmin(xs + ys)]], float)
butt = np.array([xs[np.argmax(xs + ys)], ys[np.argmax(xs + ys)]], float)
d = tip - butt
ang = np.degrees(np.arctan2(-d[1], d[0]))      # 槍頭方向（y 向上）
length = np.hypot(*d)
K = 6
big = Image.fromarray(a.astype(np.uint8)).resize((128 * K, 128 * K), Image.NEAREST)
hor = big.rotate(-ang, resample=Image.BICUBIC, expand=True)   # 轉成槍頭朝右
hb = np.array(hor); al = hb[..., 3] > 40
ys, xs = np.where(al)
hor = hor.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
s = 1.0 / K   # 保持原圖大小（一個原圖像素 = 一個點陣格）
HI = hor.resize((int(hor.width * s * 8), max(8, int(hor.height * s * 8))), Image.LANCZOS)   # 8 倍高解析，再轉角度、縮小

def down(img, thr=0.3):
    f = np.array(img).astype(np.float32) / 255
    h, w = f.shape[:2]; nh, nw = h // 8, w // 8
    f = f[:nh * 8, :nw * 8]
    pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1).reshape(nh, 8, nw, 8, 4).mean((1, 3))
    al = pm[..., 3]; rgb = pm[..., :3] / np.maximum(al[..., None], 1e-6)
    o = np.zeros((nh, nw, 4), np.uint8); m = al >= thr
    o[m, :3] = np.clip(rgb[m] * 255, 0, 255); o[m, 3] = 255
    return o

def ring(sil):
    p = np.pad(sil, 1)
    d = p[1:-1, :-2] | p[1:-1, 2:] | p[:-2, 1:-1] | p[2:, 1:-1] | p[:-2, :-2] | p[2:, 2:] | p[:-2, 2:] | p[2:, :-2]
    return d & ~sil

def ring4(sil):
    p = np.pad(sil, 1)
    return (p[1:-1, :-2] | p[1:-1, 2:] | p[:-2, 1:-1] | p[2:, 1:-1]) & ~sil

def finish(o):
    """細膩版黃光：深色描邊 → 內側邊緣補光 → 由亮到淡的三層光暈（最外層用棋盤格抖動），再點幾顆閃光。"""
    o = np.pad(o, ((4, 4), (4, 4), (0, 0)))
    body = o[..., 3] > 0
    d4 = ring4(body)
    o[d4] = (64, 42, 18, 255)                  # 深色描邊
    # 邊緣補光：本體上緣、左緣（受光面）往金色混一點
    up = np.zeros_like(body); up[1:] = d4[:-1]
    lf = np.zeros_like(body); lf[:, 1:] = d4[:, :-1]
    rim = body & (up | lf)
    o[rim, :3] = (o[rim, :3] * 0.62 + np.array([255, 226, 150]) * 0.38).astype(np.uint8)
    sil = o[..., 3] > 0
    r1 = ring4(sil)                            # 貼著描邊的第一層：最亮但半透明
    r2 = ring(sil | r1)                        # 第二層：淡
    r3 = ring4(sil | r1 | r2)                  # 第三層：棋盤格抖動，只留一半像素
    yy, xx = np.mgrid[:o.shape[0], :o.shape[1]]
    o[r1] = (255, 212, 96, 200)
    o[r2] = (255, 226, 136, 105)
    o[r3 & ((xx + yy) % 2 == 0)] = (255, 238, 176, 55)
    # 閃光：沿著光暈挑幾顆點亮
    ys, xs = np.where(r1)
    if len(xs):
        rng = np.random.default_rng(len(xs))
        for k in rng.choice(len(xs), size=min(6, len(xs)), replace=False):
            o[ys[k], xs[k]] = (255, 250, 222, 235)
    return o

# 共用色盤（16 色）
base = down(HI)
px = base[base[..., 3] > 0][:, :3]
pal = Image.fromarray(px.reshape(1, -1, 3)).quantize(24, method=Image.Quantize.MEDIANCUT)
def quant(o):
    m = o[..., 3] > 0
    q = np.array(Image.fromarray(o[..., :3]).quantize(palette=pal, dither=Image.Dither.NONE).convert("RGB"))
    o = o.copy(); o[m, :3] = q[m]; return o

for A in range(-90, 91, 15):
    img = HI if A == 0 else HI.rotate(A, resample=Image.BICUBIC, expand=True)
    w, h = img.size
    img = img.crop((0, 0, w - w % 8, h - h % 8)) if (w % 8 or h % 8) else img
    Image.fromarray(finish(quant(down(img)))).save(OUT / f"spear_{A}.png")
print("angle", round(ang, 1), "len", round(length, 1), "hor", HI.size)
