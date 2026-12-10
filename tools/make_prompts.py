"""Draws the button prompt pictures into one atlas, Gamepad_Prompts.png, and writes Game/PromptAtlas.g.cs (each picture's rectangle).

The game's fonts cover ASCII and a few marks only, so PlayStation's Cross, Circle, Square and Triangle cannot be drawn as text: the prompts are
pictures, drawn here with the game's own font for the letters (Exo 2 Bold, SIL Open Font Licence, from the Kenshi folder; DejaVu Sans Bold
otherwise). Every cell is drawn at 4x and box-filtered down, so the edges stay clean at 1080p and 4K.

    python3 tools/make_prompts.py [--font PATH] [--preview PATH]
"""
import argparse
import math
import pathlib

from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
CELL = 64
SS = 4
COLUMNS = 8
FONTS = [
    pathlib.Path("/mnt/e/SteamLibrary/steamapps/common/Kenshi/data/gui/fonts/Exo2-Bold.ttf"),
    pathlib.Path("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"),
]

INK = (236, 230, 214, 255)          # the game's parchment white
BODY = (34, 31, 28, 235)            # a dark button body
RIM = (120, 108, 90, 255)
XB = {"a": (93, 187, 63), "b": (224, 75, 58), "x": (60, 141, 219), "y": (232, 197, 71)}
PS = {"cross": (124, 178, 232), "circle": (232, 101, 106), "square": (215, 139, 196), "triangle": (63, 197, 154)}


def font(path, px):
    return ImageFont.truetype(str(path), px)


def text_centre(d, box, s, fnt, fill):
    l, t, r, b = d.textbbox((0, 0), s, font=fnt)
    w, h = r - l, b - t
    x0, y0, x1, y1 = box
    d.text(((x0 + x1 - w) / 2 - l, (y0 + y1 - h) / 2 - t), s, font=fnt, fill=fill)


def disc(d, c, r, fill, rim, width):
    d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=fill, outline=rim, width=width)


def cell():
    return Image.new("RGBA", (CELL * SS, CELL * SS), (0, 0, 0, 0))


def face_letter(letter, colour, fpath):
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS; c = (S / 2, S / 2)
    disc(d, c, S * 0.46, BODY, colour + (255,), int(S * 0.06))
    text_centre(d, (0, 0, S, S), letter.upper(), font(fpath, int(S * 0.52)), colour + (255,))
    return im


def face_shape(shape, colour):
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS; c = (S / 2, S / 2); col = colour + (255,)
    disc(d, c, S * 0.46, BODY, RIM, int(S * 0.04))
    w = int(S * 0.075); r = S * 0.2
    if shape == "cross":
        d.line((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=col, width=w)
        d.line((c[0] - r, c[1] + r, c[0] + r, c[1] - r), fill=col, width=w)
    elif shape == "circle":
        d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), outline=col, width=w)
    elif shape == "square":
        d.rectangle((c[0] - r * 0.95, c[1] - r * 0.95, c[0] + r * 0.95, c[1] + r * 0.95), outline=col, width=w)
    elif shape == "triangle":
        h = r * 1.15
        pts = [(c[0], c[1] - h), (c[0] + h * 0.98, c[1] + h * 0.62), (c[0] - h * 0.98, c[1] + h * 0.62)]
        d.line(pts + [pts[0]], fill=col, width=w, joint="curve")
    return im


def shoulder(label, trigger, fpath):
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS
    x0, x1 = S * 0.06, S * 0.94
    if trigger:
        y0, y1 = S * 0.12, S * 0.88
        d.rounded_rectangle((x0, y0, x1, y1), radius=S * 0.22, fill=BODY, outline=RIM, width=int(S * 0.045))
        d.rectangle((x0 + S * 0.05, y1 - S * 0.16, x1 - S * 0.05, y1 - S * 0.1), fill=RIM)
    else:
        y0, y1 = S * 0.24, S * 0.76
        d.rounded_rectangle((x0, y0, x1, y1), radius=S * 0.2, fill=BODY, outline=RIM, width=int(S * 0.045))
    text_centre(d, (x0, y0, x1, y1 - (S * 0.08 if trigger else 0)), label, font(fpath, int(S * 0.36)), INK)
    return im


