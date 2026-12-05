# -*- coding: utf-8 -*-
"""原始六視圖插畫 → 120×120 點陣（邊緣 flood 去黑底，保留白髮紅眼）。"""
from __future__ import annotations

from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ASSETS = Path(r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets")
OUT = ROOT / "DesktopPet" / "Assets" / "Resources" / "Ayayo"
N = 120
FEET_PAD = 3

MAP = [
    ("01___-879f85bb-1f8b-430b-bfb2-427c796820d8.png", "front"),
    ("02____-ecab7552-0193-4112-8260-758373ac7e29.png", "right"),
    ("03__45_-75ca7ec8-b82b-4974-9f4c-4ffffda597cd.png", "right45"),
    ("04__45_-071bb0d9-35e3-48cd-8fc5-3bb072ab8091.png", "left45"),
    ("05____-a463f049-f9fc-456c-83f9-0c184bdd9fd6.png", "left"),
    ("06___-726d3cea-f8b4-42b7-a5cd-253c10f3a35a.png", "back"),
]

# 點陣調色：白／灰／黑／膚／紅
PAL = np.array(
    [
        [20, 16, 24],
        [40, 36, 48],
        [70, 64, 80],
        [110, 110, 120],
        [170, 170, 180],
        [210, 210, 218],
        [245, 245, 248],
        [255, 255, 255],
        [250, 235, 235],
        [230, 200, 200],
        [220, 40, 55],
        [160, 20, 40],
        [255, 100, 120],
        [90, 60, 110],
        [50, 40, 70],
    ],
    dtype=np.int16,
)


def is_edge_bg(rgb) -> bool:
    r, g, b = (int(rgb[0]), int(rgb[1]), int(rgb[2]))
    return max(r, g, b) < 28


def flood_black(im: Image.Image) -> Image.Image:
    a = np.array(im.convert("RGBA"))
    H, W = a.shape[:2]
    vis = np.zeros((H, W), bool)
    q = deque()
    for x in range(W):
        for y in (0, H - 1):
            if is_edge_bg(a[y, x, :3]):
                vis[y, x] = True
                q.append((x, y))
    for y in range(H):
        for x in (0, W - 1):
            if not vis[y, x] and is_edge_bg(a[y, x, :3]):
                vis[y, x] = True
                q.append((x, y))
    while q:
        x, y = q.popleft()
        a[y, x, 3] = 0
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < W and 0 <= ny < H and not vis[ny, nx] and is_edge_bg(a[ny, nx, :3]):
                vis[ny, nx] = True
                q.append((nx, ny))
    # 半透明邊緣清掉
    a[a[..., 3] < 40, 3] = 0
    return Image.fromarray(a, "RGBA")


def bbox(a: np.ndarray):
    m = a[..., 3] > 0
    ys, xs = np.where(m)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def down_hard(img: np.ndarray, n: int = N, thr: float = 0.4) -> np.ndarray:
    """類似 make_sprites.down：面積平均 + 硬 alpha。"""
    f = img.astype(np.float32) / 255.0
    pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1)
    H = img.shape[0]
    k = H / n
    cs = np.pad(pm, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
    e = np.round(np.arange(n + 1) * k).astype(int)
    # 若非正方形，先 letterbox 到方
    if img.shape[0] != img.shape[1]:
        side = max(img.shape[0], img.shape[1])
        box = np.zeros((side, side, 4), np.uint8)
        oy = (side - img.shape[0]) // 2
        ox = (side - img.shape[1]) // 2
        box[oy : oy + img.shape[0], ox : ox + img.shape[1]] = img
        return down_hard(box, n, thr)
    y0, y1 = e[:-1], e[1:]
    s = cs[y1][:, e[1:]] - cs[y0][:, e[1:]] - cs[y1][:, e[:-1]] + cs[y0][:, e[:-1]]
    area = ((y1 - y0)[:, None] * (e[1:] - e[:-1])[None, :])[..., None].astype(np.float32)
    out = s / np.maximum(area, 1e-6)
    a = out[..., 3]
    rgb = out[..., :3] / np.maximum(a[..., None], 1e-6)
    res = np.zeros((n, n, 4), np.uint8)
    m = a >= thr
    res[m, :3] = np.clip(rgb[m] * 255, 0, 255)
    res[m, 3] = 255
    return res


def quantize(a: np.ndarray) -> np.ndarray:
    out = a.copy()
    m = out[..., 3] > 0
    if not m.any():
        return out
    rgb = out[m, :3].astype(np.int16)
    d = ((rgb[:, None, :] - PAL[None, :, :]) ** 2).sum(-1)
    out[m, :3] = PAL[d.argmin(1)].astype(np.uint8)
    out[m, 3] = 255
    return out


def fit_canvas(im: Image.Image) -> np.ndarray:
    a = np.array(im)
    x0, y0, x1, y1 = bbox(a)
    crop = a[y0:y1, x0:x1]
    # 放大到接近方形再 down，腳底對齊
    h, w = crop.shape[:2]
    pad = 8
    side = max(h, w) + pad * 2
    box = np.zeros((side, side, 4), np.uint8)
    ox = (side - w) // 2
    oy = side - pad - h  # 貼底
    if oy < 0:
        oy = 0
    box[oy : oy + h, ox : ox + w] = crop
    pix = down_hard(box, N, thr=0.38)
    # 再把內容腳底對齊 FEET_PAD
    m = pix[..., 3] > 0
    ys, xs = np.where(m)
    y1 = int(ys.max()) + 1
    shift = (N - FEET_PAD) - y1
    if shift != 0:
        pix = np.roll(pix, shift, axis=0)
        if shift > 0:
            pix[:shift] = 0
        else:
            pix[shift:] = 0
    return quantize(pix)


def shift(a: np.ndarray, dy: int) -> np.ndarray:
    o = np.zeros_like(a)
    if dy > 0:
        o[dy:] = a[:-dy]
    elif dy < 0:
        o[:dy] = a[-dy:]
    else:
        o[:] = a
    return o


def empty() -> np.ndarray:
    return np.zeros((N, N, 4), np.uint8)


def main():
    for name, view in MAP:
        src = ASSETS / name
        print(view, src.name)
        a = fit_canvas(flood_black(Image.open(src)))
        d = OUT / view
        d.mkdir(parents=True, exist_ok=True)
        Image.fromarray(a, "RGBA").save(d / "body_idle.png")
        for i, dy in enumerate((0, -1, 0, 1)):
            Image.fromarray(shift(a, dy), "RGBA").save(d / f"body_walk{i}.png")
            Image.fromarray(shift(a, dy), "RGBA").save(d / f"body_climb{i}.png")
        for nm in ("head", "hair", "lids", "closed", "head_outline"):
            Image.fromarray(empty(), "RGBA").save(d / f"{nm}.png")
        for dy in range(3):
            for dx in range(3):
                Image.fromarray(empty(), "RGBA").save(d / f"iris_{dx}{dy}.png")
        Image.fromarray(a, "RGBA").resize((480, 480), Image.Resampling.NEAREST).save(
            ROOT / "DesktopPet" / "Tools" / f"_preview_{view}.png"
        )
        print("  opaque", int((a[..., 3] > 0).sum()))
    print("done")


if __name__ == "__main__":
    main()
