# -*- coding: utf-8 -*-
"""怪物表等寬裁切 → 粗點陣（少色、內縮邊距，避免裁切感）。"""
from pathlib import Path
import numpy as np
from PIL import Image

REPO = Path(__file__).resolve().parents[2]
SRC = REPO / "moster" / "_sheet.png"
MOSTER = REPO / "moster"
OUT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "Ayayo" / "battle" / "foes"
OUT.mkdir(parents=True, exist_ok=True)
FOE_FILES = [
    ("01_ember_slime", "lava_slime"),
    ("02_horned_slime", "horn_slime"),
    ("03_winged_eye", "wing_eye"),
    ("04_flame_spirit", "flame_wisp"),
    ("05_halo_ghost", "veil_shade"),
    ("06_candle_monster", "candle_fiend"),
    ("07_dark_rabbit", "ash_hare"),
    ("08_white_rabbit", "bone_hare"),
    ("09_lava_wolf", "cinder_wolf"),
    ("10_white_mane_wolf", "pale_wolf"),
    ("11_chained_worm", "chain_beast"),
    ("12_crystal_golem", "ore_golem"),
    ("13_mimic", "mimic_chest"),
    ("14_cursed_book", "cursed_tome"),
    ("15_reaper", "scythe_wraith"),
    ("16_crystal", "blood_shard"),
    ("17_eye_sigil", "eye_amulet"),
    ("18_trident_imp", "imp_trident"),
    ("19_hydra", "twin_serpent"),
    ("20_winged_chimera", "chain_baphomet"),
    ("21_demon_queen", "hell_empress"),
]

ROW_NAMES = [
    ["lava_slime", "horn_slime", "wing_eye", "flame_wisp", "veil_shade", "candle_fiend"],
    ["ash_hare", "bone_hare", "cinder_wolf", "pale_wolf", "chain_beast", "ore_golem"],
    ["mimic_chest", "cursed_tome", "scythe_wraith", "blood_shard", "eye_amulet"],
    ["imp_trident", "twin_serpent", "chain_baphomet", "hell_empress"],
]
ROW_BANDS = [(8, 128), (128, 248), (248, 368), (368, 545)]

DISPLAY = {
    "lava_slime": "業火黏漿", "horn_slime": "角刺黏漿", "wing_eye": "翼眼魔",
    "flame_wisp": "業火精靈", "veil_shade": "屍帷幽影", "candle_fiend": "燭台惡靈",
    "ash_hare": "灰燼魔兔", "bone_hare": "白骨魔兔", "cinder_wolf": "餘燼狼",
    "pale_wolf": "蒼焰狼", "chain_beast": "鎖縛獸", "ore_golem": "業火礦傀",
    "mimic_chest": "噬金寶箱", "cursed_tome": "咒眼禁書", "scythe_wraith": "鐮影使者",
    "blood_shard": "血晶魔核", "eye_amulet": "邪眼護符", "imp_trident": "三叉小惡魔",
    "twin_serpent": "雙頭獄蛇", "chain_baphomet": "鎖鍊巴風特", "hell_empress": "獄炎女皇",
}
SITE_MAP = {"forge": "ore_golem", "archive": "cursed_tome", "market": "mimic_chest"}


def pixelize(rgba: np.ndarray, n: int = 40, nc: int = 18, pad: int = 3) -> np.ndarray:
    a = rgba.copy()
    rgb = a[..., :3].astype(np.int16)
    near = (rgb.max(axis=-1) < 14) | (a[..., 3] < 8)
    a[near, 3] = 0
    ys, xs = np.where(a[..., 3] > 16)
    if len(xs) == 0:
        return np.zeros((n, n, 4), np.uint8)
    crop = a[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]
    ch, cw = crop.shape[:2]
    # 內縮邊：畫布比內容大，放大後不會貼邊被裁
    inner = max(8, n - pad * 2)
    side = max(ch, cw)
    canvas = np.zeros((side, side, 4), np.uint8)
    ox = (side - cw) // 2
    oy = (side - ch) // 2
    canvas[oy: oy + ch, ox: ox + cw] = crop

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
    m = alpha >= 0.32
    core[m, :3] = np.clip(rgb2[m] * 255, 0, 255).astype(np.uint8)
    core[m, 3] = 255
    opaque = core[..., 3] > 0
    if opaque.any():
        q = Image.fromarray(core[..., :3], "RGB").quantize(
            nc, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
        ).convert("RGB")
        core[opaque, :3] = np.array(q)[opaque]

    res = np.zeros((n, n, 4), np.uint8)
    res[pad: pad + inner, pad: pad + inner] = core
    return res


def find_moster(prefix: str) -> Path:
    hits = [p for p in MOSTER.glob("*.png") if p.name.startswith(prefix)]
    if not hits:
        raise FileNotFoundError(prefix)
    return hits[0]


def save_foe(name: str, crop: np.ndarray, size_note: str) -> None:
    pix = pixelize(crop, 40, 18, pad=3)
    Image.fromarray(pix).save(OUT / f"{name}.png")
    Image.fromarray(pix).resize((160, 160), Image.NEAREST).save(OUT / f"{name}_x4.png")
    print(name, size_note)


def main():
    if SRC.exists():
        im = Image.open(SRC).convert("RGBA")
        orig = np.array(im)
        h, w = orig.shape[:2]
        sources = []
        for (y0, y1), names in zip(ROW_BANDS, ROW_NAMES):
            n = len(names)
            cell = w / n
            for i, name in enumerate(names):
                # 格內再縮，避免吃鄰居／貼邊
                inset = max(6, int(cell * 0.04))
                x0 = int(round(i * cell + inset))
                x1 = int(round((i + 1) * cell - inset))
                crop = orig[y0:y1, max(0, x0): min(w, x1)].copy()
                sources.append((name, crop, f"{x1 - x0} x {y1 - y0}"))
    else:
        sources = []
        for prefix, name in FOE_FILES:
            src = find_moster(prefix)
            crop = np.array(Image.open(src).convert("RGBA"))
            sources.append((name, crop, src.name))

    for p in OUT.glob("*.png"):
        p.unlink()
    for name, crop, note in sources:
        save_foe(name, crop, note)

    for site, name in SITE_MAP.items():
        Image.open(OUT / f"{name}.png").save(OUT.parent / f"foe_{site}.png")

    (OUT / "catalog.txt").write_text(
        "\n".join(f"{k}\t{v}" for k, v in DISPLAY.items()), encoding="utf-8"
    )
    print("done", sum(len(r) for r in ROW_NAMES))


if __name__ == "__main__":
    main()