def stick(label, fpath):
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS; c = (S / 2, S / 2)
    disc(d, c, S * 0.46, BODY, RIM, int(S * 0.04))
    disc(d, c, S * 0.3, (60, 55, 49, 255), RIM, int(S * 0.03))
    text_centre(d, (0, 0, S, S), label, font(fpath, int(S * 0.3 if len(label) > 1 else S * 0.4)), INK)
    return im


def stick_move(label, fpath):
    im = stick(label, fpath); d = ImageDraw.Draw(im); S = CELL * SS; c = (S / 2, S / 2)
    a = S * 0.42; t = S * 0.06
    for dx, dy in ((0, -1), (0, 1), (-1, 0), (1, 0)):
        tip = (c[0] + dx * a, c[1] + dy * a)
        base = (c[0] + dx * (a - t * 1.6), c[1] + dy * (a - t * 1.6))
        px, py = -dy * t, dx * t
        d.polygon([tip, (base[0] + px, base[1] + py), (base[0] - px, base[1] - py)], fill=INK)
    return im


def dpad(which):
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS; c = S / 2
    arm, half = S * 0.44, S * 0.15
    body = [(c - half, c - arm), (c + half, c - arm), (c + half, c - half), (c + arm, c - half), (c + arm, c + half), (c + half, c + half),
            (c + half, c + arm), (c - half, c + arm), (c - half, c + half), (c - arm, c + half), (c - arm, c - half), (c - half, c - half)]
    d.polygon(body, fill=BODY, outline=RIM, width=int(S * 0.035))
    lit = {"up": (0, -1), "down": (0, 1), "left": (-1, 0), "right": (1, 0)}
    for name, (dx, dy) in lit.items():
        on = which in (name, "all")
        col = INK if on else (95, 88, 78, 255)
        tip = (c + dx * arm * 0.82, c + dy * arm * 0.82)
        base = (c + dx * arm * 0.42, c + dy * arm * 0.42)
        px, py = -dy * half * 0.62, dx * half * 0.62
        d.polygon([tip, (base[0] + px, base[1] + py), (base[0] - px, base[1] - py)], fill=col)
    return im


def small_button(kind):
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS; c = (S / 2, S / 2)
    if kind == "touchpad":
        d.rounded_rectangle((S * 0.06, S * 0.22, S * 0.94, S * 0.78), radius=S * 0.12, fill=BODY, outline=RIM, width=int(S * 0.045))
        d.ellipse((c[0] - S * 0.06, c[1] - S * 0.06, c[0] + S * 0.06, c[1] + S * 0.06), fill=INK)
        return im
    disc(d, c, S * 0.4, BODY, RIM, int(S * 0.04))
    w = int(S * 0.045)
    if kind in ("menu", "options"):
        for k in (-1, 0, 1):
            y = c[1] + k * S * 0.11
            d.line((c[0] - S * 0.16, y, c[0] + S * 0.16, y), fill=INK, width=w)
    elif kind == "view":
        d.rectangle((c[0] - S * 0.17, c[1] - S * 0.13, c[0] + S * 0.05, c[1] + S * 0.05), outline=INK, width=w)
        d.rectangle((c[0] - S * 0.05, c[1] - S * 0.03, c[0] + S * 0.17, c[1] + S * 0.15), fill=BODY, outline=INK, width=w)
    elif kind == "create":
        for k in (-1, 0, 1):
            x = c[0] + k * S * 0.08
            d.line((x, c[1] - S * 0.17, x, c[1] + S * 0.17), fill=INK, width=w)
    return im


