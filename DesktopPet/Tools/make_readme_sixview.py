"""把六視圖轉成點陣拼圖，供 README 使用。"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
ASSETS = Path(r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets")
OUT_DIR = ROOT
PIXEL = 64          # 點陣解析度
DISPLAY = 4         # 顯示倍率（64→256）
PAD = 12            # 拼圖間距（顯示像素）
LABEL_H = 36

# 檔名 → (排序, 標籤, turnaround 目標名)
VIEWS = [
    ("01___-879f85bb-1f8b-430b-bfb2-427c796820d8.png", "正面", "01_正面.png"),
    ("03__45_-75ca7ec8-b82b-4974-9f4c-4ffffda597cd.png", "右45°", "03_右45度.png"),
    ("02____-ecab7552-0193-4112-8260-758373ac7e29.png", "右側", "02_右側視.png"),
    ("04__45_-071bb0d9-35e3-48cd-8fc5-3bb072ab8091.png", "左45°", "04_左45度.png"),
    ("05____-a463f049-f9fc-456c-83f9-0c184bdd9fd6.png", "左側", "05_左側視.png"),
    ("06___-726d3cea-f8b4-42b7-a5cd-253c10f3a35a.png", "背面", "06_背面.png"),
]


def clear_bg(im: Image.Image) -> Image.Image:
    im = im.convert("RGBA")
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 8 or (r < 20 and g < 20 and b < 20):
                px[x, y] = (0, 0, 0, 0)
    return im


def content_bbox(im: Image.Image):
    alpha = im.split()[-1]
    return alpha.getbbox()


def to_pixel(im: Image.Image, size=PIXEL) -> Image.Image:
    im = clear_bg(im)
    box = content_bbox(im)
    if not box:
        return Image.new("RGBA", (size, size), (0, 0, 0, 0))
    cropped = im.crop(box)
    # 正方形 padding
    cw, ch = cropped.size
    side = max(cw, ch)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(cropped, ((side - cw) // 2, (side - ch) // 2), cropped)
    # 略留邊再縮成點陣
    margin = int(side * 0.04)
    padded = Image.new("RGBA", (side + margin * 2, side + margin * 2), (0, 0, 0, 0))
    padded.paste(square, (margin, margin), square)
    small = padded.resize((size, size), Image.Resampling.BOX)
    # 再清一次近黑
    return clear_bg(small)


def main():
    turn = ROOT / "turnaround"
    turn.mkdir(exist_ok=True)
    pix_dir = ROOT / "turnaround_pixel"
    pix_dir.mkdir(exist_ok=True)

    cells = []
    for src_name, label, dst_name in VIEWS:
        src = ASSETS / src_name
        if not src.exists():
            # fallback：已在 turnaround 的檔
            src = turn / dst_name
        im = Image.open(src)
        # 同步更新 turnaround 原圖
        clear_bg(im.copy()).save(turn / dst_name)
        pix = to_pixel(im)
        pix.save(pix_dir / dst_name)
        big = pix.resize((PIXEL * DISPLAY, PIXEL * DISPLAY), Image.Resampling.NEAREST)
        cells.append((big, label))
        print("pixel", label, pix.size)

    cell_w = PIXEL * DISPLAY
    cell_h = PIXEL * DISPLAY
    n = len(cells)
    sheet_w = n * cell_w + (n + 1) * PAD
    sheet_h = PAD + cell_h + PAD + LABEL_H + PAD
    # 深紫紅底，呼應業火
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (18, 8, 12, 255))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msjh.ttc", 20)
    except Exception:
        font = ImageFont.load_default()

    for i, (big, label) in enumerate(cells):
        x = PAD + i * (cell_w + PAD)
        y = PAD
        # 小框
        draw.rectangle([x - 2, y - 2, x + cell_w + 1, y + cell_h + 1], outline=(140, 40, 40, 255), width=2)
        sheet.paste(big, (x, y), big)
        # 標籤置中
        tw = draw.textlength(label, font=font)
        draw.text((x + (cell_w - tw) / 2, y + cell_h + 8), label, fill=(230, 210, 210, 255), font=font)

    out = OUT_DIR / "shot_sixview_pixel.png"
    sheet.save(out)
    print("wrote", out, sheet.size)


if __name__ == "__main__":
    main()
