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

    erode_thin = np.asarray(
        mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.45)),
        dtype=np.float32,
    ) / 255.0
    rim = np.clip(a - erode_thin, 0.0, 1.0)

    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 10.0) / 242.0, 0.0, 1.0)
    v = (y - 64.0) / 48.0

    stops = np.array([0.0, 0.20, 0.48, 0.78, 1.0])
    palette = np.array(
        [
            [245, 118, 124],
            [218, 30, 42],
            [140, 10, 20],
            [82, 6, 14],
            [40, 4, 10],
        ],
        dtype=np.float32,
    )
    rgb = np.stack([np.interp(t, stops, palette[:, c]) for c in range(3)], axis=-1)

    # Smooth 3D cupped velvet shading (shadow on lower cup, soft crimson sheen on upper lobe).
    cup = np.clip(-v * 0.65 + 0.20, 0.0, 1.0) * np.sin(np.pi * t)
    sheen = np.exp(-((v - 0.36) / 0.32) ** 2) * np.sin(np.pi * t)
    rgb *= (1.0 - 0.42 * cup)[..., None]
    rgb += sheen[..., None] * np.array([82.0, 18.0, 24.0])

    # Luminous white-pink outer rim only (no internal fold line).
    rim_w = smoothstep(0.12, 0.28, t)
    lip = np.clip(rim * 1.45, 0.0, 1.0) * rim_w
    rgb = rgb * (1.0 - lip[..., None] * 0.85) + np.array([255.0, 196.0, 208.0]) * (lip[..., None] * 0.85)
    body = rgba(rgb, a * (0.50 + 0.48 * smoothstep(0.0, 0.20, t)))

    g_src = np.clip(rim * rim_w * 1.1 + a * ((1.0 - t) ** 2) * 0.25, 0.0, 1.0)
    halo = np.asarray(
        Image.fromarray(np.uint8(g_src * 255.0)).filter(ImageFilter.GaussianBlur(5.0)),
        dtype=np.float32,
    ) / 255.0
    glow_alpha = np.clip(halo * 0.62 + rim * rim_w * 0.70, 0.0, 1.0)
    glow_rgb = np.broadcast_to(np.array([255.0, 112.0, 132.0], dtype=np.float32), rgb.shape)
    return body, rgba(glow_rgb, glow_alpha)


def core():
    # Tall slender hollow pale-gold concave 4-point diamond (transparent center, crisp needle points).
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64.0) / 16.0
    dy = np.abs(y - 64.0) / 48.0
    p = 0.74
    d = (np.maximum(dx, 1e-6) ** p + np.maximum(dy, 1e-6) ** p) ** (1.0 / p)
    da = np.clip((1.02 - d) * 20.0, 0.0, 1.0) * np.clip((d - 0.58) * 18.0, 0.0, 1.0)
    ridge = np.exp(-((d - 0.80) / 0.11) ** 2)
    rgb = np.stack((np.full_like(d, 255.0), 140.0 + ridge * 112.0, 95.0 + ridge * 135.0), axis=-1)
    body = rgba(rgb, da)

    r = np.hypot(x - 64.0, y - 64.0)
    glow_alpha = np.clip(
        np.exp(-((d - 0.80) / 0.24) ** 2) * 0.72 * smoothstep(0.38, 0.58, d)
        + np.exp(-((r / 28.0) ** 2)) * 0.28,
        0.0,
        1.0,
    )
    glow_alpha[d < 0.34] = 0.0
    glow_rgb = np.broadcast_to(np.array([255.0, 160.0, 110.0], dtype=np.float32), rgb.shape)
    return body, rgba(glow_rgb, glow_alpha)


def render():
    atlas = Image.new('RGBA', (256, 384))
    glow_atlas = Image.new('RGBA', (256, 384))
    for i in range(3):
        body, glow = petal(i)
        atlas.paste(body, (0, i * 128))
        glow_atlas.paste(glow, (0, i * 128))
    body, glow = core()
    return {
        'RainbladePetal.png': atlas,
        'RainbladePetalGlow.png': glow_atlas,
        'RainbladeCore.png': body,
        'RainbladeCoreGlow.png': glow,
    }


if __name__ == '__main__':
    TEXTURES.mkdir(parents=True, exist_ok=True)
    for name, image in render().items():
        image.save(TEXTURES / name)
