#!/usr/bin/env python3
"""Generate Steam Workshop cover and preview images for FoolRevert.

Uses the three supplied Fool rare attack card images:
  Wah Symphony, Repeat Shot, Melodic Shot.
"""
from __future__ import annotations

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "workshop"
(OUT / "previews").mkdir(parents=True, exist_ok=True)

CARDS = [
    Image.open(r"C:\Users\xlium\.workbuddy-ai\clipboard-images\clipboard-2026-12-31T07-57-57-386Z-95d6b700.webp").convert("RGBA"),
    Image.open(r"C:\Users\xlium\.workbuddy-ai\clipboard-images\clipboard-2026-12-31T07-57-57-392Z-82467262.webp").convert("RGBA"),
    Image.open(r"C:\Users\xlium\.workbuddy-ai\clipboard-images\clipboard-2026-12-31T07-57-57-398Z-6454eb9f.webp").convert("RGBA"),
]

FONTS = Path(r"C:\Windows\Fonts")
FONT_EN = FONTS / "georgiab.ttf"
FONT_EN_HEAVY = FONTS / "impact.ttf"
FONT_CN = FONTS / "msyhbd.ttc"
FONT_MONO = FONTS / "consolab.ttf"

GOLD = (246, 206, 122)
GOLD_DIM = (186, 138, 66)
CREAM = (255, 244, 214)
DARK = (24, 12, 8)


def font(path: Path, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(path), size)


