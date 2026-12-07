# -*- coding: utf-8 -*-
"""Split turnaround PNGs into Live2D-style layered PSDs."""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt
from skimage.measure import label, regionprops
from skimage.morphology import binary_dilation, disk
from skimage.segmentation import watershed

ROOT = Path(__file__).resolve().parent
SRC = ROOT.parent / "turnaround"
OUT = ROOT
VIEWS = [
    ("01_正面.png", "01_正面.psd", "front"),
    ("02_右側視.png", "02_右側視.psd", "right"),
    ("03_右45度.png", "03_右45度.psd", "right45"),
    ("04_左45度.png", "04_左45度.psd", "left45"),
    ("05_左側視.png", "05_左側視.psd", "left"),
    ("06_背面.png", "06_背面.psd", "back"),
]


def side_of(x, cx, facing):
    if facing == "back":
        return "左" if x < cx else "右"
    return "右" if x < cx else "左"


def edt_idx(mask):
    _, inds = distance_transform_edt(~mask, return_indices=True)
    return inds


def circumcircle(x1, y1, x2, y2, x3, y3):
    d = 2 * (x1 * (y2 - y3) + x2 * (y3 - y1) + x3 * (y1 - y2))
    if abs(d) < 1e-3:
        return None
    ux = ((x1 * x1 + y1 * y1) * (y2 - y3) + (x2 * x2 + y2 * y2) * (y3 - y1) + (x3 * x3 + y3 * y3) * (y1 - y2)) / d
    uy = ((x1 * x1 + y1 * y1) * (x3 - x2) + (x2 * x2 + y2 * y2) * (x1 - x3) + (x3 * x3 + y3 * y3) * (x2 - x1)) / d
    r = float(np.hypot(ux - x1, uy - y1))
    return float(uy), float(ux), r


def group_side(blobs, kind, cx, facing, join=48):
    """Merge nearby fragments, then name by screen side."""
    blobs = sorted(blobs, key=lambda t: t[0])
    clusters = []
    for x, m in blobs:
        if clusters and abs(x - clusters[-1][0]) <= join:
            clusters[-1][1] |= m
            clusters[-1][0] = float(np.where(clusters[-1][1])[1].mean())
        else:
            clusters.append([float(x), m.copy()])
    used = set()
    out = []
    for x, m in clusters:
        name = side_of(x, cx, facing) + kind
        if name in used:
            name += "2"
        used.add(name)
        out.append((name, m))
    return out


