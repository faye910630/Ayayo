# -*- coding: utf-8 -*-
"""原圖 → 點陣全身（透明底、腳貼底）。
用法: python pixel_char.py <src> <out> [邊長N=160] [色數=32]
"""
import sys
import numpy as np
from PIL import Image, ImageEnhance

src, out = sys.argv[1], sys.argv[2]
N = int(sys.argv[3]) if len(sys.argv) > 3 else 160
NC = int(sys.argv[4]) if len(sys.argv) > 4 else 32

im = Image.open(src).convert("RGBA")
a = np.array(im)
# 近黑當背景 → 透明
rgb = a[..., :3].astype(np.int16)
near_black = (rgb.max(axis=-1) < 18) & (a[..., 3] > 0)
a[near_black, 3] = 0
# 也清掉全透明
ys, xs = np.where(a[..., 3] > 8)
if len(xs) == 0:
    raise SystemExit("no opaque pixels")
y0, y1 = ys.min(), ys.max() + 1
x0, x1 = xs.min(), xs.max() + 1
crop = a[y0:y1, x0:x1]
# 正方形畫布，人物置中、腳貼底
ch, cw = crop.shape[:2]
side = max(ch, cw)
canvas = np.zeros((side, side, 4), np.uint8)
ox = (side - cw) // 2
oy = side - ch  # 腳底對齊
canvas[oy:oy + ch, ox:ox + cw] = crop

pil = Image.fromarray(canvas, "RGBA")
# 略加強對比再縮
rgb_img = Image.new("RGB", pil.size, (0, 0, 0))
rgb_img.paste(pil, mask=pil.split()[-1])
rgb_img = ImageEnhance.Contrast(rgb_img).enhance(1.08)
rgb_img = ImageEnhance.Color(rgb_img).enhance(1.05)
# 帶 alpha 一起 BOX 縮放
f = np.array(pil).astype(np.float32) / 255.0
pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1)
H0 = pm.shape[0]
k = H0 / float(N)
cs = np.pad(pm, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
e = np.round(np.arange(N + 1) * k).astype(int)
y0e, y1e = e[:-1], e[1:]
s = cs[y1e][:, e[1:]] - cs[y0e][:, e[1:]] - cs[y1e][:, e[:-1]] + cs[y0e][:, e[:-1]]
area = ((y1e - y0e)[:, None] * (e[1:] - e[:-1])[None, :])[..., None]
outf = s / np.maximum(area, 1e-6)
alpha = outf[..., 3]
rgb = outf[..., :3] / np.maximum(alpha[..., None], 1e-6)
res = np.zeros((N, N, 4), np.uint8)
m = alpha >= 0.42
res[m, :3] = np.clip(rgb[m] * 255, 0, 255).astype(np.uint8)
res[m, 3] = 255

# 量化有色像素
opaque = res[..., 3] > 0
if opaque.any():
    q = Image.fromarray(res[..., :3], "RGB").quantize(NC, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    q = np.array(q)
    res[opaque, :3] = q[opaque]

Image.fromarray(res).save(out)
# 預覽：點陣最近鄰放大 3 倍
Image.fromarray(res).resize((N * 3, N * 3), Image.NEAREST).save(out.replace(".png", "_x3.png"))
print(f"wrote {out} ({N}x{N})")
