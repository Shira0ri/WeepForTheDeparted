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
    return (1 - t) ** 3 * p[0] + 3 * (1 - t) ** 2 * t * p[1] + 3 * (1 - t) * t ** 2 * p[2] + t ** 3 * p[3]


def rgba(rgb, alpha):
    a = np.uint8(np.clip(alpha * 255, 0, 255))
    colors = np.uint8(np.clip(rgb, 0, 255))
    colors[a == 0] = 0
    return Image.fromarray(np.dstack((colors, a)), 'RGBA')


def _petal_curves(variant):
    # Sculpted, asymmetrically cupped lotus/spider-lily silhouettes:
    # narrow root collar -> lush curved outer belly -> ruffled lip -> dramatic sweeping flame tip.
    if variant == 0:
        return [
            [(8, 60), (42, 50), (74, 14), (124, 14)],
            [(124, 14), (160, 14), (176, 30), (198, 28)],
            [(198, 28), (222, 26), (236, 40), (252, 46)],
            [(252, 46), (224, 58), (206, 98), (156, 108)],
            [(156, 108), (116, 116), (92, 98), (64, 96)],
            [(64, 96), (38, 94), (24, 74), (8, 68)],
        ], -12.0
    if variant == 1:
        return [
            [(8, 60), (36, 42), (76, 16), (118, 22)],
            [(118, 22), (146, 26), (176, 16), (204, 34)],
            [(204, 34), (226, 48), (238, 68), (252, 82)],
            [(252, 82), (224, 86), (198, 114), (144, 114)],
            [(144, 114), (104, 114), (72, 102), (46, 86)],
            [(46, 86), (28, 76), (18, 70), (8, 68)],
        ], 12.0
    return [
        [(8, 59), (40, 44), (80, 12), (132, 14)],
        [(132, 14), (170, 16), (194, 32), (214, 42)],
        [(214, 42), (232, 50), (242, 56), (252, 58)],
        [(252, 58), (230, 74), (204, 104), (158, 112)],
        [(158, 112), (114, 118), (78, 108), (48, 92)],
        [(48, 92), (28, 82), (18, 72), (8, 69)],
    ], -4.0


