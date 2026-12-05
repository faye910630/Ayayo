# -*- coding: utf-8 -*-
"""Ayayo L2D PSD -> 120x120 pixel-art layered sprites."""
import sys, json
from pathlib import Path
import numpy as np
from PIL import Image
from psd_tools import PSDImage

SRC = Path(sys.argv[1]); OUT = Path(sys.argv[2]); OUT.mkdir(parents=True, exist_ok=True)
N = 120
VIEWS = [("01_正面.psd","front"),("02_右側視.psd","right"),("03_右45度.psd","right45"),
         ("04_左45度.psd","left45"),("05_左側視.psd","left"),("06_背面.psd","back")]
OUTLINE = np.array([28, 22, 34, 255], np.uint8)

def full(layer, size):
    img = np.zeros((size[1], size[0], 4), np.uint8)
    l, t, r, b = layer.bbox
    if r <= l: return img
    im = np.array(layer.topil().convert("RGBA"))
    img[t:t+im.shape[0], l:l+im.shape[1]] = im[:b-t, :r-l]
    return img

def over(dst, src):
    sa = src[..., 3:4] / 255.0; da = dst[..., 3:4] / 255.0
    oa = sa + da * (1 - sa)
    oc = (src[..., :3] * sa + dst[..., :3] * da * (1 - sa)) / np.maximum(oa, 1e-6)
    return np.concatenate([oc, oa * 255], -1).astype(np.uint8)

def comp(layers, size):
    acc = np.zeros((size[1], size[0], 4), np.uint8)
    for l in layers: acc = over(acc, l)
    return acc

