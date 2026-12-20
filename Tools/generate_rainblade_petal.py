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
    # The atlas keeps a stable root; each silhouette has a broad cup and a curved tip.
    bend = (-5, 5, -2)[variant]
    curves = [
        [(8, 61), (34, 57), (55, 24), (102, 21)],
        [(102, 21), (131, 15), (135, 30), (157, 29)],
        [(157, 29), (188, 27), (205, 60 + bend), (252, 60 + bend)],
        [(252, 60 + bend), (211, 67 + bend), (190, 101), (157, 99)],
        [(157, 99), (135, 98), (128, 112), (102, 107)],
        [(102, 107), (55, 104), (34, 71), (8, 67)],
    ]
    polygon = np.concatenate([cubic(curve) for curve in curves]) * 3
    mask = Image.new('L', (768, 384))
    ImageDraw.Draw(mask).polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    a = np.asarray(mask, dtype=np.float32) / 255
    inside = np.asarray(mask.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(0.6)), dtype=np.float32) / 255
    rim = np.clip(a - inside, 0, 1)
    y, x = np.mgrid[:128, :256]
    t = np.clip((x - 8) / 242, 0, 1)
    stops = np.array([0, 0.15, 0.40, 0.65, 0.86, 1])
    palette = np.array([[230,30,42], [255,56,56], [122,11,20], [74,6,11], [26,4,6], [10,2,3]])
    rgb = np.stack([np.interp(t, stops, palette[:, channel]) for channel in range(3)], axis=-1)
    spine = 64 + 2 * np.sin(t * 4 + variant)
    vein = np.exp(-((y - spine) / 2.2) ** 2) * (1 - t) * 0.12
    rim_weight = rim * np.clip((0.78 - t) / 0.35, 0, 1)
    rgb = rgb * (1 - rim_weight[..., None]) + np.array([255,77,77]) * rim_weight[..., None]
    rgb += vein[..., None] * np.array([255,70,55])
    body = rgba(rgb, a)
    halo_src = Image.fromarray(np.uint8(np.clip((rim_weight + a * (1-t) * 0.12) * 255, 0, 255)))
    halo = np.asarray(halo_src.filter(ImageFilter.GaussianBlur(6)), dtype=np.float32) / 255
    glow_alpha = np.clip(halo * 0.6 + rim_weight * 0.5, 0, 1)
    glow_rgb = np.broadcast_to(np.array([255, 50, 50]), rgb.shape)
    return body, rgba(glow_rgb, glow_alpha)



def core():
    # Four straight edges make the tall rhombus; the dark slit is internal.
    y, x = np.mgrid[:128, :128]
    dx = np.abs(x - 64) / 22.0
    dy = np.abs(y - 64) / 55.0
    d = dx + dy
    alpha = np.clip((1.01 - d) * 22, 0, 1)
    hot = np.clip(1 - d / 0.85, 0, 1)
    rgb = np.zeros((128, 128, 3), dtype=np.float32)
    rgb[:] = (255, 59, 47)
    inner = d < 0.83
    rgb[inner] = np.stack((255 + hot * 0, 212 + hot * 34, 138 + hot * 76), axis=-1)[inner]
    slit = (dx < 0.075) & (dy < 0.52)
    rgb[slit] = (15, 2, 4)
    body = rgba(rgb, alpha)
    dist = ((x - 64) / 24) ** 2 + ((y - 64) / 48) ** 2
    glow_alpha = np.exp(-dist * 1.4) * 0.65
    glow_alpha[slit] = 0
    colors = np.broadcast_to(np.array([255, 110, 68]), rgb.shape)
    return body, rgba(colors, glow_alpha)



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
