# -*- coding: utf-8 -*-
"""業火鐮刀點陣化：輸出 Resources/Ayayo/spear/spear_{ang}.png（相容舊路徑）。"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageEnhance

TOOLS = Path(__file__).resolve().parent
OUT = TOOLS.parent / "Assets" / "Resources" / "Ayayo" / "spear"
SRC = TOOLS / "refs" / "scythe.png"
if not SRC.exists():
    SRC = OUT / "scythe_base.png"
OUT.mkdir(parents=True, exist_ok=True)
N = 144
NC = 28


def to_pixel(im: Image.Image) -> Image.Image:
    im = im.convert("RGBA")
    a = np.array(im)
    # 近白／棋盤底透明
    rgb = a[..., :3].astype(np.int16)
    # 白底或很亮灰
    near_white = (rgb.min(axis=-1) > 230) & (a[..., 3] > 0)
    # 淺灰棋盤
    checker = (np.abs(rgb[..., 0] - rgb[..., 1]) < 8) & (rgb.mean(-1) > 180)
    a[near_white | checker, 3] = 0
    ys, xs = np.where(a[..., 3] > 12)
    if len(xs) == 0:
        raise SystemExit("no opaque pixels")
    crop = a[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]
    pil = Image.fromarray(crop, "RGBA")
    # 對比
    rgb_img = Image.new("RGB", pil.size, (0, 0, 0))
    rgb_img.paste(pil, mask=pil.split()[-1])
    rgb_img = ImageEnhance.Contrast(rgb_img).enhance(1.18)
    rgb_img = ImageEnhance.Color(rgb_img).enhance(1.08)
    arr = np.array(pil)
    arr[..., :3] = np.array(rgb_img)

    # 正方形置中（柄偏下對齊感覺）
    ch, cw = arr.shape[:2]
    side = int(max(ch, cw) * 1.08)
    canvas = np.zeros((side, side, 4), np.uint8)
    ox = (side - cw) // 2
    oy = (side - ch) // 2
    canvas[oy: oy + ch, ox: ox + cw] = arr

    # 縮到中間解析度再量化，最後到 N
    mid = max(N, 96)
    mid_im = Image.fromarray(canvas, "RGBA").resize((mid, mid), Image.LANCZOS)
    m = np.array(mid_im)
    opaque = m[..., 3] > 40
    if opaque.any():
        q = Image.fromarray(m[..., :3], "RGB").quantize(
            NC, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
        ).convert("RGB")
        m[opaque, :3] = np.array(q)[opaque]
        m[opaque, 3] = 255
    m[~opaque, 3] = 0
    final = np.array(Image.fromarray(m, "RGBA").resize((N, N), Image.NEAREST))
    # 外圈黑框描邊
    body = final[..., 3] > 40
    pad = np.pad(body, 1)
    edge = (
        pad[1:-1, :-2] | pad[1:-1, 2:] | pad[:-2, 1:-1] | pad[2:, 1:-1]
        | pad[:-2, :-2] | pad[:-2, 2:] | pad[2:, :-2] | pad[2:, 2:]
    ) & ~body
    final[edge] = (0, 0, 0, 255)
    return Image.fromarray(final, "RGBA")


def main():
    base = to_pixel(Image.open(SRC))
    base.save(OUT / "scythe_base.png")
    base.resize((N * 3, N * 3), Image.NEAREST).save(OUT / "scythe_base_x3.png")
    # 參考舊槍：45° 背在身後；鐮刀源圖大致是刀刃在上、柄向下
    # 旋轉：與 spear 相同角度命名（螢幕座標，正角逆時針於 PIL 為 expand）
    for ang in range(-90, 91, 15):
        # PIL rotate 逆時針；舊槍素材以 45 為背槍
        rot = base.rotate(-ang, resample=Image.NEAREST, expand=False, fillcolor=(0, 0, 0, 0))
        rot.save(OUT / f"spear_{ang}.png")
        print("wrote", ang)
    print("done", OUT)


if __name__ == "__main__":
    main()
