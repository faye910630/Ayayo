"""Remove solid/near-black backgrounds from battle command icons."""
from __future__ import annotations

from collections import deque
from pathlib import Path

from PIL import Image

OUT = Path(r"D:\CODE\Ayayo\DesktopPet\Assets\Resources\Ayayo\ui")
ASSETS = Path(r"C:\Users\dear9\.cursor\projects\d-CODE-Ayayo\assets")
SRC = {
    "battle_ico_atk.png": ASSETS / "image-e02beaa0-8507-4da4-87cf-b5d499d72a7b.png",
    "battle_ico_grd.png": ASSETS / "image-c66fb02c-636e-4ec5-b167-fef3175beb33.png",
    "battle_ico_bolt.png": ASSETS / "image-2da19cce-3643-436f-918b-b99994488ab8.png",
    "battle_ico_pot.png": ASSETS / "image-dafa2de5-baa1-4bc4-97fa-7e2f4e315d13.png",
}


def luma(r: int, g: int, b: int) -> float:
    return 0.299 * r + 0.587 * g + 0.114 * b


def is_bg(r: int, g: int, b: int, a: int) -> bool:
    """Near-black / empty background (not maroon content, not glow)."""
    if a <= 8:
        return True
    L = luma(r, g, b)
    mx = max(r, g, b)
    if L <= 12 and mx <= 18:
        return True
    if L <= 22 and r <= 28 and g <= 12 and b <= 18:
        return True
    if mx <= 8 and L <= 6:
        return True
    return False


def flood_kill(im: Image.Image, soft_glow: bool = True) -> Image.Image:
    im = im.convert("RGBA")
    w, h = im.size
    px = im.load()
    visited = [[False] * w for _ in range(h)]
    q: deque[tuple[int, int]] = deque()

    def try_seed(x: int, y: int) -> None:
        if visited[y][x]:
            return
        r, g, b, a = px[x, y]
        if is_bg(r, g, b, a):
            visited[y][x] = True
            q.append((x, y))

    for x in range(w):
        try_seed(x, 0)
        try_seed(x, h - 1)
    for y in range(h):
        try_seed(0, y)
        try_seed(w - 1, y)

    while q:
        x, y = q.popleft()
        px[x, y] = (0, 0, 0, 0)
        for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if nx < 0 or ny < 0 or nx >= w or ny >= h or visited[ny][nx]:
                continue
            r, g, b, a = px[nx, ny]
            if is_bg(r, g, b, a):
                visited[ny][nx] = True
                q.append((nx, ny))
            elif soft_glow:
                L = luma(r, g, b)
                if L < 35 and max(r, g, b) < 45 and a < 240:
                    if not (r > 40 and r >= g and r >= b):
                        visited[ny][nx] = True
                        q.append((nx, ny))

    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            if luma(r, g, b) <= 8 and max(r, g, b) <= 10 and a < 40:
                px[x, y] = (0, 0, 0, 0)
    return im


def trim_transparent(im: Image.Image, pad: int = 2) -> Image.Image:
    bbox = im.getbbox()
    if not bbox:
        return im
    l, t, r, b = bbox
    l = max(0, l - pad)
    t = max(0, t - pad)
    r = min(im.width, r + pad)
    b = min(im.height, b + pad)
    return im.crop((l, t, r, b))


def to_square(im: Image.Image, size: int = 256) -> Image.Image:
    im = im.convert("RGBA")
    tw, th = im.size
    scale = size / max(tw, th)
    nw = max(1, int(round(tw * scale)))
    nh = max(1, int(round(th * scale)))
    resized = im.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(resized, ((size - nw) // 2, (size - nh) // 2), resized)
    return canvas


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    for name, src in SRC.items():
        im = Image.open(src)
        out = flood_kill(im, soft_glow=True)
        out = trim_transparent(out, pad=4)
        out = to_square(out, 256)
        path = OUT / name
        out.save(path, "PNG")
        data = list(out.getdata())
        a0 = sum(1 for p in data if p[3] == 0)
        print(
            f"{name}: {out.size} transparent={a0}/{out.width * out.height} "
            f"corner={out.getpixel((0, 0))} mid={out.getpixel((128, 128))}"
        )
    print("done")


if __name__ == "__main__":
    main()
