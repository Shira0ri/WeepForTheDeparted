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
    # Identical outlines preserve the five spokes; variants retain only shading variation.
    curves = [
        [(10, 61), (42, 54), (76, 26), (119, 25)],
        [(119, 25), (159, 23), (181, 36), (204, 48)],
        [(204, 48), (221, 58), (229, 59), (242, 49)],
        [(242, 49), (228, 70), (207, 96), (157, 103)],
        [(157, 103), (111, 109), (68, 94), (36, 75)],
        [(36, 75), (22, 69), (14, 68), (10, 67)],
    ]
    polygon = np.concatenate([cubic(curve) for curve in curves]) * 3
    mask = Image.new('L', (768, 384), 0)
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    a = np.asarray(mask, dtype=np.float32) / 255.0

    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 10.0) / 232.0, 0.0, 1.0)
    center = 64.0 - 4.0 * np.sin(np.pi * t) + 3.0 * np.sin(2.0 * np.pi * t)
    v = (y - center) / 42.0
    trough = np.exp(-(v / 0.095) ** 2) * np.sin(np.pi * t) ** 0.6
    gloss = np.clip(1.0 - np.abs(v + 0.35 + 0.10 * np.sin(t * 5)), 0, 1) ** 7
    root = 150.0 * (1.0 - smoothstep(0.08, 0.32, t))
    fine = np.sin(v * 52.0 + t * 12.0 + variant * 0.4) * 3.0
    red = 78.0 + root + 20.0 * np.cos(v * 1.4) + 65.0 * gloss + fine - 38.0 * trough
    red *= 1.0 - 0.68 * smoothstep(0.77, 1.0, t)
    rgb = np.stack((red, red * 0.10 + 2, red * 0.12 + 3), axis=-1)
    body = rgba(rgb, a * 0.97)

    # The rim stays inside the silhouette; a blurred mask edge blooms outside it.
    eroded = np.asarray(mask.filter(ImageFilter.MinFilter(3)), dtype=np.float32) / 255.0
    edge = np.clip(a - eroded, 0.0, 1.0)
    band = smoothstep(0.13, 0.20, t) * (1.0 - smoothstep(0.92, 0.97, t))
    edge_image = Image.fromarray(np.uint8(np.clip(edge * band * 255, 0, 255)))
    halo = np.asarray(edge_image.filter(ImageFilter.GaussianBlur(5)), dtype=np.float32) / 255.0
    rim = edge * band
    glow_alpha = np.clip(halo * 1.8 + rim * 0.95, 0, 1)
    mix = np.clip(rim / np.maximum(glow_alpha, 1e-5), 0, 1)
    glow_rgb = np.stack((np.full_like(mix, 255), 20 + 180 * mix, 27 + 155 * mix), axis=-1)
    return body, rgba(glow_rgb, glow_alpha)


def core():
    # Concave four-point void, with a crisp rim and a compact central glint.
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64.0) / 16.0
    dy = np.abs(y - 64.0) / 48.0
    p = 0.74
    d = (np.maximum(dx, 1e-6) ** p + np.maximum(dy, 1e-6) ** p) ** (1.0 / p)
    alpha = np.clip((1.02 - d) * 32.0, 0.0, 1.0)
    rim = smoothstep(0.78, 1.02, d) * alpha
    rgb = np.stack((rim * 100, rim * 12, rim * 16), axis=-1)
    body = rgba(rgb, alpha)
    # A compact elliptical flare spills beyond the dark cavity onto petal roots.
    r = np.hypot((x - 64.0) / 23.0, (y - 64.0) / 32.0)
    flare = np.exp(-r * r * 1.6)
    hot = np.exp(-r * r * 8.0)
    glow_alpha = np.clip(flare * 0.85, 0, 1)
    glow_rgb = np.stack((np.full_like(r, 255), 18 + 145 * hot, 25 + 115 * hot), axis=-1)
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
