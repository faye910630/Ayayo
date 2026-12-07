# -*- coding: utf-8 -*-
"""用戶提供的 21 張怪物圖 → 去黑底＋點陣透明。"""
from pathlib import Path
from collections import deque
import numpy as np
from PIL import Image

REPO = Path(__file__).resolve().parents[2]
SRC_DIR = REPO / "moster"
OUT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "Ayayo" / "battle" / "foes"
OUT.mkdir(parents=True, exist_ok=True)

FOES = [
    ("01_ember_slime", "lava_slime", "業火黏漿"),
    ("02_horned_slime", "horn_slime", "角刺黏漿"),
    ("03_winged_eye", "wing_eye", "翼眼魔"),
    ("04_flame_spirit", "flame_wisp", "業火精靈"),
    ("05_halo_ghost", "veil_shade", "聖環幽影"),
    ("06_candle_monster", "candle_fiend", "燭台惡靈"),
    ("07_dark_rabbit", "ash_hare", "灰燼魔兔"),
    ("08_white_rabbit", "bone_hare", "角炎魔兔"),
    ("09_lava_wolf", "cinder_wolf", "餘燼狼"),
    ("10_white_mane_wolf", "pale_wolf", "蒼焰狼"),
    ("11_chained_worm", "chain_beast", "鎖縛獸"),
    ("12_crystal_golem", "ore_golem", "晶岩礦傀"),
    ("13_mimic", "mimic_chest", "噬金寶箱"),
    ("14_cursed_book", "cursed_tome", "咒眼禁書"),
    ("15_reaper", "scythe_wraith", "鐮影使者"),
    ("16_crystal", "blood_shard", "血晶魔核"),
    ("17_eye_sigil", "eye_amulet", "邪眼護符"),
    ("18_trident_imp", "imp_trident", "三叉小惡魔"),
    ("19_hydra", "twin_serpent", "雙頭獄蛇"),
    ("20_winged_chimera", "chain_baphomet", "鎖鍊巴風特"),
    ("21_demon_queen", "hell_empress", "獄炎女皇"),
]


def find_src(prefix: str) -> Path:
    hits = [p for p in SRC_DIR.glob("*.png") if p.name.startswith(prefix)]
    if not hits:
        raise FileNotFoundError(prefix)
    return max(hits, key=lambda p: p.stat().st_mtime)


