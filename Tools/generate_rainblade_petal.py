"""Original procedural flower textures; requires NumPy and Pillow."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
TEXTURES = ROOT / 'Assets' / 'Textures'
OUTPUT = TEXTURES / 'RainbladePetal.png'
SIZE = (256, 128)


def cubic(points):
    p = np.asarray(points, dtype=float)
    t = np.linspace(0, 1, 120)[:, None]
    return (
        (1 - t) ** 3 * p[0]
        + 3 * (1 - t) ** 2 * t * p[1]
        + 3 * (1 - t) * t ** 2 * p[2]
        + t ** 3 * p[3]
    )


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def rgba(rgb, alpha):
    a = np.uint8(np.clip(alpha * 255.0, 0, 255))
    colors = np.uint8(np.clip(rgb, 0, 255))
    colors[a == 0] = 0
    return Image.fromarray(np.dstack((colors, a)), 'RGBA')


def petal(variant):
    # Iter 2 Cupped Spider-Lily: 3 subtle organic variants, zero internal white line,
    # high-contrast 3D velvet cup shading and luminous white-pink outer rim.
    tip_offset = (0.0, 4.0, -3.0)[variant]
    belly_shift = (0.0, -2.0, 2.0)[variant]
    curves = [
        [(10, 61), (36, 54), (68, 22 + belly_shift), (118, 18 + belly_shift)],
        [(118, 18 + belly_shift), (156, 16), (186, 26), (212, 42 + tip_offset * 0.5)],
        [(212, 42 + tip_offset * 0.5), (232, 54 + tip_offset), (242, 60 + tip_offset), (252, 56 + tip_offset)],
        [(252, 56 + tip_offset), (228, 72 + tip_offset * 0.5), (202, 102), (154, 108 - belly_shift)],
        [(154, 108 - belly_shift), (108, 114 - belly_shift), (66, 98), (36, 76)],
        [(36, 76), (22, 70), (14, 68), (10, 67)],
    ]
    polygon = np.concatenate([cubic(curve) for curve in curves]) * 3
    mask = Image.new('L', (768, 384), 0)
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    a = np.asarray(mask, dtype=np.float32) / 255.0

    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 10.0) / 242.0, 0.0, 1.0)
    v = (y - 64.0) / 48.0
    lit = np.clip(v, -1.0, 1.0)
    crease = np.exp(-(v / 0.038) ** 2) * np.sin(np.pi * t) ** 0.6
    fine = (np.sin(v * 90.0 + t * 12.0) * 0.5 + 0.5) * np.sin(np.pi * t)
    red = 65.0 + 32.0 * np.sin(np.pi * t) + 22.0 * np.clip(-lit, 0, 1) + 7.0 * fine
    red = red * (1.0 - 0.80 * smoothstep(0.78, 1.0, t)) - 32.0 * crease
    rgb = np.stack((red, red * 0.12 + 2, red * 0.13 + 3), axis=-1)
    body = rgba(rgb, a * 0.97)

    # A separate, localized shoulder sheen; neither root nor tip glows.
    eroded = np.asarray(mask.filter(ImageFilter.MinFilter(5)), dtype=np.float32) / 255.0
    shoulder = np.clip(a - eroded, 0.0, 1.0)
    shoulder *= smoothstep(0.17, 0.27, t) * (1.0 - smoothstep(0.65, 0.76, t))
    glint = np.exp(-(v / 0.022) ** 2) * smoothstep(0.22, 0.34, t) * (1 - smoothstep(0.55, 0.72, t)) * a * 0.18
    glow_alpha = np.clip(shoulder * 0.85 + glint, 0.0, 1.0)
    glow_rgb = np.broadcast_to(np.array([255.0, 110.0, 105.0], dtype=np.float32), rgb.shape)
    return body, rgba(glow_rgb, glow_alpha)


def core():
    # Concave four-point void, with a crisp rim and a compact central glint.
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64.0) / 16.0
    dy = np.abs(y - 64.0) / 48.0
    p = 0.74
    d = (np.maximum(dx, 1e-6) ** p + np.maximum(dy, 1e-6) ** p) ** (1.0 / p)
    alpha = np.clip((1.02 - d) * 32.0, 0.0, 1.0)
    rim = smoothstep(0.70, 0.91, d) * alpha
    rgb = np.stack((rim * 255, rim * 105, rim * 95), axis=-1)
    body = rgba(rgb, alpha)
    r = np.hypot(x - 64.0, y - 64.0)
    glow_alpha = np.clip(np.exp(-((d - 0.88) / 0.10) ** 2) * alpha * 0.65 + np.exp(-(r / 3.0) ** 2) * 0.65, 0, 1)
    glow_rgb = np.broadcast_to(np.array([255.0, 130.0, 115.0]), rgb.shape)
    return body, rgba(glow_rgb, glow_alpha)


def render():
    atlas = Image.new('RGBA', (256, 384))
    glow_atlas = Image.new('RGBA', (256, 384))
    for i in range(3):
        body, glow = petal(i)
        atlas.paste(body, (0, i * 128))
        glow_atlas.paste(glow, (0, i * 128))
    body, glow = core()
    y, x = np.mgrid[:128, :128]
    radius = np.hypot(x - 64.0, y - 64.0) / 64.0
    halo = rgba(np.zeros((128, 128, 3)), (1.0 - smoothstep(0.35, 1.0, radius)) * 0.80)
    return {
        'RainbladePetal.png': atlas,
        'RainbladePetalGlow.png': glow_atlas,
        'RainbladeCore.png': body,
        'RainbladeCoreGlow.png': glow,
        'RainbladeVoidHalo.png': halo,
    }


if __name__ == '__main__':
    TEXTURES.mkdir(parents=True, exist_ok=True)
    for name, image in render().items():
        image.save(TEXTURES / name)
