# -*- coding: utf-8 -*-
"""戰鬥主角：較高解析點陣立繪（透明底、外輪廓），不含鐮刀。"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

CHAR = Path(r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets\03__45_-17e1b04c-a6aa-44ce-a107-6a2b4d9e0a13.png")
OUT = Path(r"D:\CODE\Ayayo\DesktopPet\Assets\Resources\Ayayo\battle\hero.png")
N, NC = 96, 28


def outline(res: np.ndarray) -> np.ndarray:
    """1px 深色外框，人物在暗背景上更清楚。"""
    a = res[..., 3] > 0
    pad = np.pad(a, 1, mode="constant")
    edge = a & ~(
        pad[0:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, 0:-2] & pad[1:-1, 2:]
    )
    # 外擴一圈
    grow = np.zeros_like(a)
    grow |= pad[0:-2, 1:-1]
    grow |= pad[2:, 1:-1]
    grow |= pad[1:-1, 0:-2]
    grow |= pad[1:-1, 2:]
    ring = grow & ~a
    out = res.copy()
    out[ring, :3] = (18, 6, 10)
    out[ring, 3] = 255
    # 內緣略壓暗
    out[edge, :3] = (np.clip(out[edge, :3].astype(np.int16) - 28, 0, 255)).astype(np.uint8)
    return out


def main():
    im = Image.open(CHAR).convert("RGBA")
    a = np.array(im)
    rgb = a[..., :3].astype(np.int16)
    mx = rgb.max(-1)
    # 純黑底清掉
    a[(mx < 22) | (a[..., 3] < 20), 3] = 0
    ys, xs = np.where(a[..., 3] > 40)
    crop = a[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]
    ch, cw = crop.shape[:2]
    # 略留邊給輪廓
    side = max(ch, cw) + 8
    canvas = np.zeros((side, side, 4), np.uint8)
    ox = (side - cw) // 2
    oy = side - ch - 2
    canvas[oy: oy + ch, ox: ox + cw] = crop

    f = canvas.astype(np.float32) / 255.0
    pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1)
    H0 = pm.shape[0]
    k = H0 / float(N)
    cs = np.pad(pm, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
    e = np.round(np.arange(N + 1) * k).astype(int)
    s = cs[e[1:]][:, e[1:]] - cs[e[:-1]][:, e[1:]] - cs[e[1:]][:, e[:-1]] + cs[e[:-1]][:, e[:-1]]
    area = ((e[1:] - e[:-1])[:, None] * (e[1:] - e[:-1])[None, :])[..., None]
    outf = s / np.maximum(area, 1e-6)
    alpha = outf[..., 3]
    rgb2 = outf[..., :3] / np.maximum(alpha[..., None], 1e-6)
    res = np.zeros((N, N, 4), np.uint8)
    m = alpha >= 0.32
    res[m, :3] = np.clip(rgb2[m] * 255, 0, 255).astype(np.uint8)
    res[m, 3] = 255
    opaque = res[..., 3] > 0
    if opaque.any():
        # 先量化，但紅眼／膚色盡量留
        q = Image.fromarray(res[..., :3], "RGB").quantize(
            NC, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
        ).convert("RGB")
        qa = np.array(q)
        # 原圖偏紅的像素（眼睛）保留較飽和紅
        src = res[..., :3].astype(np.int16)
        redish = opaque & (src[..., 0] > src[..., 1] + 25) & (src[..., 0] > src[..., 2] + 15) & (src[..., 0] > 80)
        qa[redish] = np.clip(
            np.stack([np.maximum(src[redish, 0], 180), src[redish, 1] // 3, src[redish, 2] // 3], -1),
            0, 255,
        ).astype(np.uint8)
        res[opaque, :3] = qa[opaque]

    res = outline(res)
    Image.fromarray(res).save(OUT)
    Image.fromarray(res).resize((N * 3, N * 3), Image.NEAREST).save(OUT.with_name("hero_x3.png"))
    print("hero", res.shape, "opaque%", int(100 * (res[..., 3] > 0).mean()))


if __name__ == "__main__":
    main()