def kill_black(a: np.ndarray) -> np.ndarray:
    a = a.copy()
    h, w = a.shape[:2]
    rgb = a[..., :3].astype(np.int16)
    mx = rgb.max(-1)
    sat = mx - rgb.min(-1)
    body = (sat >= 18) | (mx >= 28)
    bgish = (mx <= 12) | ((mx <= 22) & (sat <= 8))
    vis = np.zeros((h, w), bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if bgish[y, x]:
                vis[y, x] = True
                q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if bgish[y, x] and not vis[y, x]:
                vis[y, x] = True
                q.append((x, y))
    while q:
        x, y = q.popleft()
        for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if nx < 0 or ny < 0 or nx >= w or ny >= h or vis[ny, nx]:
                continue
            if body[ny, nx] and mx[ny, nx] >= 24:
                continue
            if bgish[ny, nx] or (mx[ny, nx] <= 18 and sat[ny, nx] <= 10):
                vis[ny, nx] = True
                q.append((nx, ny))
    a[vis, 3] = 0
    op = a[..., 3] > 0
    pad = np.pad(op, 1, constant_values=False)
    n = pad[0:-2, 1:-1].astype(np.int16) + pad[2:, 1:-1] + pad[1:-1, 0:-2] + pad[1:-1, 2:]
    a[op & (n == 0) & (mx <= 30), 3] = 0
    return a


def keep_blobs(mask: np.ndarray, keep: int = 8, min_frac: float = 0.008) -> np.ndarray:
    h, w = mask.shape
    seen = np.zeros_like(mask)
    comps = []
    for y in range(h):
        for x in range(w):
            if not mask[y, x] or seen[y, x]:
                continue
            q = deque([(x, y)])
            seen[y, x] = True
            cells = [(x, y)]
            while q:
                cx, cy = q.popleft()
                for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
                    if 0 <= nx < w and 0 <= ny < h and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        q.append((nx, ny))
                        cells.append((nx, ny))
            comps.append(cells)
    if not comps:
        return mask
    comps.sort(key=len, reverse=True)
    total = sum(len(c) for c in comps)
    out = np.zeros_like(mask)
    for i, cells in enumerate(comps):
        if i >= keep:
            break
        if i > 0 and len(cells) < max(4, int(total * min_frac)):
            break
        for x, y in cells:
            out[y, x] = True
    return out


def pixelize(path: Path, n: int = 64, nc: int = 28, pad: int = 2) -> np.ndarray:
    raw = np.array(Image.open(path).convert("RGBA"))
    a = kill_black(raw)
    a[..., 3] = np.where(a[..., 3] > 0, 255, 0).astype(np.uint8)
    mask = keep_blobs(a[..., 3] > 0)
    a[~mask, 3] = 0
    ys, xs = np.where(a[..., 3] > 0)
    if len(xs) < 20:
        raise RuntimeError("empty " + path.name)
    crop = a[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]
    ch, cw = crop.shape[:2]
    margin = 4
    side = max(ch, cw) + margin * 2
    canvas = np.zeros((side, side, 4), np.uint8)
    ox = (side - cw) // 2
    oy = (side - ch) // 2
    canvas[oy: oy + ch, ox: ox + cw] = crop

    inner = max(20, n - pad * 2)
    f = canvas.astype(np.float32) / 255.0
    pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1)
    H0 = pm.shape[0]
    k = H0 / float(inner)
    cs = np.pad(pm, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
    e = np.round(np.arange(inner + 1) * k).astype(int)
    s = cs[e[1:]][:, e[1:]] - cs[e[:-1]][:, e[1:]] - cs[e[1:]][:, e[:-1]] + cs[e[:-1]][:, e[:-1]]
    area = ((e[1:] - e[:-1])[:, None] * (e[1:] - e[:-1])[None, :])[..., None]
    outf = s / np.maximum(area, 1e-6)
    alpha = outf[..., 3]
    rgb2 = outf[..., :3] / np.maximum(alpha[..., None], 1e-6)
    core = np.zeros((inner, inner, 4), np.uint8)
    m = alpha >= 0.40
    core[m, :3] = np.clip(rgb2[m] * 255, 0, 255).astype(np.uint8)
    core[m, 3] = 255
    opaque = core[..., 3] > 0
    if opaque.any():
        qimg = Image.fromarray(core[..., :3], "RGB").quantize(
            nc, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
        ).convert("RGB")
        core[opaque, :3] = np.array(qimg)[opaque]
    res = np.zeros((n, n, 4), np.uint8)
    res[pad: pad + inner, pad: pad + inner] = core
    rgb = res[..., :3].astype(np.int16)
    near = (res[..., 3] > 0) & (rgb.max(-1) <= 10) & ((rgb.max(-1) - rgb.min(-1)) <= 6)
    res[near, 3] = 0
    return res


def neon_sheet(pixes):
    cols, rows, cell = 7, 3, 76
    sheet = Image.new("RGB", (cols * cell, rows * cell), (255, 40, 120))
    for i, pix in enumerate(pixes):
        im = Image.fromarray(pix).resize((64, 64), Image.NEAREST).convert("RGBA")
        bg = Image.new("RGBA", (72, 72), (255, 40, 120, 255))
        bg.paste(im, (4, 4), im)
        sheet.paste(bg.convert("RGB"), ((i % cols) * cell, (i // cols) * cell))
    return sheet


def main():
    for p in OUT.glob("*.png"):
        p.unlink()
    lines, pixes = [], []
    for prefix, fid, name in FOES:
        src = find_src(prefix)
        pix = pixelize(src)
        op = float((pix[..., 3] > 0).mean())
        Image.fromarray(pix).save(OUT / f"{fid}.png")
        Image.fromarray(pix).resize((256, 256), Image.NEAREST).save(OUT / f"{fid}_x4.png")
        lines.append(f"{fid}\t{name}")
        pixes.append(pix)
        print(f"{fid:16s} <- {src.name} opaque%{op*100:.1f}")
    (OUT / "catalog.txt").write_text("\n".join(lines), encoding="utf-8")
    for site, f in {"forge": "ore_golem", "archive": "cursed_tome", "market": "mimic_chest", "capital": "imp_trident"}.items():
        Image.open(OUT / f"{f}.png").save(OUT.parent / f"foe_{site}.png")
    neon_sheet(pixes).save(OUT / "_preview_neon.png")
    print("done", len(FOES))


if __name__ == "__main__":
    main()