def down(img, thr=0.45):
    """premultiplied box downscale + hard alpha"""
    f = img.astype(np.float32) / 255.0
    pm = np.concatenate([f[..., :3] * f[..., 3:4], f[..., 3:4]], -1)
    H = img.shape[0]; k = H / N
    out = np.zeros((N, N, 4), np.float32)
    # area average via cumulative sums
    cs = np.pad(pm, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
    e = np.round(np.arange(N + 1) * k).astype(int)
    y0, y1 = e[:-1], e[1:]
    s = cs[y1][:, e[1:]] - cs[y0][:, e[1:]] - cs[y1][:, e[:-1]] + cs[y0][:, e[:-1]]
    area = ((y1 - y0)[:, None] * (e[1:] - e[:-1])[None, :])[..., None]
    out = s / area
    a = out[..., 3]
    rgb = out[..., :3] / np.maximum(a[..., None], 1e-6)
    res = np.zeros((N, N, 4), np.uint8)
    m = a >= thr
    res[m, :3] = np.clip(rgb[m] * 255, 0, 255)
    res[m, 3] = 255
    return res

def shift(img, dx, dy):
    o = np.zeros_like(img)
    H, W = img.shape[:2]
    ys, yd = (slice(0, H - dy), slice(dy, H)) if dy >= 0 else (slice(-dy, H), slice(0, H + dy))
    xs, xd = (slice(0, W - dx), slice(dx, W)) if dx >= 0 else (slice(-dx, W), slice(0, W + dx))
    o[yd, xd] = img[ys, xs]; return o

def lover(dst, src):  # low-res hard over
    o = dst.copy(); m = src[..., 3] > 0; o[m] = src[m]; return o

def outline(sil):
    d = sil.copy()
    for dx, dy in ((1,0),(-1,0),(0,1),(0,-1)):
        d |= shift(sil.astype(np.uint8)[..., None], dx, dy)[..., 0] > 0
    img = np.zeros((N, N, 4), np.uint8); img[d & ~sil] = OUTLINE; return img

def get(psd, group, names=None):
    out = []
    for g in psd:
        if g.name == group:
            for l in g:
                if names is None or l.name in names: out.append(l)
    return out

all_out = {}
meta = {}
for fname, key in VIEWS:
    psd = PSDImage.open(SRC / fname); size = psd.size
    F = lambda layers: [full(l, size) for l in layers]
    back = key == "back"
    hair_back = F(get(psd, "後髮"))
    body_layers = get(psd, "身體") + get(psd, "手")
    eyes = [g for g in psd if g.name in ("右眼", "左眼")]
    iris_names = {"虹膜外圈", "虹膜", "虹膜亮部"} | {f"高光{i}" for i in range(1, 6)}
    lid_names = {"下眼皮", "眼線", "上眼皮"}
    L = {}
    # head base
    head_hi = F(get(psd, "臉部") + get(psd, "龍鱗"))
    white_hi = [full(l, size) for g in eyes for l in g if l.name == "眼白"]
    iris_hi = [full(l, size) for g in eyes for l in g if l.name in iris_names]
    lids_hi = [full(l, size) for g in eyes for l in g if l.name in lid_names]
    closed_hi = F(get(psd, "閉眼"))
    hair_hi = F(get(psd, "前髮") + get(psd, "龍角") + get(psd, "配件"))
    if back: head_hi = hair_back + head_hi
    L["head"] = down(comp(head_hi + white_hi, size), 0.5)
    iris = down(comp(iris_hi, size), 0.4) if iris_hi else None
    L["lids"] = down(comp(lids_hi, size), 0.33) if lids_hi else None
    L["closed"] = down(comp(closed_hi, size), 0.3) if closed_hi else None
    L["hair"] = down(comp(hair_hi, size), 0.5)
    # eye opening for iris clipping
    if iris is not None:
        opening = (down(comp(white_hi + iris_hi, size), 0.4)[..., 3] > 0)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                s = shift(iris, dx, dy); s[~opening] = 0
                L[f"iris_{dx+1}{dy+1}"] = s
    # closed eye: cover eye opening with skin under the closed line
    if L["closed"] is not None:
        skin_rows = L["head"][(L["head"][..., 3] > 0)]
        face = down(comp(F(get(psd, "臉部")), size), 0.5)
        fc = face[face[..., 3] > 0][:, :3]
        skin = np.median(fc, 0).astype(np.uint8) if len(fc) else np.array([240, 225, 225], np.uint8)
        c = np.zeros((N, N, 4), np.uint8)
        op = down(comp(white_hi + iris_hi + lids_hi, size), 0.4)[..., 3] > 0
        c[op, :3] = skin; c[op, 3] = 255
        L["closed"] = lover(c, L["closed"])
    # head outline (behind everything, moves with head)
    hsil = np.zeros((N, N), bool)
    for k2 in ("head", "lids", "hair"):
        if L.get(k2) is not None: hsil |= L[k2][..., 3] > 0
    L["head_outline"] = outline(hsil)

    # body frames: limbs from parts so we can animate
    def body_frame(mods):
        """mods: name -> (dx,dy) in low-res px"""
        acc = np.zeros((N, N, 4), np.uint8)
        layers = ([] if back else [("後髮", hair_back[0])]) + [(l.name, full(l, size)) for l in body_layers]
        for nm, hi in layers:
            lo = down(hi, 0.5)
            dx, dy = 0, 0
            for k3, v in mods.items():
                if nm.startswith(k3) or k3 in nm: dx, dy = v
            acc = lover(acc, shift(lo, dx, dy))
        return lover(outline(acc[..., 3] > 0), acc)
    L["body_idle"] = body_frame({})
    names = [l.name for l in body_layers]
    if key in ("right", "left", "right45", "left45", "front", "back"):
        sgn = 1 if key in ("right", "right45") else -1
        if key in ("front", "back"):
            # step in place: one leg up
            fr = [{"右腿": (0, -2), "右靴": (0, -2), "左手": (0, -1)}, {},
                  {"左腿": (0, -2), "左靴": (0, -2), "右手": (0, -1)}, {}]
        else:
            fr = [{"右腿": (2*sgn, 0), "右靴": (2*sgn, 0), "左腿": (-2*sgn, 0), "左靴": (-2*sgn, 0), "手": (-1*sgn, 0)},
                  {"右腿": (0, -1), "右靴": (0, -1)},
                  {"右腿": (-2*sgn, 0), "右靴": (-2*sgn, 0), "左腿": (2*sgn, 0), "左靴": (2*sgn, 0), "手": (1*sgn, 0)},
                  {"左腿": (0, -1), "左靴": (0, -1)}]
        for i, m in enumerate(fr): L[f"body_walk{i}"] = body_frame(m)
        if key in ("right", "left"):
            # climb: hands reach up / feet push, alternating
            cl = [{"手": (2*sgn, -6), "袖": (1*sgn, -2), "右靴": (1*sgn, -3), "右腿": (1*sgn, -3)},
                  {"手": (2*sgn, -3), "袖": (1*sgn, -1)},
                  {"手": (2*sgn, -1), "左靴": (1*sgn, -3), "左腿": (1*sgn, -3), "右靴": (0, 0)},
                  {"手": (2*sgn, -3), "袖": (1*sgn, -1)}]
            for i, m in enumerate(cl): L[f"body_climb{i}"] = body_frame(m)
    # save & preview composite
    d = OUT / key; d.mkdir(exist_ok=True)
    vm = {}
    for k4, img in L.items():
        if img is None: continue
        Image.fromarray(img).save(d / f"{k4}.png")
        all_out[(key, k4)] = img
    sil = L["body_idle"][..., 3] > 0
    ys, xs = np.where(sil | hsil)
    vm = {"left": int(xs.min()), "right": int(xs.max()), "top": int(ys.min()), "bottom": int(ys.max()),
          "hasEyes": iris is not None, "hasClosed": L["closed"] is not None,
          "eyeY": int(np.where(L["head"][..., 3] > 0)[0].mean()) if iris is None else int(np.where(iris[..., 3] > 0)[0].mean()),
          "eyeX": int(np.where(iris[..., 3] > 0)[1].mean()) if iris is not None else 60}
    meta[key] = vm
    print(key, vm, sorted(L))

json.dump(meta, open(OUT / "meta.json", "w"), indent=1)


# ---- 小遊戲用的 60px 整張圖（正面／左／右／背面） ----
(OUT / "mini").mkdir(exist_ok=True)
for fname, key in VIEWS:
    psd = PSDImage.open(SRC / fname); size = psd.size
    layers = [full(l, size) for g in psd if g.name != "閉眼" for l in (g if g.is_group() else [g]) if l.visible]
    hi = comp(layers, size)
    N0 = N; N = 60
    lo = down(hi, 0.5)
    lo = lover(outline(lo[..., 3] > 0), lo)
    N = N0
    Image.fromarray(lo).save(OUT / "mini" / f"{key}.png")
print("mini done")

# ---- shared palette quantization (pixel-art look) ----
NCOL = int(sys.argv[3]) if len(sys.argv) > 3 else 32
files = sorted(OUT.glob("*/*.png"))
px = np.concatenate([np.array(Image.open(f).convert("RGBA")).reshape(-1, 4) for f in files])
px = np.unique(px[px[:, 3] > 0][:, :3], axis=0)
strip = Image.fromarray(px.reshape(1, -1, 3).astype(np.uint8))
base = strip.quantize(NCOL - 4, method=Image.Quantize.MEDIANCUT)
cols = [tuple(c) for c in np.array(base.getpalette()[:3 * (NCOL - 4)]).reshape(-1, 3)]
p = px.astype(int)
def keep(mask):
    if mask.sum() > 0: cols.append(tuple(np.median(p[mask], 0).astype(int)))
keep((p[:, 0] > 150) & (p[:, 1] < 70) & (p[:, 2] < 80))                       # 亮紅（眼睛）
keep((p[:, 0] > 90) & (p[:, 0] <= 150) & (p[:, 1] < 50) & (p[:, 2] < 60))     # 暗紅
keep((p[:, 2] > p[:, 0] + 8) & (p[:, 0] > p[:, 1] + 5) & (p[:, 2] < 130))     # 龍角紫
keep((p[:, 0] > 200) & (p[:, 1] > 150) & (p[:, 1] < 200) & (p[:, 2] < 200))  # 腮紅粉
flat = [v for c in cols for v in c]
pal_img = Image.new("P", (1, 1)); pal_img.putpalette(flat + [0] * (768 - len(flat)))
print("palette", cols)
for f in files:
    im = Image.open(f).convert("RGBA"); a = np.array(im)[..., 3]
    q = np.array(im.convert("RGB").quantize(palette=pal_img, dither=Image.Dither.NONE).convert("RGB"))
    o = np.dstack([q, a]); o[a == 0] = 0
    Image.fromarray(o.astype(np.uint8)).save(f)
print("palette", NCOL)

# ---- despeckle: 去掉毛邊與雜點，讓色塊乾淨 ----
def despeckle(o, passes=2):
    o = o.copy()
    H, W = o.shape[:2]
    for _ in range(passes):
        a = o[..., 3] > 0
        rgb = o[..., :3].astype(np.int32)
        key = (rgb[..., 0] << 16) | (rgb[..., 1] << 8) | rgb[..., 2]
        key[~a] = -1
        pad = np.pad(key, 1, constant_values=-1)
        nb = np.stack([pad[1:-1, :-2], pad[1:-1, 2:], pad[:-2, 1:-1], pad[2:, 1:-1]], -1)
        same = (nb == key[..., None]).sum(-1)
        out = key.copy()
        ys, xs = np.where((same == 0))
        for y, x in zip(ys, xs):
            vals, cnt = np.unique(nb[y, x], return_counts=True)
            if key[y, x] < 0 or key[y, x] == OKEY: continue
            ok = vals >= 0
            vals, cnt = vals[ok], cnt[ok]
            if len(vals) == 0: continue
            i = cnt.argmax()
            if cnt[i] >= 2: out[y, x] = vals[i]   # 被同色包圍的孤點 → 改成鄰居色（含變透明）
        # 洞：透明但被 3+ 個同色包圍
        o2 = np.zeros_like(o)
        m = out >= 0
        o2[m, 0] = (out[m] >> 16) & 255; o2[m, 1] = (out[m] >> 8) & 255; o2[m, 2] = out[m] & 255; o2[m, 3] = 255
        o = o2
    return o

oq = np.array(Image.fromarray(OUTLINE[None, None, :3]).quantize(palette=pal_img, dither=Image.Dither.NONE).convert("RGB"))[0, 0].astype(int)
OKEY = (oq[0] << 16) | (oq[1] << 8) | oq[2]
KEEP_EYES = True
for f in files:
    if ("iris" in f.name and KEEP_EYES) or "outline" in f.name:
        continue   # 眼珠太小，保留細節
    im = np.array(Image.open(f).convert("RGBA"))
    Image.fromarray(despeckle(im)).save(f)
print("despeckled")
