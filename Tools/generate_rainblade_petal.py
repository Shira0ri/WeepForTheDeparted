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
    return (1-t)**3*p[0] + 3*(1-t)**2*t*p[1] + 3*(1-t)*t**2*p[2] + t**3*p[3]


def rgba(rgb, alpha):
    a = np.uint8(np.clip(alpha*255, 0, 255))
    colors = np.uint8(np.clip(rgb, 0, 255))
    colors[a == 0] = 0
    return Image.fromarray(np.dstack((colors, a)), 'RGBA')


def petal(variant):
    # Concave-waisted, ruffled-shoulder, whip-tipped flame petals (3 balanced variants).
    curves = [
        [
            [(8, 60), (40, 56), (72, 20), (112, 11)],
            [(112, 11), (138, 5), (154, 24), (174, 20)],
            [(174, 20), (198, 16), (206, 54), (252, 58)],
            [(252, 58), (206, 66), (196, 106), (168, 110)],
            [(168, 110), (144, 114), (134, 100), (110, 112)],
            [(110, 112), (72, 102), (40, 72), (8, 68)],
        ],
        [
            [(8, 60), (42, 54), (76, 16), (118, 13)],
            [(118, 13), (144, 10), (158, 28), (178, 24)],
            [(178, 24), (200, 20), (208, 58), (252, 68)],
            [(252, 68), (206, 70), (194, 104), (164, 108)],
            [(164, 108), (140, 112), (128, 98), (106, 108)],
            [(106, 108), (70, 98), (42, 72), (8, 68)],
        ],
        [
            [(8, 60), (42, 56), (74, 24), (116, 16)],
            [(116, 16), (142, 11), (156, 28), (176, 25)],
            [(176, 25), (198, 22), (208, 55), (252, 61)],
            [(252, 61), (208, 69), (194, 100), (164, 104)],
            [(164, 104), (142, 108), (130, 95), (108, 104)],
            [(108, 104), (74, 96), (42, 72), (8, 68)],
        ],
    ][variant]
    polygon = np.concatenate([cubic(curve) for curve in curves]) * 3
    mask = Image.new('L', (768, 384))
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    a = np.asarray(mask, dtype=np.float32) / 255
    inside_thin = np.asarray(
        mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.5)),
        dtype=np.float32,
    ) / 255
    inside_soft = np.asarray(
        mask.filter(ImageFilter.MinFilter(11)).filter(ImageFilter.GaussianBlur(3.0)),
        dtype=np.float32,
    ) / 255
    edge = np.clip(a - inside_thin, 0, 1)
    rim_band = np.clip(a - inside_soft, 0, 1)
    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 8) / 242, 0, 1)
    spine = 64 + 4 * np.sin(t * 3.6 + variant)
    cup_clear = np.exp(-((t - 0.50) / 0.28) ** 2 - ((y - spine) / 28) ** 2)
    root = np.exp(-(t / 0.36) ** 2)
    silk_vein = np.exp(-((y - (spine - 14 * np.sin(t * 3.1))) / 5.5) ** 2) * np.clip((t - 0.15) / 0.30, 0, 1) * (1 - t * 0.5)
    # Gossamer translucent body: lighter/see-through in the cup, denser at ruffled margins & root.
    body_alpha = a * np.clip(0.58 - 0.26 * cup_clear + 0.24 * rim_band + 0.16 * root + 0.10 * silk_vein, 0.24, 0.86)
    rgb = np.stack(
        (
            205 + 48 * root + 36 * rim_band + 20 * silk_vein,
            18 + 38 * root + 32 * rim_band + 26 * silk_vein,
            26 + 24 * root + 30 * rim_band + 28 * silk_vein,
        ),
        axis=-1,
    )
    body = rgba(rgb, body_alpha)
    weight = np.clip((t - 0.08) / 0.20, 0, 1) * (0.76 + 0.24 * np.sin(t * 10 + variant) ** 2)
    hot = np.clip(edge * weight * 1.25 + silk_vein * 0.22 * a, 0, 1)
    halo_src = Image.fromarray(np.uint8(np.clip((edge * 0.90 + a * 0.28) * 255, 0, 255)))
    halo = np.asarray(halo_src.filter(ImageFilter.GaussianBlur(13)), dtype=np.float32) / 255
    bleed = a * np.clip(1 - t / 0.48, 0, 1) ** 1.7 * 0.88
    strength = np.clip(halo * 1.45 + bleed, 0, 1)
    glow_rgb = np.stack(
        (
            255 * strength + 255 * hot,
            22 * strength + 238 * hot + 56 * bleed,
            30 * strength + 236 * hot + 42 * bleed,
        ),
        axis=-1,
    )
    return body, rgba(glow_rgb, np.clip(np.maximum(strength, hot), 0, 1))


def core():
    # Concave 4-pointed star-diamond (astroid exponent 0.68) with sharp side & vertical spikes.
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64) / 36.0
    dy = np.abs(y - 64) / 55.0
    d = np.power(dx + 1e-6, 0.68) + np.power(dy + 1e-6, 0.68)
    rgb = np.zeros((128, 128, 3), dtype=np.float32)
    alpha = np.zeros((128, 128), dtype=np.float32)
    for threshold, color in [(1.02, (230, 18, 38)), (0.76, (255, 244, 198)), (0.62, (255, 255, 245)), (0.38, (18, 2, 6))]:
        selection = d < threshold
        rgb[selection] = color
        alpha[selection] = 1.0
    alpha = np.clip((1.05 - d) / 0.08, 0, 1) * (alpha > 0)
    rgb[d < 0.28] = (8, 0, 3)
    body = rgba(rgb, alpha)
    dist = ((x - 64) / 36) ** 2 + ((y - 64) / 44) ** 2
    halo = np.exp(-dist * 1.15) * 0.88
    ring = np.exp(-((d - 0.66) / 0.13) ** 2) * 0.90
    h_ray = np.exp(-((y - 64) / 1.4) ** 2 - ((x - 64) / 38) ** 2)
    v_ray = np.exp(-((x - 64) / 1.4) ** 2 - ((y - 64) / 50) ** 2)
    star = np.maximum(h_ray, v_ray) * 0.72
    warm = np.maximum(ring, star)
    colors = np.stack((255 * (halo + warm), 22 * halo + 240 * warm, 38 * halo + 196 * warm), axis=-1)
    opacity = np.clip(np.maximum(halo, warm), 0, 1)
    opacity[d < 0.34] = 0
    return body, rgba(colors, opacity)


def render():
    atlas = Image.new('RGBA', (256, 384))
    glow_atlas = Image.new('RGBA', (256, 384))
    for i in range(3):
        body, glow = petal(i)
        atlas.paste(body, (0, i*128))
        glow_atlas.paste(glow, (0, i*128))
    body, glow = core()
    return {'RainbladePetal.png': atlas, 'RainbladePetalGlow.png': glow_atlas, 'RainbladeCore.png': body, 'RainbladeCoreGlow.png': glow}


if __name__ == '__main__':
    TEXTURES.mkdir(parents=True, exist_ok=True)
    for name, image in render().items():
        image.save(TEXTURES / name)