class Split:
    def __init__(self, rgba, facing):
        self.rgba = rgba
        self.facing = facing
        self.H, self.W = rgba.shape[:2]
        self.r = rgba[:, :, 0].astype(np.int16)
        self.g = rgba[:, :, 1].astype(np.int16)
        self.b = rgba[:, :, 2].astype(np.int16)
        self.a = rgba[:, :, 3].astype(np.int16)
        self.op = self.a > 20
        self.soft = self.a > 0
        self.owned = np.zeros((self.H, self.W), bool)
        self.parts = {}
        self.extra = {}
        self.closed = {}
        self.eyes = []
        self.hair_over_eye = np.zeros((self.H, self.W), bool)
        ys, xs = np.where(self.op)
        self.cx = float(np.median(xs))
        self.y_top, self.y_bot = int(ys.min()), int(ys.max())
        self.neck = self._neck()
        self.head = np.zeros((self.H, self.W), bool)
        self.head[: self.neck + 1, :] = True
        self._classify()

    def _neck(self):
        span = max(1, self.y_bot - self.y_top)
        best = None
        y0 = self.y_top + int(0.34 * span)
        y1 = self.y_top + int(0.50 * span)
        for y in range(y0, y1):
            xs = np.where(self.op[y])[0]
            if len(xs) < 8:
                continue
            w = int(xs[-1] - xs[0])
            if best is None or w < best[0]:
                best = (w, y)
        return best[1] if best else self.y_top + int(0.42 * span)

    def _classify(self):
        r, g, b, op = self.r, self.g, self.b, self.op
        mx = np.maximum(np.maximum(r, g), b)
        self.red = (r > 70) & (r > g + 28) & (r > b + 22) & (g < 175) & op
        self.horn = (
            (mx > 35) & (mx < 140) & (r > 40) & (r < 115) & (g < r - 4) & (b > r + 4) & (b < r + 40) & (g > 18) & op & self.head
        )
        self.skin = (r > 168) & (g > 145) & (b > 135) & ((r - b) > 6) & (r + 2 >= g) & op & ~self.red
        self.hair = (
            (r > 140) & (g > 140) & (b > 145) & (np.abs(r - g) < 26) & (np.abs(r - b) < 36) & ((b + 16) >= r) & op & ~self.skin & ~self.red
        )
        self.dress = (
            (r > 32) & (r < 62) & (g > 28) & (g < 60) & (np.abs(r - g) <= 12) & (b >= r - 2) & (b <= r + 12) & (mx < 78) & op & ~self.horn
        )
        self.dark = (mx < 48) & op & ~self.red & ~self.horn & ~self.dress & ~self.hair & ~self.skin

    def claim(self, name, mask):
        mask = np.asarray(mask, bool) & self.soft & ~self.owned
        if not mask.any():
            self.parts.setdefault(name, np.zeros((self.H, self.W), bool))
            return self.parts[name]
        self.owned[mask] = True
        self.parts[name] = self.parts.get(name, np.zeros((self.H, self.W), bool)) | mask
        return self.parts[name]

    def put_extra(self, name, mask, color):
        mask = np.asarray(mask, bool) & (self.a > 230)
        if not np.any(mask):
            return
        img = self.extra.setdefault(name, np.zeros((self.H, self.W, 4), np.uint8))
        img[mask, 0] = color[0]
        img[mask, 1] = color[1]
        img[mask, 2] = color[2]
        img[mask, 3] = 255

    def _comps(self, mask, min_area=1):
        lab = label(mask, connectivity=2)
        return [p for p in regionprops(lab) if p.area >= min_area]

    def split_eyes(self):
        if self.facing == "back":
            return
        lab = label(self.red & self.head, connectivity=2)
        props = [p for p in regionprops(lab) if p.area >= 280 and p.centroid[0] < self.neck + 8]
        props.sort(key=lambda p: -p.area)
        # keep the big blobs (eyes), not scales
        eyes = [p for p in props if p.area >= 280][:2]
        eyes.sort(key=lambda p: p.centroid[1])
        yy, xx = np.mgrid[0 : self.H, 0 : self.W]
        for i, p in enumerate(eyes):
            comp = lab == p.label
            if len(eyes) == 2 and self.facing != "back":
                side = "右" if i == 0 else "左"
            else:
                side = side_of(p.centroid[1], self.cx, self.facing)
            key = f"{side}眼"
            iris_vis = comp & (self.r > 118)
            if iris_vis.sum() < 40:
                iris_vis = comp & (self.r > 90)
            ys, xs = np.where(iris_vis)
            if len(ys) < 20:
                self._eye_fallback(comp, key)
                continue
            # drop the upper quarter so the lid wing does not widen the circle
            y_cut = np.percentile(ys, 30)
            keep = ys >= y_cut
            ys, xs = ys[keep], xs[keep]
            if len(ys) < 10:
                self._eye_fallback(comp, key)
                continue
            i_l, i_r, i_b = np.argmin(xs), np.argmax(xs), np.argmax(ys)
            fit = circumcircle(xs[i_l], ys[i_l], xs[i_r], ys[i_r], xs[i_b], ys[i_b])
            if fit is None or fit[2] < 8 or fit[2] > 80:
                cy = float(np.median(ys))
                cx = float(np.median(xs))
                rad = float(np.percentile(np.hypot(ys - cy, xs - cx), 90))
            else:
                cy, cx, rad = fit
            rad = float(np.clip(rad * 1.16, 10, 70))
            dist = np.hypot(yy - cy, xx - cx)
            disk_m = dist <= rad
            region = dist <= rad * 1.28
            spec = (np.minimum(np.minimum(self.r, self.g), self.b) > 168) & region & self.op
            spec_lab = label(spec, connectivity=2)
            hi_masks = []
            for hp in regionprops(spec_lab):
                if hp.area < 6 or hp.area > 220:
                    continue
                hi_masks.append(spec_lab == hp.label)
            hi_masks.sort(key=lambda m: -m.sum())
            hi_union = np.zeros_like(self.op)
            for i, hm in enumerate(hi_masks[:6], start=1):
                self.claim(f"{key}_高光{i}", hm)
                hi_union |= self.parts[f"{key}_高光{i}"]
            dark_red = (self.r > 28) & (self.r < 145) & (self.r > self.g + 16) & (self.r > self.b + 12) & (self.g < 110) & self.op
            lower = dark_red & (yy > cy + rad * 0.62) & (np.abs(xx - cx) < rad * 0.55) & region & ~hi_union
            # keep the lower tip only, not a wide band
            if lower.sum() > 180:
                lower = lower & (yy > cy + rad * 0.82)
            self.claim(f"{key}_下眼皮", lower)
            lid = dark_red & (yy < cy + rad * 0.22) & region & ~hi_union & ~self.owned
            self.claim(f"{key}_上眼皮", lid)
            rest = comp & region & ~self.owned & ~hi_union
            # also red rim inside the circle that was not in the original component top
            rest |= (self.red & disk_m & ~self.owned & (yy >= cy - rad * 0.05))
            bands = {
                f"{key}_虹膜外圈": rest & (self.r < 125),
                f"{key}_虹膜": rest & (self.r >= 125) & (self.r < 200),
                f"{key}_虹膜亮部": rest & (self.r >= 200),
            }
            for n, m in bands.items():
                self.claim(n, m)
            line = self.dark & region & (dist < rad * 1.2) & ~self.owned
            self.claim(f"{key}_眼線", line)
            # visible sclera: light pixels inside the circle, not highlights, not hair-white outside red
            sclera = (np.minimum(self.r, self.g) > 185) & disk_m & self.op & ~self.owned & ~self.hair
            if 15 < sclera.sum() < 800:
                self.claim(f"{key}_眼白", sclera)
            else:
                self.parts.setdefault(f"{key}_眼白", np.zeros((self.H, self.W), bool))
            self.hair_over_eye |= self.hair & disk_m & ~self.owned
            self.eyes.append({"key": key, "cy": cy, "cx": cx, "rad": rad, "dist": dist, "disk": disk_m, "side": side})

    def _eye_fallback(self, comp, key):
        self.claim(f"{key}_眼珠", comp)

    def fill_eyes(self):
        for e in self.eyes:
            key, dist, rad = e["key"], e["dist"], e["rad"]
            disk_m = e["disk"]
            lid = self.parts.get(f"{key}_上眼皮", np.zeros((self.H, self.W), bool))
            line = self.parts.get(f"{key}_眼線", np.zeros((self.H, self.W), bool))
            low = self.parts.get(f"{key}_下眼皮", np.zeros((self.H, self.W), bool))
            occluder = (lid | line | low | (self.hair_over_eye & disk_m)) & disk_m
            vis = np.zeros((self.H, self.W), bool)
            for band, lo, hi in (
                (f"{key}_虹膜外圈", 0.58, 1.05),
                (f"{key}_虹膜", 0.30, 0.58),
                (f"{key}_虹膜亮部", 0.0, 0.30),
            ):
                band_m = self.parts.get(band, np.zeros((self.H, self.W), bool))
                vis |= band_m
                ring = disk_m & (dist >= lo * rad) & (dist < hi * rad)
                sample = band_m
                if sample.sum() < 8:
                    sample = ring & self.red & self.owned
                if sample.sum() < 4:
                    color = (150, 40, 40) if "亮" not in band else (230, 90, 80)
                else:
                    # prefer the upper edge of this band so the hidden top matches
                    sy = np.where(sample)[0]
                    top = sample & (np.arange(self.H)[:, None] <= np.percentile(sy, 45))
                    use = top if top.sum() >= 4 else sample
                    cols = self.rgba[use][:, :3]
                    color = tuple(int(v) for v in np.median(cols, axis=0))
                self.put_extra(band, ring & occluder & ~band_m, color)
            # sclera under the whole iris / lid, hidden by those layers
            cover = vis | lid | line | low | (self.hair_over_eye & disk_m)
            cover &= disk_m
            white = self.parts.get(f"{key}_眼白")
            if white is None:
                self.parts[f"{key}_眼白"] = np.zeros((self.H, self.W), bool)
                white = self.parts[f"{key}_眼白"]
            self.put_extra(f"{key}_眼白", cover & ~white, (252, 236, 234))
            self._paint_closed(e, lid | vis | line | low)

    def _paint_closed(self, e, shape):
        lid = self.parts.get(f"{e['key']}_上眼皮")
        src = lid if lid is not None and lid.sum() > 10 else shape
        cols = self.rgba[src][:, :3]
        fill = (88, 16, 20) if len(cols) == 0 else tuple(int(v) for v in np.median(cols, axis=0))
        outline = tuple(max(0, int(c * 0.35)) for c in fill)
        ys, xs = np.where(src)
        if len(xs) < 5:
            return
        i_l, i_r = int(np.argmin(xs)), int(np.argmax(xs))
        x1, y1 = float(xs[i_l]), float(ys[i_l])
        x2, y2 = float(xs[i_r]), float(ys[i_r])
        rad = e["rad"]
        cpx = (x1 + x2) / 2
        cpy = max(y1, y2) + rad * 0.55
        img = np.zeros((self.H, self.W, 4), np.uint8)
        body = np.zeros((self.H, self.W), bool)
        steps = 48
        for i in range(steps + 1):
            t = i / steps
            xt = (1 - t) ** 2 * x1 + 2 * (1 - t) * t * cpx + t ** 2 * x2
            yt = (1 - t) ** 2 * y1 + 2 * (1 - t) * t * cpy + t ** 2 * y2
            rr = 1.4 + np.sin(t * np.pi) * max(3.2, rad * 0.16)
            y0 = max(0, int(yt - rr - 1))
            y1b = min(self.H, int(yt + rr + 2))
            x0 = max(0, int(xt - rr - 1))
            x1b = min(self.W, int(xt + rr + 2))
            yy, xx = np.ogrid[y0:y1b, x0:x1b]
            body[y0:y1b, x0:x1b] |= (yy - yt) ** 2 + (xx - xt) ** 2 <= rr ** 2
        # small lower tick at the middle, matching the open eye's point
        ty, tx = int(cpy), int(cpx)
        if 0 <= ty < self.H:
            y2b = min(self.H, ty + int(rad * 0.35))
            body[ty:y2b, max(0, tx - 1) : min(self.W, tx + 2)] = True
        edge = binary_dilation(body, disk(1)) & ~body
        img[body, 0], img[body, 1], img[body, 2], img[body, 3] = fill[0], fill[1], fill[2], 255
        img[edge, 0], img[edge, 1], img[edge, 2], img[edge, 3] = outline[0], outline[1], outline[2], 255
        self.closed[f"{e['side']}閉眼"] = img

    def split_rest(self):
        # scales: leftover red in the head
        scales = self.red & self.head & ~self.owned
        blobs = []
        for p in self._comps(scales, 12):
            m = label(scales, connectivity=2) == p.label if False else None
        lab = label(scales, connectivity=2)
        side_masks = {}
        for p in regionprops(lab):
            if p.area < 12 or p.area > 500:
                continue
            m = lab == p.label
            s = side_of(p.centroid[1], self.cx, self.facing)
            side_masks.setdefault(s, np.zeros((self.H, self.W), bool))
            side_masks[s] |= m
        for s, m in side_masks.items():
            self.claim(f"{s}龍鱗", m)
        # mouth, conservative
        if self.facing != "back" and "臉" not in self.parts:
            pass
        face_preview = self.skin & self.head & ~self.owned
        if face_preview.any() and self.facing != "back":
            fys, fxs = np.where(face_preview)
            top, bot = np.percentile(fys, [55, 82])
            left, right = np.percentile(fxs, [38, 62])
            zone = (np.arange(self.H)[:, None] >= top) & (np.arange(self.H)[:, None] <= bot)
            zone = zone & (np.arange(self.W)[None, :] >= left) & (np.arange(self.W)[None, :] <= right)
            mouth = zone & self.op & ~self.owned & (self.r < 170) & (self.r > self.g) & (self.g < 150) & ~self.hair
            for p in self._comps(mouth, 6):
                if 6 <= p.area <= 80:
                    self.claim("嘴巴", lab_of(mouth, p))
                    break
        lab = label(self.horn & ~self.owned, connectivity=2)
        raw = []
        for p in regionprops(lab):
            if p.area < 1500:
                continue
            m = lab == p.label
            m = binary_dilation(m, disk(1)) & ~self.owned & self.head & (self.dark | self.horn | (self.a > 0))
            raw.append((float(np.where(m)[1].mean()), m))
        for name, m in group_side(raw, "龍角", self.cx, self.facing, join=80):
            self.claim(name, m)
        # beret
        head_dress = self.dress & self.head & ~self.owned
        berets = self._comps(head_dress, 400)
        if berets:
            berets.sort(key=lambda p: p.area, reverse=True)
            self.claim("貝雷帽", lab_of(head_dress, berets[0]))
        # heart
        light = (np.minimum(np.minimum(self.r, self.g), self.b) > 185) & ~self.owned & ~self.head
        y_lim = self.neck + int(0.30 * (self.y_bot - self.neck))
        light &= np.arange(self.H)[:, None] < y_lim
        for p in self._comps(light, 40):
            if p.area > 4000:
                continue
            if abs(p.centroid[1] - self.cx) > 90:
                continue
            self.claim("領口", lab_of(light, p))
            break
        # body skin: hands / thighs
        skin_b = self.skin & ~self.head & ~self.owned
        lab = label(skin_b, connectivity=2)
        hand_blobs, leg_blobs = [], []
        for p in regionprops(lab):
            if p.area < 12:
                continue
            m = lab == p.label
            ys, xs = np.where(m)
            yb = ys.max()
            x0, x1 = xs.min(), xs.max()
            below = self.dress[yb + 1 : min(self.H, yb + 36), x0 : x1 + 1]
            low = ys.mean() > self.neck + 0.50 * (self.y_bot - self.neck)
            if low and below.size and below.sum() > 25:
                leg_blobs.append((float(xs.mean()), m))
            else:
                hand_blobs.append((float(xs.mean()), m))
        for name, m in group_side(hand_blobs, "手", self.cx, self.facing, join=70):
            self.claim(name, m)
        for name, m in group_side(leg_blobs, "腿", self.cx, self.facing, join=36):
            self.claim(name, m)
        # boots: dress components in the lower body, not the main outfit
        body_dress = self.dress & ~self.head & ~self.owned
        lab = label(body_dress, connectivity=2)
        comps = [p for p in regionprops(lab) if p.area >= 200]
        comps.sort(key=lambda p: -p.area)
        boot_blobs = []
        main = None
        if comps:
            main = lab == comps[0].label
            for p in comps[1:]:
                if p.centroid[0] > self.neck + 0.45 * (self.y_bot - self.neck):
                    boot_blobs.append((float(p.centroid[1]), lab == p.label))
        for name, m in group_side(boot_blobs, "靴", self.cx, self.facing, join=36):
            self.claim(name, m)
        if main is None:
            main = np.zeros((self.H, self.W), bool)
        main = main & ~self.owned
        self._split_outfit(main)
        # face then bangs then back hair
        if self.facing != "back":
            self.claim("臉", self.skin & self.head & ~self.owned)
            face = self.parts.get("臉")
            hair_left = self.hair & ~self.owned
            bangs = np.zeros((self.H, self.W), bool)
            if face is not None and face.any():
                dist = distance_transform_edt(~face)
                fys, fxs = np.where(face)
                ft, fb = fys.min(), fys.max()
                fl, fr = fxs.min(), fxs.max()
                bangs = hair_left & (dist <= 14) & (np.arange(self.H)[:, None] <= fb - (fb - ft) * 0.12)
                bangs &= np.arange(self.W)[None, :] >= fl - 28
                bangs &= np.arange(self.W)[None, :] <= fr + 28
                bright = (np.minimum(np.minimum(self.r, self.g), self.b) > 220) & hair_left
                bright &= np.arange(self.H)[:, None] >= ft - 70
                bright &= np.arange(self.H)[:, None] <= ft + 36
                bright &= np.arange(self.W)[None, :] >= (fl + fr) / 2 - 70
                bright &= np.arange(self.W)[None, :] <= (fl + fr) / 2 + 70
                bangs |= bright
            bangs |= self.hair_over_eye & ~self.owned
            self.claim("瀏海", bangs)
        self.claim("後髮", self.hair & ~self.owned)
        self._nearest()
        self.fill_eyes()
        self._underlaps()

    def _split_outfit(self, main):
        if main.sum() < 500:
            self.claim("軀幹", main)
            return
        cx = int(round(self.cx))
        left = np.zeros_like(main)
        right = np.zeros_like(main)
        center = np.zeros_like(main)
        ys = np.where(main.any(axis=1))[0]
        cuts_l, cuts_r = {}, {}
        for y in ys:
            xs = np.where(main[y])[0]
            if len(xs) == 0:
                continue
            breaks = np.where(np.diff(xs) > 3)[0]
            runs, start = [], 0
            for b in list(breaks) + [len(xs) - 1]:
                runs.append(xs[start : b + 1])
                start = b + 1
            mid = [r for r in runs if r[0] <= cx <= r[-1]]
            if not mid:
                mid = [min(runs, key=lambda r: abs(float(r.mean()) - cx))]
            mid_x0, mid_x1 = int(mid[0][0]), int(mid[0][-1])
            sided = False
            for r in runs:
                if float(r.mean()) < cx - 8 and r[-1] <= mid_x0 + 1:
                    cuts_l[int(y)] = mid_x0
                    sided = True
                elif float(r.mean()) > cx + 8 and r[0] >= mid_x1 - 1:
                    cuts_r[int(y)] = mid_x1
                    sided = True
            if not sided and len(runs) == 1:
                center[y, xs] = True
        def smooth(cuts):
            if len(cuts) < 3:
                return cuts
            y0, y1 = min(cuts), max(cuts)
            idx = np.arange(y0, y1 + 1)
            src_y = np.array(sorted(cuts))
            src_x = np.array([cuts[int(y)] for y in src_y], float)
            filled = np.interp(idx, src_y, src_x)
            k = 11
            kernel = np.ones(k) / k
            padded = np.pad(filled, k // 2, mode="edge")
            filled = np.convolve(padded, kernel, mode="valid")
            return {int(y): int(x) for y, x in zip(idx, filled)}
        cuts_l, cuts_r = smooth(cuts_l), smooth(cuts_r)
        for y in ys:
            y = int(y)
            xs = np.where(main[y])[0]
            if y in cuts_l:
                left[y, xs[xs < cuts_l[y]]] = True
            if y in cuts_r:
                right[y, xs[xs > cuts_r[y]]] = True
            center[y, xs[(~left[y, xs]) & (~right[y, xs])]] = True
        center[left | right] = False
        sleeves = []
        if left.sum() > 400:
            sleeves.append((float(np.where(left)[1].mean()), left))
        else:
            center |= left
        if right.sum() > 400:
            sleeves.append((float(np.where(right)[1].mean()), right))
        else:
            center |= right
        rows = center.sum(axis=1)
        tys = np.where(rows > 0)[0]
        if len(tys) > 10:
            t0, t1 = int(tys[0]), int(tys[-1])
            search = range(t0 + int(0.28 * (t1 - t0)), t0 + int(0.62 * (t1 - t0)))
            waist = min(search, key=lambda y: int(rows[y]) if rows[y] else 10**9)
            skirt = center & (np.arange(self.H)[:, None] >= waist)
            upper = center & (np.arange(self.H)[:, None] < waist)
        else:
            skirt = np.zeros_like(center)
            upper = center
        self.claim("裙子", skirt)
        self.claim("軀幹", upper)
        for name, m in group_side(sleeves, "袖", self.cx, self.facing, join=30):
            self.claim(name, m)

    def _nearest(self):
        label_map = np.zeros((self.H, self.W), np.int16)
        names = [n for n, m in self.parts.items() if m.any()]
        for i, n in enumerate(names, start=1):
            label_map[self.parts[n]] = i
        unknown = self.soft & (label_map == 0)
        if not unknown.any() or not names:
            self.owned |= label_map > 0
            return
        dist, inds = distance_transform_edt(label_map == 0, return_indices=True)
        take = unknown & (dist <= 7)
        if take.any():
            label_map[take] = label_map[inds[0][take], inds[1][take]]
        still = self.soft & (label_map == 0)
        fallback = "後髮" if "後髮" in self.parts else names[0]
        if still.any() and fallback in names:
            label_map[still] = names.index(fallback) + 1
        for i, n in enumerate(names, start=1):
            self.parts[n] = label_map == i
        self.owned = label_map > 0

    def _underlaps(self):
        def add(dst, cover, radius):
            mask = self.parts.get(dst)
            if mask is None or mask.sum() < 20 or not np.any(cover):
                return
            zone = binary_dilation(mask, disk(radius)) & cover & ~mask & (self.a > 230)
            if not zone.any():
                return
            inds = edt_idx(mask)
            cols = self.rgba[inds[0][zone], inds[1][zone]]
            img = self.extra.setdefault(dst, np.zeros((self.H, self.W, 4), np.uint8))
            img[zone] = cols
            img[zone, 3] = 255

        eye_cover = np.zeros((self.H, self.W), bool)
        for n, m in self.parts.items():
            if "眼" in n and "閉" not in n:
                eye_cover |= m
        bangs = self.parts.get("瀏海", np.zeros((self.H, self.W), bool))
        hat = self.parts.get("貝雷帽", np.zeros((self.H, self.W), bool))
        torso = self.parts.get("軀幹", np.zeros((self.H, self.W), bool))
        skirt = self.parts.get("裙子", np.zeros((self.H, self.W), bool))
        sleeves = np.zeros((self.H, self.W), bool)
        hands = np.zeros((self.H, self.W), bool)
        boots = np.zeros((self.H, self.W), bool)
        legs = np.zeros((self.H, self.W), bool)
        for n, m in self.parts.items():
            if n.endswith("袖"):
                sleeves |= m
            elif n.endswith("手"):
                hands |= m
            elif n.endswith("靴"):
                boots |= m
            elif n.endswith("腿"):
                legs |= m
        if "臉" in self.parts and eye_cover.any():
            pale = self.parts["臉"] & (self.r > 190) & (self.g > 160)
            if pale.sum() > 30:
                color = tuple(int(v) for v in np.median(self.rgba[pale][:, :3], axis=0))
            else:
                color = (240, 220, 216)
            self.put_extra("臉", eye_cover & ~self.parts["臉"], color)
            add("臉", bangs, 12)
        if "後髮" in self.parts:
            add("後髮", (self.parts.get("臉", eye_cover) | hat | torso | bangs), 12)
        add("軀幹", sleeves, 12)
        for n in list(self.parts):
            if n.endswith("腿"):
                add(n, skirt | boots, 12)
            if n.endswith("袖"):
                add(n, hands, 8)

    def layer_rgba(self, key):
        img = np.zeros((self.H, self.W, 4), np.uint8)
        m = self.parts.get(key)
        if m is not None and m.any():
            img[m] = self.rgba[m]
        e = self.extra.get(key)
        if e is not None:
            em = (e[:, :, 3] > 0) & (img[:, :, 3] == 0)
            img[em] = e[em]
        return img

    def ordered_layers(self):
        seq = []

        def add(group, name, key, visible=True):
            img = None
            if key in self.closed:
                img = self.closed[key]
            elif key in self.parts or key in self.extra:
                img = self.layer_rgba(key)
            if img is None or img[:, :, 3].max() == 0:
                return
            seq.append((group, name, img, visible))

        add("後髮", "後髮", "後髮")
        for n in (
            "右腿", "左腿", "前腿", "後腿", "右腿2", "左腿2",
            "右靴", "左靴", "前靴", "後靴", "右靴2", "左靴2",
            "裙子", "軀幹",
        ):
            add("身體", n, n)
        for n in list(self.parts):
            if "袖" in n:
                add("身體", n, n)
        add("身體", "領口", "領口")
        for n in ("右手", "左手", "前手", "後手", "右手2", "左手2"):
            add("手", n, n)
        add("臉部", "臉", "臉")
        for n in ("右龍鱗", "左龍鱗"):
            add("龍鱗", n, n)
        add("臉部", "嘴巴", "嘴巴")
        for side in ("右", "左"):
            key = f"{side}眼"
            g = f"{side}眼"
            add(g, "眼白", f"{key}_眼白")
            add(g, "虹膜外圈", f"{key}_虹膜外圈")
            add(g, "虹膜", f"{key}_虹膜")
            add(g, "虹膜亮部", f"{key}_虹膜亮部")
            add(g, "眼珠", f"{key}_眼珠")
            his = sorted(k for k in self.parts if k.startswith(f"{key}_高光"))
            for k in his:
                add(g, k.split("_", 1)[1], k)
            add(g, "下眼皮", f"{key}_下眼皮")
            add(g, "眼線", f"{key}_眼線")
            add(g, "上眼皮", f"{key}_上眼皮")
        add("前髮", "瀏海", "瀏海")
        for n in ("右龍角", "左龍角"):
            add("龍角", n, n)
        add("配件", "貝雷帽", "貝雷帽")
        for n in ("右閉眼", "左閉眼"):
            add("閉眼", n, n, visible=False)
        return seq

    def composite(self, skip_groups=(), include_closed=False):
        out = np.zeros((self.H, self.W, 4), np.uint8)
        for g, n, img, vis in self.ordered_layers():
            if g in skip_groups:
                continue
            if (not vis) and not include_closed:
                continue
            if include_closed and g != "閉眼" and not vis:
                continue
            out = over(out, img)
        return out


def lab_of(mask, prop):
    return label(mask, connectivity=2) == prop.label


def over(dst, src):
    s = src.astype(np.float32)
    d = dst.astype(np.float32)
    sa = s[:, :, 3:4] / 255.0
    da = d[:, :, 3:4] / 255.0
    oa = sa + da * (1.0 - sa)
    rgb = s[:, :, :3] * sa + d[:, :, :3] * da * (1.0 - sa)
    out = np.zeros_like(s)
    m = oa[:, :, 0] > 1e-4
    out[m, :3] = rgb[m] / oa[m]
    out[:, :, 3] = np.clip(oa[:, :, 0] * 255.0, 0, 255)
    return out.astype(np.uint8)


def save_psd(seq, size, path):
    from psd_tools import PSDImage

    psd = PSDImage.new("RGBA", size)
    groups = {}
    for g, name, img, vis in seq:
        if g not in groups:
            groups[g] = psd.create_group(name=g)
            groups[g].name = g
        a = img[:, :, 3]
        ys, xs = np.where(a > 0)
        y0, y1 = int(ys.min()), int(ys.max()) + 1
        x0, x1 = int(xs.min()), int(xs.max()) + 1
        layer = groups[g].create_pixel_layer(Image.fromarray(img[y0:y1, x0:x1]), name=name, top=y0, left=x0)
        layer.name = name
        layer.visible = vis
        if not vis:
            groups[g].visible = False
    psd.save(path)


def tint(split):
    colors = {}
    rng = np.random.default_rng(3)
    img = np.zeros((split.H, split.W, 4), np.uint8)
    img[:, :, 0] = 255
    img[:, :, 2] = 180
    img[:, :, 3] = 255
    for n, m in split.parts.items():
        if not m.any():
            continue
        if n not in colors:
            colors[n] = rng.integers(40, 230, size=3)
        img[m, :3] = colors[n]
        img[m, 3] = 255
    return img, colors


def process(png, psd_name, facing, write_psd):
    rgba = np.array(Image.open(SRC / png).convert("RGBA"))
    sp = Split(rgba, facing)
    sp.split_eyes()
    sp.split_rest()
    counts = {n: int(m.sum()) for n, m in sp.parts.items() if m.any()}
    print(png, "neck", sp.neck, "parts", counts)
    print("  closed", list(sp.closed), "eyes", [(e["key"], round(e["rad"], 1)) for e in sp.eyes])
    comp = sp.composite()
    diff = np.abs(comp.astype(np.int16) - rgba.astype(np.int16))
    solid = rgba[:, :, 3] > 200
    print("  maxdiff", int(diff[solid].max()) if solid.any() else 0, "meandiff", float(diff[solid].mean()) if solid.any() else 0)
    prev = OUT / "_preview"
    prev.mkdir(parents=True, exist_ok=True)
    tinted, _ = tint(sp)
    Image.fromarray(tinted).save(prev / (Path(png).stem + "_label.png"))
    # eye zooms
    if sp.eyes:
        tiles = []
        closed_comp = sp.composite(skip_groups={"右眼", "左眼"}, include_closed=True)
        for e in sp.eyes:
            x0 = max(0, int(e["cx"] - e["rad"] * 2.2))
            x1 = min(sp.W, int(e["cx"] + e["rad"] * 2.2))
            y0 = max(0, int(e["cy"] - e["rad"] * 2.0))
            y1 = min(sp.H, int(e["cy"] + e["rad"] * 2.2))
            def crop(im, box=(x0, y0, x1, y1)):
                c = im[box[1] : box[3], box[0] : box[2]]
                return np.array(Image.fromarray(c).resize((c.shape[1] * 4, c.shape[0] * 4), Image.Resampling.NEAREST))
            tiles.append(crop(rgba))
            tiles.append(crop(comp))
            tiles.append(crop(closed_comp))
        # pad
        h = max(t.shape[0] for t in tiles)
        row = []
        for t in tiles:
            if t.shape[0] < h:
                pad = np.zeros((h - t.shape[0], t.shape[1], 4), np.uint8)
                t = np.vstack([t, pad])
            row.append(t)
        Image.fromarray(np.hstack(row)).save(prev / (Path(png).stem + "_eyes.png"))
    if write_psd:
        seq = sp.ordered_layers()
        save_psd(seq, (sp.W, sp.H), OUT / psd_name)
        print("  saved", psd_name, "layers", len(seq))
    return sp


def main():
    write = "psd" in sys.argv
    only = None
    for a in sys.argv[1:]:
        if a.endswith(".png"):
            only = a
    OUT.mkdir(parents=True, exist_ok=True)
    for png, psd, facing in VIEWS:
        if only and png != only:
            continue
        process(png, psd, facing, write)


if __name__ == "__main__":
    main()
