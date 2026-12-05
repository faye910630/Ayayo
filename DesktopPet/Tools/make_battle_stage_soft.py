# -*- coding: utf-8 -*-
"""戰鬥背景：先柔糊再粗點陣，降 AI 細節感；色少、塊大、略暗。"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter, ImageEnhance

SRC_HI = Path(r"D:\CODE\Ayayo\DesktopPet\Assets\Resources\Ayayo\battle\_stage_hi.png")
SRC_FALLBACK = Path(r"D:\CODE\Ayayo\DesktopPet\Assets\Resources\Ayayo\battle\stage_x4.png")
OUT = Path(r"D:\CODE\Ayayo\DesktopPet\Assets\Resources\Ayayo\battle\stage.png")
W, H, NC = 96, 54, 16


def main():
    src = SRC_HI if SRC_HI.exists() else SRC_FALLBACK
    im = Image.open(src).convert("RGB")
    # 柔糊抹掉高頻「AI 噪點」
    im = im.filter(ImageFilter.GaussianBlur(radius=3.2))
    im = ImageEnhance.Contrast(im).enhance(1.1)
    im = ImageEnhance.Color(im).enhance(0.85)
    im = ImageEnhance.Brightness(im).enhance(0.78)
    # 粗下採樣 → 大色塊
    lo = im.resize((W, H), Image.BOX)
    q = lo.quantize(NC, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    a = np.array(q).astype(np.int32)
    # 清孤立雜點
    key = (a[..., 0] << 16) | (a[..., 1] << 8) | a[..., 2]
    for _ in range(4):
        pad = np.pad(key, 1, mode="edge")
        nb = np.stack([pad[1:-1, :-2], pad[1:-1, 2:], pad[:-2, 1:-1], pad[2:, 1:-1]], -1)
        same = (nb == key[..., None]).sum(-1)
        ys, xs = np.where(same == 0)
        for y, x in zip(ys, xs):
            v, c = np.unique(nb[y, x], return_counts=True)
            if c.max() >= 2:
                key[y, x] = v[c.argmax()]
    o = np.dstack([(key >> 16) & 255, (key >> 8) & 255, key & 255]).astype(np.uint8)
    # 輕 vignette（邊緣更暗，人物區相對清楚）
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = (W - 1) / 2.0, (H - 1) / 2.0
    r = np.sqrt(((xx - cx) / (W * 0.55)) ** 2 + ((yy - cy) / (H * 0.55)) ** 2)
    vig = np.clip(1.05 - 0.35 * r, 0.55, 1.0)[..., None]
    o = np.clip(o.astype(np.float32) * vig, 0, 255).astype(np.uint8)

    Image.fromarray(o).save(OUT)
    Image.fromarray(o).resize((W * 3, H * 3), Image.NEAREST).save(OUT.with_name("stage_x3.png"))
    Image.fromarray(o).resize((W * 4, H * 4), Image.NEAREST).save(OUT.with_name("stage_x4.png"))
    print(f"stage {W}x{H} {NC}c")


if __name__ == "__main__":
    main()