def background(w: int, h: int) -> Image.Image:
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        for x in range(w):
            dx = (x - w * 0.5) / (w * 0.62)
            dy = (y - h * 0.42) / (h * 0.62)
            d = min(1.0, math.sqrt(dx * dx + dy * dy))
            d = d ** 1.2
            r = int(118 * (1 - d) + 20 * d)
            g = int(42 * (1 - d) + 10 * d)
            b = int(24 * (1 - d) + 12 * d)
            grain = ((x * 37 + y * 91 + (x * y) % 13) % 9) - 4
            px[x, y] = (max(0, min(255, r + grain // 2)),
                        max(0, min(255, g + grain // 2)),
                        max(0, min(255, b + grain // 2)))
    return img.convert("RGBA")


def glow(w: int, h: int, center: tuple[float, float], radius: float, color: tuple[int, int, int], alpha: int) -> Image.Image:
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    x, y = center
    d.ellipse((x - radius, y - radius, x + radius, y + radius), fill=(*color, alpha))
    return layer.filter(ImageFilter.GaussianBlur(radius / 2.2))


def centered(draw: ImageDraw.ImageDraw, xy: tuple[float, float], text: str, fnt, fill, stroke=0, stroke_fill=None):
    draw.text(xy, text, font=fnt, fill=fill, anchor="mm",
              stroke_width=stroke, stroke_fill=stroke_fill)


def rotated_card(card: Image.Image, angle: float, scale: float) -> Image.Image:
    c = card.resize((int(card.width * scale), int(card.height * scale)), Image.Resampling.LANCZOS)
    return c.rotate(angle, resample=Image.Resampling.BICUBIC, expand=True)


def paste_with_shadow(base: Image.Image, card: Image.Image, center: tuple[int, int], blur: int = 18):
    shadow = Image.new("RGBA", card.size, (0, 0, 0, 0))
    shadow.paste((0, 0, 0, 165), (0, 0), card.getchannel("A"))
    shadow = shadow.filter(ImageFilter.GaussianBlur(blur))
    x = center[0] - card.width // 2
    y = center[1] - card.height // 2
    base.alpha_composite(shadow, (x + 8, y + 14))
    base.alpha_composite(card, (x, y))


def draw_frame(draw: ImageDraw.ImageDraw, w: int, h: int):
    draw.rounded_rectangle((14, 14, w - 14, h - 14), radius=22, outline=(*GOLD_DIM, 255), width=4)
    draw.rounded_rectangle((23, 23, w - 23, h - 23), radius=17, outline=(*GOLD, 120), width=2)
    for cx, cy in [(34, 34), (w - 34, 34), (34, h - 34), (w - 34, h - 34)]:
        draw.ellipse((cx - 5, cy - 5, cx + 5, cy + 5), fill=GOLD)


def make_cover():
    W = H = 800
    img = background(W, H)
    img = Image.alpha_composite(img, glow(W, H, (400, 260), 330, (255, 150, 40), 90))
    img = Image.alpha_composite(img, glow(W, H, (130, 650), 240, (190, 45, 25), 70))
    img = Image.alpha_composite(img, glow(W, H, (690, 150), 220, (255, 200, 90), 50))

    d = ImageDraw.Draw(img)
    # subtle musical staves / notes behind the cards
    for yy in (95, 118, 610, 633):
        d.line((60, yy, W - 60, yy), fill=(255, 220, 150, 28), width=2)
    for (nx, ny, r) in [(92, 210, 10), (735, 330, 9), (108, 470, 8), (710, 560, 11)]:
        d.ellipse((nx - r, ny - r, nx + r, ny + r), fill=(255, 215, 130, 60))
        d.line((nx + r, ny, nx + r, ny - 52), fill=(255, 215, 130, 60), width=3)
        d.polygon([(nx + r, ny - 52), (nx + r + 22, ny - 40), (nx + r, ny - 30)], fill=(255, 215, 130, 60))

    # Title banner
    d.rounded_rectangle((58, 42, W - 58, 165), radius=18, fill=(38, 18, 12, 215),
                        outline=(*GOLD, 220), width=3)
    centered(d, (W / 2, 84), "FOOL REVERT", font(FONT_EN_HEAVY, 62), GOLD,
             stroke=2, stroke_fill=(70, 28, 10))
    centered(d, (W / 2, 138), "愚者稀有攻击牌回调", font(FONT_CN, 27), CREAM)

    # Three supplied cards, gently fanned
    placements = [
        (0, -8.0, 0.92, (170, 440)),
        (1, 0.0, 1.00, (400, 425)),
        (2, 8.0, 0.92, (630, 440)),
    ]
    for idx, angle, scale, center in placements:
        paste_with_shadow(img, rotated_card(CARDS[idx], angle, scale), center)

    # Bottom ribbon
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((52, 662, W - 52, 752), radius=14, fill=(28, 14, 10, 225),
                        outline=(*GOLD_DIM, 220), width=2)
    centered(d, (W / 2, 690), "Wah Symphony  ·  Repeat Shot  ·  Melodic Shot",
             font(FONT_EN, 22), GOLD)
    centered(d, (W / 2, 727), "Per-Card Toggles  |  In-Place Patch  |  StatTheRelics-Compatible",
             font(FONT_MONO, 14), CREAM)

    draw_frame(d, W, H)
    out = OUT / "image.png"
    img.convert("RGB").save(out, "PNG", optimize=True)
    print(f"[cover] {out} ({out.stat().st_size} bytes)")


def make_preview_changes():
    W, H = 800, 500
    img = background(W, H)
    img = Image.alpha_composite(img, glow(W, H, (400, 220), 340, (255, 150, 50), 70))
    d = ImageDraw.Draw(img)
    centered(d, (400, 56), "WHAT GETS REVERTED", font(FONT_EN_HEAVY, 42), GOLD, stroke=2, stroke_fill=DARK)
    centered(d, (400, 100), "v0.114.0 nerfs -> pre-v0.114.0 values (all 3 independently toggleable)",
             font(FONT_EN, 17), CREAM)

    rows = [
        ("WAH SYMPHONY", '"Cho" or "Ki"', '"Wah", "Cho" or "Ki"'),
        ("REPEAT SHOT", "13 (16) damage", "15 (20) damage"),
        ("MELODIC SHOT", "12 (14) dmg, no cost cut", "12 (13) dmg, upgrade -> 0 cost"),
    ]
    y = 145
    for name, before, after in rows:
        d.rounded_rectangle((50, y, W - 50, y + 88), radius=12,
                            fill=(30, 16, 12, 220), outline=(*GOLD_DIM, 220), width=2)
        d.text((75, y + 12), name, font=font(FONT_EN_HEAVY, 24), fill=GOLD)
        d.text((75, y + 48), "BEFORE  " + before, font=font(FONT_MONO, 15), fill=(225, 165, 155))
        d.text((400, y + 48), "REVERT  " + after, font=font(FONT_MONO, 15), fill=(170, 240, 175))
        y += 100

    centered(d, (400, 462), "Direct in-place edits to vanilla card IDs - no new cards, no disabled cards",
             font(FONT_EN, 15), CREAM)
    draw_frame(d, W, H)
    out = OUT / "previews" / "01-changes.png"
    img.convert("RGB").save(out, "PNG", optimize=True)
    print(f"[preview] {out} ({out.stat().st_size} bytes)")


def make_preview_compat():
    W, H = 800, 500
    img = background(W, H)
    img = Image.alpha_composite(img, glow(W, H, (400, 250), 350, (210, 90, 30), 65))
    d = ImageDraw.Draw(img)
    centered(d, (400, 56), "COMPATIBILITY FIRST", font(FONT_EN_HEAVY, 42), GOLD, stroke=2, stroke_fill=DARK)
    centered(d, (400, 100), "Built to live alongside your existing mod list", font(FONT_EN, 18), CREAM)

    items = [
        "[x]  No framework dependency (BaseLib UI is optional & soft-integrated)",
        "[x]  No new card IDs / no ModelDb changes / no disabled cards",
        "[x]  15 independently guarded, strictly card-scoped Harmony layers",
        "[x]  Never patches relics, DamageCmd, combat observers or save hooks",
        "[x]  Safe with StatTheRelics, RelicTracker, RelicLedger & prediction mods",
        "[x]  17-language descriptions with toggle-aware runtime self-heal",
    ]
    y = 152
    for item in items:
        d.rounded_rectangle((55, y, W - 55, y + 44), radius=9,
                            fill=(30, 16, 12, 210), outline=(*GOLD_DIM, 160), width=1)
        d.text((78, y + 12), item, font=font(FONT_MONO, 15), fill=CREAM)
        y += 52
    draw_frame(d, W, H)
    out = OUT / "previews" / "02-compatibility.png"
    img.convert("RGB").save(out, "PNG", optimize=True)
    print(f"[preview] {out} ({out.stat().st_size} bytes)")


if __name__ == "__main__":
    make_cover()
    make_preview_changes()
    make_preview_compat()
