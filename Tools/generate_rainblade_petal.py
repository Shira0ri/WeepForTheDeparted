"""Original procedural Rainblade petal; no reference pixels or external artwork.

The cubic contours and shading below are authored for this project. Run this file
to regenerate Assets/Textures/RainbladePetal.png; it requires Pillow and NumPy.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets" / "Textures" / "RainbladePetal.png"
SIZE = (256, 128)
SUPERSAMPLE = 3


def cubic(points, count=80):
    p = np.asarray(points, dtype=float)
    t = np.linspace(0, 1, count)[:, None]
    return (1-t)**3*p[0] + 3*(1-t)**2*t*p[1] + 3*(1-t)*t**2*p[2] + t**3*p[3]


def render():
    # Two asymmetric shoulders turn inward before the small off-axis hook.
    curves = [
        [(8,64), (48,56), (135,-7), (180,13)],
        [(180,13), (209,26), (211,57), (248,54)],
        [(248,54), (218,64), (225,102), (179,117)],
        [(179,117), (127,138), (44,86), (8,64)],
    ]
    polygon = np.concatenate([cubic(curve) for curve in curves]) * SUPERSAMPLE
    mask = Image.new("L", tuple(v * SUPERSAMPLE for v in SIZE))
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    alpha = np.asarray(mask, dtype=np.float32) / 255
    inside = np.asarray(mask.filter(ImageFilter.MinFilter(5)), dtype=np.float32) / 255
    y, x = np.mgrid[0:SIZE[1], 0:SIZE[0]]
    t = np.clip((x - 8) / 240, 0, 1)
    belly = np.exp(-((t - .59) / .32)**2 - ((y - 48) / 47)**2)
    base = np.stack([105 + 95*belly + 30*t, 5 + 37*belly + 12*t, 19 + 29*belly + 7*t], axis=-1)
    # Pale rim favours the upper shoulder and hook, never the root.
    rim = np.clip(alpha - inside, 0, 1) * np.clip((t - .22) / .32, 0, 1)
    rim *= np.where(y < 67, .9, .25)
    rgb = base * (1-rim[..., None]) + np.array([255, 185, 188]) * rim[..., None]
    rgba = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), (alpha*255).astype(np.uint8)])
    return Image.fromarray(rgba, "RGBA")


if __name__ == "__main__":
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    render().save(OUTPUT)
