"""Original procedural Rainblade flower textures (Crimson Knot 5-petal + bold 4-pt diamond)."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

try:
    from scipy.ndimage import distance_transform_edt as _edt
except ImportError:
    _edt = None

ROOT = Path(__file__).resolve().parents[1]
TEXTURES = ROOT / 'Assets' / 'Textures'

# High-res authoring canvas matches approved render_previews.py ratios 1:1.
PETAL_HI_SIZE = (512, 420)
PETAL_OUT_SIZE = (256, 210)
PETAL_ROWS = 3
CORE_SIZE = 256
HALO_SIZE = 128

PETAL_ROOT_X_HI = 26.0
PETAL_TIP_X_HI = 492.0
PETAL_LENGTH_HI = PETAL_TIP_X_HI - PETAL_ROOT_X_HI  # 466.0 -> 233.0 at PETAL_OUT_SIZE

# Control points in units of L relative to (rx, cy), +Y = clockwise in screen space.
UPPER_REL = [
    (0.06, -0.04),
    (0.18, -0.11),
    (0.26, -0.17),
    (0.31, -0.215),
    (0.37, -0.265),
    (0.45, -0.345),
    (0.54, -0.315),
    (0.64, -0.280),
    (0.71, -0.110),
    (0.80, -0.040),
    (0.88, 0.025),
    (0.95, 0.110),
    (1.00, 0.175),
]

LOWER_REL = [
    (1.00, 0.175),
    (0.92, 0.140),
    (0.84, 0.095),
    (0.76, 0.120),
    (0.67, 0.145),
    (0.60, 0.285),
    (0.48, 0.300),
    (0.40, 0.310),
    (0.35, 0.255),
    (0.31, 0.215),
    (0.25, 0.165),
    (0.17, 0.105),
    (0.06, 0.04),
]

DIAMOND_P = 0.60
DIAMOND_RX = 0.50
DIAMOND_RY = 0.68


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def cubic(points, samples=120):
    t = np.linspace(0.0, 1.0, samples)[:, None]
    out = []
    for i in range(0, len(points) - 1, 3):
        p0, p1, p2, p3 = [np.asarray(p, dtype=np.float64) for p in points[i : i + 4]]
        c = (
            ((1.0 - t) ** 3) * p0
            + 3.0 * ((1.0 - t) ** 2) * t * p1
            + 3.0 * (1.0 - t) * (t ** 2) * p2
            + (t ** 3) * p3
        )
        out.append(c if i == 0 else c[1:])
    return np.vstack(out)


def rgba_unit(arr):
    out = np.clip(arr, 0.0, 1.0)
    a = np.uint8(np.round(out[..., 3] * 255.0))
    rgb = np.uint8(np.round(out[..., :3] * 255.0))
    rgb[a == 0] = 0
    return Image.fromarray(np.dstack((rgb, a)), 'RGBA')


def _distance_transforms(mask):
    if _edt is not None:
        return (
            _edt(mask > 0.5).astype(np.float32),
            _edt(mask <= 0.5).astype(np.float32),
        )
    dist_in = np.zeros_like(mask)
    cur = Image.fromarray((mask > 0.5).astype(np.uint8) * 255)
    for _ in range(55):
        cur = cur.filter(ImageFilter.MinFilter(3))
        dist_in += (np.asarray(cur) > 128).astype(np.float32)
    dist_out = np.zeros_like(mask)
    cur2 = Image.fromarray((mask <= 0.5).astype(np.uint8) * 255)
    for _ in range(30):
        cur2 = cur2.filter(ImageFilter.MinFilter(3))
        dist_out += (np.asarray(cur2) > 128).astype(np.float32)
    return dist_in, dist_out


def build_petal_mask():
    w, h = PETAL_HI_SIZE
    ss = 2
    W, H = w * ss, h * ss
    cy = H * 0.5
    rx = PETAL_ROOT_X_HI * ss
    L = PETAL_LENGTH_HI * ss

    upper = cubic([(rx + x * L, cy + y * L) for x, y in UPPER_REL], samples=90)
    lower = cubic([(rx + x * L, cy + y * L) for x, y in LOWER_REL], samples=90)
    all_pts = np.vstack([upper, lower[1:]])

    img = Image.new('L', (W, H), 0)
    ImageDraw.Draw(img).polygon([(float(x), float(y)) for x, y in all_pts], fill=255)
    mask = np.asarray(img.resize((w, h), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    dist_in, dist_out = _distance_transforms(mask)
    return mask, dist_in, dist_out, PETAL_ROOT_X_HI, h * 0.5, PETAL_LENGTH_HI


def petal_variant(mask, dist_in, dist_out, rx, cy_p, L, variant):
    h, w = mask.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = np.clip((xx - rx) / max(L, 1.0), 0.0, 1.0)
    spine_y = cy_p + L * (0.175 * (u ** 2.4))
    v = (yy - spine_y) / max(L * 0.30, 1.0)

    outer_rim = np.exp(-((dist_in - 3.5) / 2.8) ** 2) * mask * smoothstep(0.18, 0.30, u)
    inner_contour = (
        np.exp(-((dist_in - 18.0) / 3.0) ** 2)
        * mask
        * smoothstep(0.24, 0.36, u)
        * smoothstep(0.92, 0.68, u)
    )
    vein = np.exp(-(v / 0.11) ** 2) * smoothstep(0.10, 0.28, u) * smoothstep(0.96, 0.65, u)
    sheen = np.exp(-((v + 0.24) / 0.25) ** 2) * smoothstep(0.14, 0.38, u) * smoothstep(0.95, 0.62, u)
    root_glow = np.exp(-((u / 0.30) ** 2))
    tip_hot = smoothstep(0.68, 0.98, u)
    fine_ink = 0.012 * np.sin(v * 34.0 + u * 9.0 + variant * 1.1) * smoothstep(0.20, 0.45, u)

    body = np.zeros((h, w, 4), dtype=np.float32)
    body[..., 0] = (
        0.26
        + 0.34 * root_glow
        + 0.16 * sheen
        - 0.13 * vein
        + fine_ink
        + 0.42 * outer_rim
        + 0.30 * inner_contour
        + 0.22 * tip_hot * outer_rim
    )
    body[..., 1] = 0.02 + 0.05 * root_glow + 0.02 * sheen + 0.15 * outer_rim + 0.10 * inner_contour + 0.14 * tip_hot * outer_rim
    body[..., 2] = 0.03 + 0.04 * root_glow + 0.03 * sheen + 0.18 * outer_rim + 0.12 * inner_contour + 0.16 * tip_hot * outer_rim
    body[..., 3] = mask

    edge_halo = (
        np.exp(-(dist_out / 9.0) ** 2) * (1.0 - mask) * smoothstep(0.22, 0.34, u)
        + outer_rim * 0.72
        + inner_contour * 0.42
    )
    glow = np.zeros((h, w, 4), dtype=np.float32)
    glow[..., 0] = 1.0
    glow[..., 1] = 0.14 + 0.34 * outer_rim + 0.24 * tip_hot
    glow[..., 2] = 0.20 + 0.32 * outer_rim + 0.22 * tip_hot
    glow[..., 3] = np.clip(edge_halo * 0.65, 0.0, 1.0)

    body_img = _zero_transparent(rgba_unit(body).resize(PETAL_OUT_SIZE, Image.Resampling.LANCZOS))
    glow_img = _zero_transparent(
        rgba_unit(glow).resize(PETAL_OUT_SIZE, Image.Resampling.LANCZOS),
        clear_border=True,
    )
    return body_img, glow_img


def _zero_transparent(img, clear_border=False):
    arr = np.asarray(img).copy()
    if clear_border:
        arr[0, :, :] = 0
        arr[-1, :, :] = 0
        arr[:, -1, :] = 0
    arr[arr[..., 3] == 0] = 0
    return Image.fromarray(arr, 'RGBA')


def build_core(size=CORE_SIZE):
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    dx = (x - size * 0.5) / (size * 0.5)
    dy = (y - size * 0.5) / (size * 0.5)

    d_val = (np.abs(dx) / DIAMOND_RX) ** DIAMOND_P + (np.abs(dy) / DIAMOND_RY) ** DIAMOND_P
    inner_void = 1.0 - smoothstep(0.76, 0.94, d_val)
    diamond_mask = 1.0 - smoothstep(0.95, 1.05, d_val)

    rim_hot = np.exp(-((d_val - 0.99) / 0.085) ** 2)
    rim_crimson = np.exp(-((d_val - 1.03) / 0.18) ** 2)
    outer_spill = np.exp(-((np.maximum(d_val - 1.0, 0.0)) / 0.36) ** 2) * (1.0 - inner_void)

    body = np.zeros((size, size, 4), dtype=np.float32)
    r_col = np.clip(rim_crimson + rim_hot, 0.0, 1.0)
    g_col = np.clip(0.18 * rim_crimson + 0.72 * rim_hot, 0.0, 1.0)
    b_col = np.clip(0.24 * rim_crimson + 0.78 * rim_hot, 0.0, 1.0)
    body[..., 0] = r_col * (1.0 - inner_void) + 0.01 * inner_void
    body[..., 1] = g_col * (1.0 - inner_void) + 0.003 * inner_void
    body[..., 2] = b_col * (1.0 - inner_void) + 0.006 * inner_void
    body[..., 3] = np.clip(np.maximum(diamond_mask, rim_crimson * 0.95), 0.0, 1.0)

    glow = np.zeros((size, size, 4), dtype=np.float32)
    glow[..., 0] = 1.0
    glow[..., 1] = 0.16 + 0.52 * rim_hot
    glow[..., 2] = 0.22 + 0.58 * rim_hot
    glow[..., 3] = np.clip(rim_hot * 0.90 + rim_crimson * 0.65 + outer_spill * 0.55, 0.0, 1.0)

    # White-rose pop-in burst flash matching approved render_pop_v7.py overlay.
    rim_flash = np.exp(-((d_val - 0.98) / 0.14) ** 2)
    core_star = np.exp(-((dx / 0.14) ** 2 + (dy / 0.20) ** 2))
    flash = np.zeros((size, size, 4), dtype=np.float32)
    flash[..., 0] = 1.0
    flash[..., 1] = 0.75 + 0.25 * core_star
    flash[..., 2] = 0.82 + 0.18 * core_star
    flash[..., 3] = np.clip(rim_flash * 0.95 + core_star * 0.85, 0.0, 1.0)

    return rgba_unit(body), rgba_unit(glow), rgba_unit(flash)


def build_void_halo(size=HALO_SIZE):
    y, x = np.mgrid[:size, :size].astype(np.float32)
    radius = np.hypot(x - size * 0.5, y - size * 0.5) / (size * 0.5)
    halo = np.zeros((size, size, 4), dtype=np.float32)
    halo[..., 3] = (1.0 - smoothstep(0.35, 1.0, radius)) * 0.80
    return rgba_unit(halo)


def render():
    pw, ph = PETAL_OUT_SIZE
    atlas = Image.new('RGBA', (pw, ph * PETAL_ROWS))
    glow_atlas = Image.new('RGBA', (pw, ph * PETAL_ROWS))
    mask, dist_in, dist_out, rx, cy_p, L = build_petal_mask()
    for i in range(PETAL_ROWS):
        body, glow = petal_variant(mask, dist_in, dist_out, rx, cy_p, L, i)
        atlas.paste(body, (0, i * ph))
        glow_atlas.paste(glow, (0, i * ph))
    core_body, core_glow, core_flash = build_core()
    return {
        'RainbladePetal.png': atlas,
        'RainbladePetalGlow.png': glow_atlas,
        'RainbladeCore.png': core_body,
        'RainbladeCoreGlow.png': core_glow,
        'RainbladeCoreFlash.png': core_flash,
        'RainbladeVoidHalo.png': build_void_halo(),
    }


if __name__ == '__main__':
    TEXTURES.mkdir(parents=True, exist_ok=True)
    for name, image in render().items():
        image.save(TEXTURES / name)
