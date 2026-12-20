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
    t = np.linspace(0, 1, 100)[:, None]
    return (1 - t) ** 3 * p[0] + 3 * (1 - t) ** 2 * t * p[1] + 3 * (1 - t) * t ** 2 * p[2] + t ** 3 * p[3]


def rgba(rgb, alpha):
    a = np.uint8(np.clip(alpha * 255, 0, 255))
    colors = np.uint8(np.clip(rgb, 0, 255))
    colors[a == 0] = 0
    return Image.fromarray(np.dstack((colors, a)), 'RGBA')


def _mirror_top_half(top_curves):
    """Build a strictly symmetrical closed petal contour around y = 63.5 from top-half cubic curves."""
    bottom_curves = [
        [(x, 127.0 - y) for (x, y) in reversed(curve)]
        for curve in reversed(top_curves)
    ]
    return top_curves + bottom_curves


def petal(variant):
    # Strictly symmetrical concave-waisted, ruffled-shoulder, whip-tipped flame petals (3 balanced variants).
    top_variants = [
        [
            [(8, 60), (40, 56), (72, 18), (112, 11)],
            [(112, 11), (138, 6), (154, 24), (174, 20)],
            [(174, 20), (198, 16), (208, 56), (252, 64)],
        ],
        [
            [(8, 60), (42, 54), (76, 15), (118, 13)],
            [(118, 13), (144, 10), (158, 28), (178, 24)],
            [(178, 24), (200, 20), (208, 58), (252, 64)],
        ],
        [
            [(8, 60), (42, 56), (74, 22), (116, 15)],
            [(116, 15), (142, 11), (156, 27), (176, 24)],
            [(176, 24), (198, 21), (208, 57), (252, 64)],
        ],
    ]
    curves = _mirror_top_half(top_variants[variant])
    polygon = np.concatenate([cubic(curve) for curve in curves]) * 3
    mask = Image.new('L', (768, 384))
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    mask = Image.fromarray(
        np.maximum(np.asarray(mask, dtype=np.uint8), np.asarray(mask, dtype=np.uint8)[::-1, :]),
        'L',
    )
    a = np.asarray(mask, dtype=np.float32) / 255.0
    inside_thin = np.asarray(
        mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.5)),
        dtype=np.float32,
    ) / 255.0
    inside_soft = np.asarray(
        mask.filter(ImageFilter.MinFilter(11)).filter(ImageFilter.GaussianBlur(3.0)),
        dtype=np.float32,
    ) / 255.0
    edge = np.clip(a - inside_thin, 0.0, 1.0)
    rim_band = np.clip(a - inside_soft, 0.0, 1.0)

    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 8.0) / 244.0, 0.0, 1.0)
    dy = np.abs(y - 63.5)
    cup_clear = np.exp(-((t - 0.50) / 0.28) ** 2 - (dy / 28.0) ** 2)
    root = np.exp(-(t / 0.36) ** 2)
    # Symmetrical silk fold veins mirroring both sides of the central rib.
    vein_offset = 14.0 * np.sin(t * 3.1)
    silk_vein = (
        np.exp(-((dy - vein_offset) / 5.5) ** 2)
        * np.clip((t - 0.15) / 0.30, 0.0, 1.0)
        * (1.0 - t * 0.5)
    )
    # Gossamer translucent crimson body: lighter/see-through in the cup, richer at ruffled margins & root.
    body_alpha = a * np.clip(
        0.58 - 0.26 * cup_clear + 0.24 * rim_band + 0.16 * root + 0.10 * silk_vein,
        0.24,
        0.86,
    )
    tip_shade = 1.0 - 0.28 * np.clip((t - 0.72) / 0.28, 0.0, 1.0)
    rgb = np.stack(
        (
            (205.0 + 48.0 * root + 36.0 * rim_band + 20.0 * silk_vein) * tip_shade,
            (18.0 + 38.0 * root + 32.0 * rim_band + 26.0 * silk_vein) * tip_shade,
            (26.0 + 24.0 * root + 30.0 * rim_band + 28.0 * silk_vein) * tip_shade,
        ),
        axis=-1,
    )
    body = rgba(rgb, body_alpha)

    # Luminous coral-white rim highlight fades in past the collar so roots stay soft & seamless.
    weight = np.clip((t - 0.16) / 0.22, 0.0, 1.0) * (0.76 + 0.24 * np.sin(t * 10.0 + variant) ** 2)
    hot = np.clip(edge * weight * 1.25 + silk_vein * 0.22 * a, 0.0, 1.0)
    halo_src = Image.fromarray(np.uint8(np.clip((edge * 0.90 + a * 0.28) * 255.0, 0, 255)))
    halo = np.asarray(halo_src.filter(ImageFilter.GaussianBlur(13)), dtype=np.float32) / 255.0
    bleed = a * np.clip(1.0 - t / 0.48, 0.0, 1.0) ** 1.7 * 0.88
    strength = np.clip(halo * 1.45 + bleed, 0.0, 1.0)
    glow_rgb = np.stack(
        (
            255.0 * strength + 255.0 * hot,
            22.0 * strength + 238.0 * hot + 56.0 * bleed,
            30.0 * strength + 236.0 * hot + 42.0 * bleed,
        ),
        axis=-1,
    )
    return body, rgba(glow_rgb, np.clip(np.maximum(strength, hot), 0.0, 1.0))


def core():
    # Symmetrical concave 4-pointed star-diamond (astroid exponent 0.68) with sharp side & vertical spikes.
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64.0) / 36.0
    dy = np.abs(y - 63.5) / 55.0
    d = np.power(dx + 1e-6, 0.68) + np.power(dy + 1e-6, 0.68)
    rgb = np.zeros((128, 128, 3), dtype=np.float32)
    alpha = np.zeros((128, 128), dtype=np.float32)
    for threshold, color in [
        (1.02, (230, 18, 38)),
        (0.76, (255, 244, 198)),
        (0.62, (255, 255, 245)),
        (0.38, (18, 2, 6)),
    ]:
        selection = d < threshold
        rgb[selection] = color
        alpha[selection] = 1.0
    alpha = np.clip((1.05 - d) / 0.08, 0.0, 1.0) * (alpha > 0)
    rgb[d < 0.28] = (8, 0, 3)
    body = rgba(rgb, alpha)

    dist = ((x - 64.0) / 36.0) ** 2 + ((y - 64.0) / 44.0) ** 2
    halo = np.exp(-dist * 1.15) * 0.88
    ring = np.exp(-((d - 0.66) / 0.13) ** 2) * 0.90
    h_ray = np.exp(-((y - 64.0) / 1.4) ** 2 - ((x - 64.0) / 38.0) ** 2)
    v_ray = np.exp(-((x - 64.0) / 1.4) ** 2 - ((y - 64.0) / 50.0) ** 2)
    star = np.maximum(h_ray, v_ray) * 0.72
    warm = np.maximum(ring, star)
    colors = np.stack(
        (255.0 * (halo + warm), 22.0 * halo + 240.0 * warm, 38.0 * halo + 196.0 * warm),
        axis=-1,
    )
    opacity = np.clip(np.maximum(halo, warm), 0.0, 1.0)
    opacity[d < 0.34] = 0.0
    return body, rgba(colors, opacity)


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
