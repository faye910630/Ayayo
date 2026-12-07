# -*- coding: utf-8 -*-
"""重做戰鬥背景（無人物）＋怪物硬點陣化。"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageEnhance, ImageFilter

REPO = Path(__file__).resolve().parents[2]
ROOT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "Ayayo" / "battle"
FOES = ROOT / "foes"
SHEET = REPO / "moster" / "_sheet.png"
HELL = ROOT / "_stage_hi.png"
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
SITE = {"forge": "ore_golem", "archive": "cursed_tome", "market": "mimic_chest"}


def hard_pixel(rgba: np.ndarray, n: int = 48, nc: int = 16) -> np.ndarray:
    a = rgba.copy()
    rgb = a[..., :3].astype(np.int16)
    # 近黑透明
    a[(rgb.max(-1) < 16) | (a[..., 3] < 10), 3] = 0
    ys, xs = np.where(a[..., 3] > 20)
    if len(xs) == 0:
        return np.zeros((n, n, 4), np.uint8)
    crop = a[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]
    # 對比
    pil = Image.fromarray(crop, "RGBA")
    rgb_img = Image.new("RGB", pil.size, (0, 0, 0))
    rgb_img.paste(pil, mask=pil.split()[-1])
    rgb_img = ImageEnhance.Contrast(rgb_img).enhance(1.25)
    rgb_img = ImageEnhance.Color(rgb_img).enhance(1.1)
    arr = np.array(pil)
    arr[..., :3] = np.array(rgb_img)
    # 正方形腳底對齊
    ch, cw = arr.shape[:2]
    side = max(ch, cw)
    canvas = np.zeros((side, side, 4), np.uint8)
    ox = (side - cw) // 2
    oy = side - ch
    canvas[oy: oy + ch, ox: ox + cw] = arr
    # nearest 縮到 n（硬點陣）
    small = Image.fromarray(canvas, "RGBA").resize((n, n), Image.NEAREST)
    res = np.array(small)
    opaque = res[..., 3] > 40
    res[~opaque, 3] = 0
    if opaque.any():
        q = Image.fromarray(res[..., :3], "RGB").quantize(
            nc, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
        ).convert("RGB")
        res[opaque, :3] = np.array(q)[opaque]
        res[opaque, 3] = 255
    return res


def make_arena():
    """純熔岩洞窟戰場，160×90，無人物。"""
    w, h = 160, 90
    # 若有地獄參考，先縮成點陣再當色票／遠景
    base = np.zeros((h, w, 4), np.uint8)
    if HELL.exists():
        ref = Image.open(HELL).convert("RGB")
        ref = ImageEnhance.Contrast(ref).enhance(1.2)
        ref = ref.resize((w, h), Image.NEAREST)
        # 再硬量化
        q = ref.quantize(20, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
        base[..., :3] = np.array(q)
        base[..., 3] = 255
        # 抹掉可能的亮塊中心人物感：強化岩＋熔岩結構重繪覆蓋
    deep = (9, 1, 0)
    rock = (31, 14, 32)
    rock2 = (61, 29, 53)
    lava = (224, 80, 24)
    lavaH = (255, 200, 80)
    ember = (154, 59, 57)
    out = np.zeros((h, w, 4), np.uint8)
    out[..., 3] = 255
    for y in range(h):
        for x in range(w):
            # 遠景：參考色混一點
            if base[..., 3].any():
                br, bg, bb = base[y, x, :3]
                # 壓暗
                c = (max(0, br // 3), max(0, bg // 4), max(0, bb // 3))
            else:
                c = deep
            gy = y / (h - 1)
            if y < 22:
                spike = ((x + y * 3) % 15) < 3 and y > 3 + (x * 3) % 7
                c = rock2 if spike else (deep if y < 8 else rock)
            elif y > 68:
                c = rock2 if ((x + y) & 3) == 0 else rock
                if y > 80:
                    c = deep
            else:
                # 熔岩河
                cx = (x - 80) / 55.0
                cy = (y - 50) / 18.0
                d = cx * cx + cy * cy
                if d < 0.4:
                    c = lavaH
                elif d < 0.9:
                    c = lava
                elif d < 1.35:
                    c = ember
                else:
                    c = rock2 if ((x ^ y) & 7) == 0 else rock
            # 左右岩柱
            if x < 8 or x > 151:
                c = rock2 if (y & 2) == 0 else deep
            if (x < 16 or x > 143) and 18 < y < 70 and ((x + y // 2) % 4) < 2:
                c = rock2
            # 結晶
            if (x, y) in ((40, 55), (41, 54), (42, 55), (118, 52), (119, 51), (120, 52)):
                c = lavaH
            out[y, x, :3] = c
    # NEAREST 再壓一次色階
    im = Image.fromarray(out, "RGBA")
    q = im.convert("RGB").quantize(18, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    final = np.array(im)
    final[..., :3] = np.array(q)
    Image.fromarray(final).save(ROOT / "stage.png")
    Image.fromarray(final).resize((480, 270), Image.NEAREST).save(ROOT / "stage_x3.png")
    print("wrote stage", final.shape)


def find_moster(prefix: str) -> Path:
    hits = [p for p in (REPO / "moster").glob("*.png") if p.name.startswith(prefix)]
    if not hits:
        raise FileNotFoundError(prefix)
    return hits[0]


def save_foe(name: str, crop: np.ndarray) -> None:
    pix = hard_pixel(crop, 48, 14)
    Image.fromarray(pix).save(FOES / f"{name}.png")
    Image.fromarray(pix).resize((192, 192), Image.NEAREST).save(FOES / f"{name}_x4.png")
    print(name, pix.shape)


def make_foes():
    FOES.mkdir(parents=True, exist_ok=True)
    if SHEET.exists():
        im = Image.open(SHEET).convert("RGBA")
        orig = np.array(im)
        h, w = orig.shape[:2]
        sources = []
        for (y0, y1), names in zip(ROW_BANDS, ROW_NAMES):
            n = len(names)
            cell = w / n
            for i, name in enumerate(names):
                x0 = int(round(i * cell + 4))
                x1 = int(round((i + 1) * cell - 4))
                crop = orig[y0:y1, max(0, x0): min(w, x1)].copy()
                sources.append((name, crop))
    else:
        sources = []
        for prefix, name in FOE_FILES:
            crop = np.array(Image.open(find_moster(prefix)).convert("RGBA"))
            sources.append((name, crop))
    for p in FOES.glob("*.png"):
        p.unlink()
    for name, crop in sources:
        save_foe(name, crop)
    for site, name in SITE.items():
        Image.open(FOES / f"{name}.png").save(ROOT / f"foe_{site}.png")
        print("alias", site, name)


if __name__ == "__main__":
    make_arena()
    make_foes()
    print("done")
