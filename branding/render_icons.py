"""Renders the PNG launcher / PWA icons of the MA'AKUM brand from the mark geometry (Pillow only, no SVG engine).

Usage:  python branding/render_icons.py            (writes branding/maakum/png/…)
The mark geometry matches branding/maakum/mark.svg (viewBox 100×100):
  arc  – centre (61, 50), radius 34, stroke 11, round caps, from 70° (bottom right) clockwise through the left to 290°
  dot  – centre (61, 50), radius 13
Icons use the reversed variant (white arc, Beacon dot) on a Midnight tile, as in the brand sheet.
"""
from __future__ import annotations

import math
import pathlib
import sys

from PIL import Image, ImageDraw

MIDNIGHT = (0x0E, 0x1B, 0x3D, 255)
HORIZON = (0x2F, 0x6B, 0xFF, 255)
BEACON = (0xFF, 0x5A, 0x4E, 255)
WHITE = (255, 255, 255, 255)
SS = 4  # supersampling factor

OUT = pathlib.Path(__file__).resolve().parent / "maakum" / "png"


def draw_mark(draw: ImageDraw.ImageDraw, size: float, ox: float, oy: float, scale: float, arc, dot) -> None:
    """Draws the mark scaled around the centre (50, 50) of its 100×100 box, placed at (ox, oy) with edge `size`."""
    k = size / 100.0

    def p(x: float, y: float) -> tuple[float, float]:
        return ox + (50 + (x - 50) * scale) * k, oy + (50 + (y - 50) * scale) * k

    cx, cy = p(61, 50)
    r = 34 * scale * k
    w = 11 * scale * k
    outer = r + w / 2
    # Arc band as a polygon (Pillow's thick arcs leave notches at the ends).
    steps = [70 + i * 0.5 for i in range(int((290 - 70) / 0.5) + 1)]
    ring = [(cx + outer * math.cos(math.radians(a)), cy + outer * math.sin(math.radians(a))) for a in steps]
    inner = r - w / 2
    ring += [(cx + inner * math.cos(math.radians(a)), cy + inner * math.sin(math.radians(a))) for a in reversed(steps)]
    draw.polygon(ring, fill=arc)
    for ang in (70, 290):  # round caps
        ex, ey = cx + r * math.cos(math.radians(ang)), cy + r * math.sin(math.radians(ang))
        draw.ellipse([ex - w / 2, ey - w / 2, ex + w / 2, ey + w / 2], fill=arc)
    dr = 13 * scale * k
    draw.ellipse([cx - dr, cy - dr, cx + dr, cy + dr], fill=dot)


def icon(px: int, *, rounded: bool = True, maskable: bool = False, transparent: bool = False) -> Image.Image:
    big = px * SS
    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if transparent:
        draw_mark(d, big, 0, 0, 0.92, MIDNIGHT, HORIZON)
    else:
        if rounded and not maskable:
            d.rounded_rectangle([0, 0, big - 1, big - 1], radius=round(big * 0.24), fill=MIDNIGHT)
        else:
            d.rectangle([0, 0, big, big], fill=MIDNIGHT)
        # Maskable icons keep the artwork inside the 80 % safe zone.
        draw_mark(d, big, 0, 0, 0.58 if maskable else 0.74, WHITE, BEACON)
    return img.resize((px, px), Image.LANCZOS)


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    targets = {
        # Android launcher (legacy square icons, same layout as the classic set)
        "android/mipmap-mdpi/ic_launcher.png": (48, {}),
        "android/mipmap-hdpi/ic_launcher.png": (72, {}),
        "android/mipmap-xhdpi/ic_launcher.png": (96, {}),
        "android/mipmap-xxhdpi/ic_launcher.png": (144, {}),
        "android/mipmap-xxxhdpi/ic_launcher.png": (192, {}),
        # Web / PWA
        "web/favicon.png": (48, {}),
        "web/icons/Icon-192.png": (192, {}),
        "web/icons/Icon-512.png": (512, {}),
        "web/icons/Icon-maskable-192.png": (192, {"maskable": True}),
        "web/icons/Icon-maskable-512.png": (512, {"maskable": True}),
        # Marketing / documents
        "mark-512.png": (512, {"transparent": True}),
    }
    # iOS app icon set: full-bleed squares (iOS applies its own mask).
    for name, px in {
        "Icon-App-20x20@1x.png": 20, "Icon-App-20x20@2x.png": 40, "Icon-App-20x20@3x.png": 60,
        "Icon-App-29x29@1x.png": 29, "Icon-App-29x29@2x.png": 58, "Icon-App-29x29@3x.png": 87,
        "Icon-App-40x40@1x.png": 40, "Icon-App-40x40@2x.png": 80, "Icon-App-40x40@3x.png": 120,
        "Icon-App-60x60@2x.png": 120, "Icon-App-60x60@3x.png": 180,
        "Icon-App-76x76@1x.png": 76, "Icon-App-76x76@2x.png": 152, "Icon-App-83.5x83.5@2x.png": 167,
        "Icon-App-1024x1024@1x.png": 1024,
    }.items():
        targets[f"ios/AppIcon.appiconset/{name}"] = (px, {"rounded": False})

    for rel, (px, opts) in targets.items():
        path = OUT / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        img = icon(px, **opts)
        if rel.startswith("ios/"):
            img = img.convert("RGB")  # App Store icons must not contain alpha
        img.save(path, optimize=True)
        print(f"{rel} {px}x{px}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