def petal(variant):
    curves, tip_bias = _petal_curves(variant)
    polygon = np.concatenate([cubic(curve) for curve in curves]) * 3
    mask = Image.new('L', (768, 384))
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    a = np.asarray(mask, dtype=np.float32) / 255.0

    # Multi-scale edge distance for crisp coral-pink upturned petal lip + subtle outer ink contour.
    erode_tight = np.asarray(
        mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.5)),
        dtype=np.float32,
    ) / 255.0
    erode_wide = np.asarray(
        mask.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(2.0)),
        dtype=np.float32,
    ) / 255.0
    rim_tight = np.clip(a - erode_tight, 0.0, 1.0)
    rim_soft = np.clip(a - erode_wide, 0.0, 1.0)

    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 8.0) / 242.0, 0.0, 1.0)

    # Curved 3D cup centerline following each variant's natural sweep.
    spine = 64.0 + tip_bias * (t ** 1.7) + 4.0 * np.sin(t * np.pi * 1.4 + variant * 1.1)
    v_signed = (y - spine) / 48.0
    v_abs = np.abs(v_signed)

    # Base root-to-tip velvet crimson gradient (translucent rose-scarlet throat -> deep crimson -> ink tip).
    stops = np.array([0.0, 0.14, 0.36, 0.62, 0.84, 1.0])
    palette = np.array([
        [242, 68, 78],
        [232, 34, 46],
        [144, 13, 22],
        [80, 6, 12],
        [30, 4, 7],
        [10, 2, 4],
    ], dtype=np.float32)
    rgb = np.stack([np.interp(t, stops, palette[:, c]) for c in range(3)], axis=-1)

    # Sculpted 3D cup shading: darker shadow fold along one half, warm translucent sheen on the opposite lobe.
    fold_sign = 1.0 if variant != 1 else -1.0
    cup_shadow = np.clip(-v_signed * fold_sign * 0.65 + 0.15, 0.0, 1.0) * np.sin(np.pi * t)
    cup_sheen = np.exp(-((v_signed * fold_sign - 0.38) / 0.36) ** 2) * np.sin(np.pi * np.clip(t * 1.1, 0.0, 1.0))
    rgb *= (1.0 - 0.38 * cup_shadow)[..., None]
    rgb += cup_sheen[..., None] * np.array([58.0, 10.0, 14.0])

    # Delicate central midrib highlight fading from throat into mid-body.
    vein = np.exp(-((y - spine) / 2.6) ** 2) * np.clip(1.0 - t * 1.15, 0.0, 1.0) * 0.24
    rgb += vein[..., None] * np.array([255.0, 115.0, 110.0])

    # Crisp luminous coral-pink / white-rose rim catching light on upturned ruffled petal edges.
    rim_reach = np.clip((0.88 - t) / 0.30, 0.0, 1.0) * np.clip(t / 0.08, 0.35, 1.0)
    lip_highlight = np.clip(rim_tight * 1.35 + rim_soft * 0.28, 0.0, 1.0) * rim_reach
    rgb = rgb * (1.0 - lip_highlight[..., None] * 0.85) + np.array([255.0, 150.0, 162.0]) * (lip_highlight[..., None] * 0.85)
    rgb += (rim_tight * rim_reach * 0.45)[..., None] * np.array([255.0, 220.0, 228.0])

    # Slight soft translucency right at the root collar so petals merge cleanly into the core halo.
    collar_fade = np.clip((x - 8.0) / 14.0, 0.72, 1.0)
    body = rgba(rgb, a * collar_fade)

    # Additive glow layer: bright coral-rose lip rim + warm throat bloom.
    halo_src = Image.fromarray(np.uint8(np.clip((rim_tight * rim_reach + a * (1.0 - t) ** 1.6 * 0.22) * 255, 0, 255)))
    halo = np.asarray(halo_src.filter(ImageFilter.GaussianBlur(5)), dtype=np.float32) / 255.0
    glow_alpha = np.clip(halo * 0.65 + rim_tight * rim_reach * 0.72, 0.0, 1.0)
    glow_rgb = np.broadcast_to(np.array([255.0, 82.0, 96.0]), rgb.shape)
    return body, rgba(glow_rgb, glow_alpha)


def core():
    # Tall 2.5:1 pale-gold/white 4-point diamond with scarlet-coral rim and internal dark slit.
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64.0) / 21.0
    dy = np.abs(y - 64.0) / 54.0
    d = dx + dy
    alpha = np.clip((1.01 - d) * 24.0, 0.0, 1.0)
    hot = np.clip(1.0 - d / 0.85, 0.0, 1.0)
    rgb = np.zeros((128, 128, 3), dtype=np.float32)
    rgb[:] = (255.0, 68.0, 56.0)
    inner = d < 0.84
    rgb[inner] = np.stack((255.0 + hot * 0.0, 218.0 + hot * 34.0, 150.0 + hot * 86.0), axis=-1)[inner]
    slit = (dx < 0.08) & (dy < 0.54)
    rgb[slit] = (14.0, 2.0, 4.0)
    body = rgba(rgb, alpha)

    # Soft golden-coral aura + faint circular collar halo ring around the diamond.
    dist = ((x - 64.0) / 24.0) ** 2 + ((y - 64.0) / 48.0) ** 2
    ring_r = np.hypot(x - 64.0, y - 64.0)
    collar_ring = np.exp(-((ring_r - 36.0) / 2.2) ** 2) * 0.55
    glow_alpha = np.clip(np.exp(-dist * 1.4) * 0.65 + collar_ring, 0.0, 1.0)
    glow_alpha[slit] = 0.0
    colors = np.broadcast_to(np.array([255.0, 132.0, 92.0]), rgb.shape)
    return body, rgba(colors, glow_alpha)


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