def pointer():
    """The pad's pointer, drawn by the overlay when the game shows only the OS cursor (VirtualCursor with Hardware mouse on)."""
    im = cell(); d = ImageDraw.Draw(im); S = CELL * SS
    pts = [(S * 0.12, S * 0.08), (S * 0.12, S * 0.86), (S * 0.32, S * 0.66), (S * 0.47, S * 0.95), (S * 0.6, S * 0.89),
           (S * 0.45, S * 0.6), (S * 0.74, S * 0.6)]
    d.polygon(pts, fill=(20, 18, 16, 255))
    inner = [(x * 0.84 + S * 0.035, y * 0.84 + S * 0.05) for x, y in pts]
    d.polygon(inner, fill=INK)
    return im


def build(fpath):
    cells = []
    for k, col in XB.items():
        cells.append((f"xb.{k}", face_letter(k, col, fpath)))
    for k, col in PS.items():
        cells.append((f"ps.{k}", face_shape(k, col)))
    for name, label, trig in (("xb.lb", "LB", False), ("xb.rb", "RB", False), ("xb.lt", "LT", True), ("xb.rt", "RT", True),
                              ("ps.l1", "L1", False), ("ps.r1", "R1", False), ("ps.l2", "L2", True), ("ps.r2", "R2", True)):
        cells.append((name, shoulder(label, trig, fpath)))
    for name, label in (("xb.ls", "LS"), ("xb.rs", "RS"), ("ps.l3", "L3"), ("ps.r3", "R3")):
        cells.append((name, stick(label, fpath)))
    cells.append(("stick.left", stick_move("L", fpath)))
    cells.append(("stick.right", stick_move("R", fpath)))
    for w in ("up", "down", "left", "right", "all"):
        cells.append((f"dpad.{w}" if w != "all" else "dpad", dpad(w)))
    cells.append(("xb.view", small_button("view")))
    cells.append(("xb.menu", small_button("menu")))
    cells.append(("ps.create", small_button("create")))
    cells.append(("ps.options", small_button("options")))
    cells.append(("ps.touchpad", small_button("touchpad")))
    cells.append(("pointer", pointer()))
    return cells


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--font")
    ap.add_argument("--preview")
    args = ap.parse_args()
    fpath = pathlib.Path(args.font) if args.font else next(p for p in FONTS if p.exists())
    cells = build(fpath)
    rows = math.ceil(len(cells) / COLUMNS)
    atlas = Image.new("RGBA", (COLUMNS * CELL, rows * CELL), (0, 0, 0, 0))
    rects = []
    for i, (name, big) in enumerate(cells):
        x, y = (i % COLUMNS) * CELL, (i // COLUMNS) * CELL
        atlas.alpha_composite(big.resize((CELL, CELL), Image.Resampling.BOX), (x, y))
        rects.append((name, x, y))
    out = ROOT / "Gamepad_Prompts.png"
    atlas.save(out)
    cs = ROOT / "Game" / "PromptAtlas.g.cs"
    lines = [
        "// Generated by tools/make_prompts.py: do not edit. The rectangles of Gamepad_Prompts.png's pictures (x y w h, pixels).",
        "namespace Gamepad;",
        "",
        "static class PromptAtlas",
        "{",
        '    public const string Texture = "Gamepad_Prompts.png";',
        f"    public const int Width = {atlas.width}, Height = {atlas.height}, Cell = {CELL};",
        "",
        "    public static readonly IReadOnlyDictionary<string, string> Rects = new Dictionary<string, string>",
        "    {",
    ]
    lines += [f'        ["{n}"] = "{x} {y} {CELL} {CELL}",' for n, x, y in rects]
    lines += ["    };", "}", ""]
    cs.write_text("\n".join(lines), encoding="utf-8")
    print(f"{out.name}: {len(cells)} pictures, {atlas.width}x{atlas.height}, font {fpath.name}")
    if args.preview:
        bg = Image.new("RGBA", atlas.size, (90, 80, 66, 255))
        bg.alpha_composite(atlas)
        bg.resize((atlas.width * 2, atlas.height * 2), Image.Resampling.NEAREST).save(args.preview)


if __name__ == "__main__":
    main()
