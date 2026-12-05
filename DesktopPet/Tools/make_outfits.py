# -*- coding: utf-8 -*-
"""從換裝設計表切出正面全身 → 粗點陣（不碰原本人物圖）。
三張表：奶油披肩 / 月牙禮服 / 黑金哥德
"""
from pathlib import Path
import numpy as np
from PIL import Image

OUT = Path(r"D:\CODE\Ayayo\DesktopPet\Assets\Resources\Ayayo\outfit")
OUT.mkdir(parents=True, exist_ok=True)

# (src, id, name, 約略正面框左上原點比例與寬高比例) — 頂列第一個通常是正面
JOBS = [
    (r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets\image-d258f8c5-38d2-4b6e-8896-7ae03dc5ce62.jpg",
     "cape", "奶油披肩", (0.02, 0.02, 0.16, 0.55)),
    (r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets\image-fa6e0b5b-2fc2-4ed0-bc26-c18fb45182f5.jpg",
     "moon", "月牙禮服", (0.02, 0.02, 0.16, 0.72)),
    (r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets\image-62061ee2-3985-499a-ad2c-8216cd398179.jpg",
     "goth", "黑金哥德", (0.02, 0.02, 0.16, 0.55)),
]


def pixelize_char(rgba: np.ndarray, n: int = 120, nc: int = 22) -> np.ndarray:
    a = rgba.copy()
    rgb = a[..., :3].astype(np.int16)
    # 近白／近灰底 → 透明
    near_bg = ((rgb.min(axis=-1) > 230) & (rgb.max(axis=-1) - rgb.min(axis=-1) < 18)) | (a[..., 3] < 8)
    a[near_bg, 3] = 0
    ys, xs = np.where(a[..., 3] > 20)
    if len(xs) == 0:
        raise SystemExit("no opaque")
    crop = a[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]
    ch, cw = crop.shape[:2]
    side = max(ch, cw)
    canvas = np.zeros((side, side, 4), np.uint8)
    ox = (side - cw) // 2
    oy = side - ch  # 腳貼底
    canvas[oy: oy + ch, ox: ox + cw] = crop

    f = canvas.astype(np.float32) / 255.0
    pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1)
    H0 = pm.shape[0]
    k = H0 / float(n)
    cs = np.pad(pm, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
    e = np.round(np.arange(n + 1) * k).astype(int)
    s = cs[e[1:]][:, e[1:]] - cs[e[:-1]][:, e[1:]] - cs[e[1:]][:, e[:-1]] + cs[e[:-1]][:, e[:-1]]
    area = ((e[1:] - e[:-1])[:, None] * (e[1:] - e[:-1])[None, :])[..., None]
    outf = s / np.maximum(area, 1e-6)
    alpha = outf[..., 3]
    rgb2 = outf[..., :3] / np.maximum(alpha[..., None], 1e-6)
    res = np.zeros((n, n, 4), np.uint8)
    m = alpha >= 0.35
    res[m, :3] = np.clip(rgb2[m] * 255, 0, 255).astype(np.uint8)
    res[m, 3] = 255
    opaque = res[..., 3] > 0
    if opaque.any():
        q = Image.fromarray(res[..., :3], "RGB").quantize(
            nc, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
        ).convert("RGB")
        res[opaque, :3] = np.array(q)[opaque]
    return res


def main():
    catalog = ["default\t預設制服"]
    for src, oid, name, box in JOBS:
        im = Image.open(src).convert("RGBA")
        w, h = im.size
        x0, y0, bw, bh = box
        crop = im.crop((int(w * x0), int(h * y0), int(w * (x0 + bw)), int(h * (y0 + bh))))
        pix = pixelize_char(np.array(crop), 120, 22)
        dest = OUT / oid
        dest.mkdir(exist_ok=True)
        Image.fromarray(pix).save(dest / "front.png")
        Image.fromarray(pix).resize((360, 360), Image.NEAREST).save(dest / "front_x3.png")
        catalog.append(f"{oid}\t{name}")
        print(oid, name, crop.size, "-> 120x120")
    (OUT / "catalog.txt").write_text("\n".join(catalog), encoding="utf-8")
    print("done")


if __name__ == "__main__":
    main()
