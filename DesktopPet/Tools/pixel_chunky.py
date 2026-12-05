# -*- coding: utf-8 -*-
"""粗點陣化：低解析 + 少色 + 無抖動。
用法: python pixel_chunky.py <src> <out> [W] [H] [色數]
"""
import sys
import numpy as np
from PIL import Image, ImageEnhance

src, out = sys.argv[1], sys.argv[2]
W = int(sys.argv[3]) if len(sys.argv) > 3 else 160
H = int(sys.argv[4]) if len(sys.argv) > 4 else 90
NC = int(sys.argv[5]) if len(sys.argv) > 5 else 24

im = Image.open(src).convert("RGBA")
# 裁成目標長寬比
w, h = im.size
target = W / float(H)
tw = int(h * target)
if tw <= w:
    im = im.crop(((w - tw) // 2, 0, (w - tw) // 2 + tw, h))
else:
    th = int(w / target)
    im = im.crop((0, (h - th) // 2, w, (h - th) // 2 + th))

rgb = Image.new("RGB", im.size, (8, 2, 6))
rgb.paste(im, mask=im.split()[-1])
rgb = ImageEnhance.Contrast(rgb).enhance(1.25)
rgb = ImageEnhance.Color(rgb).enhance(1.15)
# BOX 下採樣 → 色塊大
lo = rgb.resize((W, H), Image.BOX)
q = lo.quantize(NC, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
a = np.array(q).astype(np.int32)
# 去掉孤立雜點
key = (a[..., 0] << 16) | (a[..., 1] << 8) | a[..., 2]
for _ in range(3):
    pad = np.pad(key, 1, mode="edge")
    nb = np.stack([pad[1:-1, :-2], pad[1:-1, 2:], pad[:-2, 1:-1], pad[2:, 1:-1]], -1)
    same = (nb == key[..., None]).sum(-1)
    ys, xs = np.where(same == 0)
    for y, x in zip(ys, xs):
        v, c = np.unique(nb[y, x], return_counts=True)
        if c.max() >= 2:
            key[y, x] = v[c.argmax()]
o = np.dstack([(key >> 16) & 255, (key >> 8) & 255, key & 255, np.full_like(key, 255)]).astype(np.uint8)
Image.fromarray(o).save(out)
Image.fromarray(o).resize((W * 4, H * 4), Image.NEAREST).save(out.replace(".png", "_x4.png"))
print(f"wrote {out} ({W}x{H}, {NC}c)")
