# -*- coding: utf-8 -*-
"""從 Unity Resources 合成桌寵用完整幀（body+head+hair）。"""
from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
RES = HERE.parent / "Assets" / "Resources" / "Ayayo"
OUT = HERE / "cache"


def layer(view: str, name: str) -> Image.Image | None:
    p = RES / view / f"{name}.png"
    if not p.exists():
        return None
    return Image.open(p).convert("RGBA")


def compose(view: str, body: str) -> Image.Image:
    canvas = Image.new("RGBA", (120, 120), (0, 0, 0, 0))
    for name in ("head_outline", body, "head", "iris_11", "lids", "hair"):
        if name == body:
            im = layer(view, body) or layer(view, "body_idle")
        else:
            im = layer(view, name)
        if im is None:
            continue
        canvas = Image.alpha_composite(canvas, im)
    return canvas


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    views = ["front", "left", "right", "back", "left45", "right45"]
    bodies = ["body_idle"] + [f"body_walk{i}" for i in range(4)]
    for v in views:
        for b in bodies:
            im = compose(v, b)
            im.save(OUT / f"{v}_{b}.png")
        # mini fallback
        mini = RES / "mini" / f"{v}.png"
        if mini.exists():
            Image.open(mini).convert("RGBA").resize((120, 120), Image.NEAREST).save(OUT / f"{v}_mini.png")
    print("baked", len(list(OUT.glob('*.png'))), "->", OUT)


if __name__ == "__main__":
    main()
