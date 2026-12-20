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
    curves = [
        [[(8,54),(48,48),(102,12),(152,16)], [(152,16),(192,20),(214,48),(248,60)], [(248,60),(216,74),(194,108),(150,112)], [(150,112),(100,116),(48,80),(8,74)]],
        [[(8,55),(50,46),(106,10),(156,18)], [(156,18),(194,25),(216,52),(248,67)], [(248,67),(214,76),(190,106),(148,110)], [(148,110),(98,114),(48,80),(8,73)]],
        [[(8,55),(52,48),(104,18),(154,20)], [(154,20),(194,24),(216,49),(248,62)], [(248,62),(216,75),(192,104),(150,108)], [(150,108),(102,112),(50,79),(8,73)]],
    ][variant]
    polygon = np.concatenate([cubic(curve) for curve in curves])*3
    mask = Image.new('L', (768, 384))
    draw = ImageDraw.Draw(mask)
    draw.polygon([tuple(map(int, p)) for p in polygon], fill=255)
    mask = mask.resize(SIZE, Image.Resampling.LANCZOS)
    a = np.asarray(mask, dtype=np.float32)/255
    inside = np.asarray(mask.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(0.6)), dtype=np.float32)/255
    edge = np.clip(a-inside, 0, 1)
    y, x = np.mgrid[:128, :256]
    t = np.clip((x-8)/240, 0, 1)
    spine = 64+3*np.sin(t*3.2+variant)
    fold = np.exp(-((y-spine)/18)**2) * np.clip((t-.12)/.35, 0, 1)
    root = np.exp(-(t/.38)**2)
    vein = np.sin((y-spine)/(4+10*t)) * np.exp(-t*1.6)
    intensity = np.clip(0.95-0.18*fold+0.08*edge, 0.65, 1.0)
    rgb = np.stack(((196+56*root+8*vein)*intensity, (16+34*root+2*vein)*intensity, (26+20*root+2*vein)*intensity), axis=-1)
    body = rgba(rgb, a)
    weight = np.clip((t-.10)/.22, 0, 1) * (0.78+0.22*np.sin(t*9+variant)**2)
    hot = np.clip(edge*weight, 0, 1)
    halo_src = Image.fromarray(np.uint8(np.clip((hot*0.85+a*0.25)*255, 0, 255)))
    halo = np.asarray(halo_src.filter(ImageFilter.GaussianBlur(12)), dtype=np.float32)/255
    bleed = a*np.clip(1-t/.48, 0, 1)**1.8*0.85
    strength = np.clip(halo*1.35+bleed, 0, 1)
    rgb = np.stack((255*strength+255*hot, 18*strength+236*hot+50*bleed, 26*strength+232*hot+38*bleed), axis=-1)
    return body, rgba(rgb, np.maximum(strength, hot))


def core():
    y, x = np.mgrid[:128, :128]
    d = np.abs(x-64)/22 + np.abs(y-64)/48
    rgb = np.zeros((128, 128, 3), dtype=np.float32)
    alpha = np.zeros((128, 128), dtype=np.float32)
    for threshold, color in [(1.02, (215, 16, 36)), (.76, (255, 248, 224)), (.38, (18, 2, 5))]:
        selection = d < threshold
        rgb[selection] = color
        alpha[selection] = 1
    alpha = np.clip((1.05 - d) / 0.08, 0, 1) * (alpha > 0)
    rgb[(np.abs(x-64)<2) & (np.abs(y-64)<17)] = (8, 0, 3)
    body = rgba(rgb, alpha)
    dist = ((x-64)/32)**2+((y-64)/40)**2
    halo = np.exp(-dist*1.3)*0.85
    ring = np.exp(-((d-.62)/.12)**2)*0.85
    star = np.maximum(np.exp(-((x-64)/1.2)**2-((y-64)/28)**2), np.exp(-((y-64)/1.2)**2-((x-64)/20)**2))*0.60
    warm = np.maximum(ring, star)
    colors = np.stack((255*(halo+warm), 20*halo+244*warm, 38*halo+216*warm), axis=-1)
    opacity = np.clip(np.maximum(halo, warm), 0, 1)
    slit = (np.abs(x-64) < 2) & (np.abs(y-64) < 17)
    opacity[slit] = 0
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
