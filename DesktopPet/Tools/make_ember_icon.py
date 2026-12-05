"""從 icon_flame.png 產出透明火種點陣圖示（PNG 多尺寸 + ICO）。"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "icon_flame.png"
OUT = ROOT / "DesktopPet" / "Assets" / "Icons"
SIZES = [16, 24, 32, 48, 64, 128, 256]


def main():
    src = Image.open(SRC).convert("RGBA")
    px = src.load()
    w, h = src.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if r < 18 and g < 18 and b < 18:
                px[x, y] = (0, 0, 0, 0)

    OUT.mkdir(parents=True, exist_ok=True)
    imgs = []
    for s in SIZES:
        im = src.resize((s, s), Image.NEAREST)
        im.save(OUT / f"ember_seed_{s}.png")
        imgs.append(im)
        print("wrote", s)

    src256 = src.resize((256, 256), Image.NEAREST)
    src256.save(OUT / "ember_seed.png")
    # 給 BuildScript 當主圖示（取代誤用的角色頭像 flame.png）
    src256.save(OUT / "flame.png")

    ico = OUT / "ember_seed.ico"
    imgs[0].save(ico, format="ICO", sizes=[(s, s) for s in SIZES], append_images=imgs[1:])
    (ROOT / "ember_seed.ico").write_bytes(ico.read_bytes())
    src256.save(ROOT / "ember_seed_256.png")
    print("ico", ico, ico.stat().st_size)


if __name__ == "__main__":
    main()
