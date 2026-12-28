"""Original procedural Rainblade flower textures (Crimson Knot 5-petal + bold 4-pt diamond)."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
TEXTURES = ROOT / 'Assets' / 'Textures'

PETAL_HI_SIZE = (512, 420)
PETAL_OUT_SIZE = (256, 210)
PETAL_ROWS = 3
CORE_SIZE = 256
HALO_SIZE = 128
INK_SPLASH_HI_SIZE = (768, 448)
INK_SPLASH_OUT_SIZE = (384, 224)
INK_SPLASH_ROWS = 3
INK_SPLASH_ORIGIN_X_RATIO = 0.28
INK_SPLASH_ORIGIN_Y_RATIO = 0.50

PETAL_ROOT_X_HI = 26.0
PETAL_TIP_X_HI = 492.0
PETAL_LENGTH_HI = PETAL_TIP_X_HI - PETAL_ROOT_X_HI  # 466.0 -> 233.0 at PETAL_OUT_SIZE
PETAL_WIDTH_SCALE = 0.30
PETAL_SPINE_HOOK = 0.175
PETAL_SPINE_POWER = 2.4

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


def _edt_1d(f):
    """Exact 1D squared Euclidean distance transform (Felzenszwalb-Huttenlocher)."""
    n = len(f)
    v = [0] * n
    z = [0.0] * (n + 1)
    inf = float('inf')
    neg_inf = float('-inf')
    k = -1
    for q in range(n):
        fq = f[q]
        if fq == inf:
            continue
        while k >= 0:
            r = v[k]
            s = ((fq + q * q) - (f[r] + r * r)) / (2.0 * (q - r))
            if s <= z[k]:
                k -= 1
            else:
                k += 1
                v[k] = q
                z[k] = s
                z[k + 1] = inf
                break
        if k < 0:
            k = 0
            v[0] = q
            z[0] = neg_inf
            z[1] = inf
    if k < 0:
        return [inf] * n
    out = [0.0] * n
    k = 0
    for q in range(n):
        while z[k + 1] < q:
            k += 1
        r = v[k]
        d = q - r
        out[q] = d * d + f[r]
    return out


def exact_edt_2d(foreground):
    """Exact deterministic 2D EDT from foreground pixels to nearest False pixel."""
    h, w = foreground.shape
    inf = float('inf')
    grid = [[0.0 if not cell else inf for cell in row] for row in foreground.tolist()]
    for y in range(h):
        grid[y] = _edt_1d(grid[y])
    col = [0.0] * h
    for x in range(w):
        for y in range(h):
            col[y] = grid[y][x]
        res = _edt_1d(col)
        for y in range(h):
            grid[y][x] = res[y]
    return np.sqrt(np.asarray(grid, dtype=np.float64)).astype(np.float32)


def _distance_transforms(mask):
    fg = mask > 0.5
    return exact_edt_2d(fg), exact_edt_2d(~fg)


def petal_outline_points(scale=1):
    cy = PETAL_HI_SIZE[1] * scale * 0.5
    rx = PETAL_ROOT_X_HI * scale
    length = PETAL_LENGTH_HI * scale
    upper = cubic([(rx + x * length, cy + y * length) for x, y in UPPER_REL], samples=90)
    lower = cubic([(rx + x * length, cy + y * length) for x, y in LOWER_REL], samples=90)
    return np.vstack([upper, lower[1:]])


def build_petal_mask_only():
    w, h = PETAL_HI_SIZE
    ss = 2
    all_pts = petal_outline_points(scale=ss)
    img = Image.new('L', (w * ss, h * ss), 0)
    ImageDraw.Draw(img).polygon([(float(x), float(y)) for x, y in all_pts], fill=255)
    mask = np.asarray(img.resize((w, h), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    return mask, PETAL_ROOT_X_HI, h * 0.5, PETAL_LENGTH_HI


def build_petal_mask():
    mask, rx, cy_p, length = build_petal_mask_only()
    dist_in, dist_out = _distance_transforms(mask)
    return mask, dist_in, dist_out, rx, cy_p, length


def _petal_shared_fields(mask, dist_in, dist_out, rx, cy_p, length):
    h, w = mask.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = np.clip((xx - rx) / max(length, 1.0), 0.0, 1.0)
    spine_y = cy_p + length * (PETAL_SPINE_HOOK * (u ** PETAL_SPINE_POWER))
    v = (yy - spine_y) / max(length * PETAL_WIDTH_SCALE, 1.0)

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
    fine_mask = smoothstep(0.20, 0.45, u)

    base_body = np.zeros((h, w, 4), dtype=np.float32)
    base_body[..., 0] = (
        0.26
        + 0.34 * root_glow
        + 0.16 * sheen
        - 0.13 * vein
        + 0.42 * outer_rim
        + 0.30 * inner_contour
        + 0.22 * tip_hot * outer_rim
    )
    base_body[..., 1] = (
        0.02
        + 0.05 * root_glow
        + 0.02 * sheen
        + 0.15 * outer_rim
        + 0.10 * inner_contour
        + 0.14 * tip_hot * outer_rim
    )
    base_body[..., 2] = (
        0.03
        + 0.04 * root_glow
        + 0.03 * sheen
        + 0.18 * outer_rim
        + 0.12 * inner_contour
        + 0.16 * tip_hot * outer_rim
    )
    base_body[..., 3] = mask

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
    glow_img = _zero_transparent(
        rgba_unit(glow).resize(PETAL_OUT_SIZE, Image.Resampling.LANCZOS),
        clear_border=True,
    )
    return base_body, u, v, fine_mask, glow_img


def _zero_transparent(img, clear_border=False):
    arr = np.asarray(img).copy()
    if clear_border:
        arr[0, :, :] = 0
        arr[-1, :, :] = 0
        arr[:, 0, :] = 0
        arr[:, -1, :] = 0
    arr[arr[..., 3] == 0] = 0
    return Image.fromarray(arr, 'RGBA')


def build_core(size=CORE_SIZE):
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    half = (size - 1) * 0.5
    dx = (x - half) / half
    dy = (y - half) / half
    edge_fade = 1.0 - smoothstep(0.86, 0.98, np.maximum(np.abs(dx), np.abs(dy)))

    d_val = (np.abs(dx) / DIAMOND_RX) ** DIAMOND_P + (np.abs(dy) / DIAMOND_RY) ** DIAMOND_P
    outer_mask = 1.0 - smoothstep(0.96, 1.04, d_val)
    mid_white_mask = 1.0 - smoothstep(0.75, 0.81, d_val)

    d_inner = (np.abs(dx) / (DIAMOND_RX * 0.28)) ** 0.80 + (
        np.abs(dy) / (DIAMOND_RY * 0.34)
    ) ** 0.80
    inner_core_mask = 1.0 - smoothstep(0.92, 1.06, d_inner)

    rim_hot = np.exp(-((d_val - 0.99) / 0.085) ** 2)
    rim_crimson = np.exp(-((d_val - 1.03) / 0.16) ** 2)
    outer_spill = np.exp(-((np.maximum(d_val - 1.0, 0.0)) / 0.36) ** 2) * (1.0 - mid_white_mask)

    # Multi-layered diamond: crimson outer shell -> warm white middle ring -> crimson inner core.
    outer_shade = smoothstep(0.80, 1.04, d_val)
    outer_r = 0.94 - 0.10 * outer_shade
    outer_g = 0.23 - 0.09 * outer_shade
    outer_b = 0.22 - 0.07 * outer_shade

    white_r, white_g, white_b = 1.00, 0.98, 0.90

    core_shade = smoothstep(0.65, 1.02, d_inner)
    core_r = 0.95 - 0.13 * core_shade
    core_g = 0.25 - 0.11 * core_shade
    core_b = 0.19 - 0.07 * core_shade

    r_col = outer_r * (1.0 - mid_white_mask) + white_r * mid_white_mask
    g_col = outer_g * (1.0 - mid_white_mask) + white_g * mid_white_mask
    b_col = outer_b * (1.0 - mid_white_mask) + white_b * mid_white_mask

    r_col = r_col * (1.0 - inner_core_mask) + core_r * inner_core_mask
    g_col = g_col * (1.0 - inner_core_mask) + core_g * inner_core_mask
    b_col = b_col * (1.0 - inner_core_mask) + core_b * inner_core_mask

    body = np.zeros((size, size, 4), dtype=np.float32)
    body[..., 0] = np.clip(r_col, 0.0, 1.0)
    body[..., 1] = np.clip(g_col, 0.0, 1.0)
    body[..., 2] = np.clip(b_col, 0.0, 1.0)
    body[..., 3] = np.clip(np.maximum(outer_mask, rim_crimson * 0.80), 0.0, 1.0) * edge_fade

    glow = np.zeros((size, size, 4), dtype=np.float32)
    glow[..., 0] = 1.0
    glow[..., 1] = 0.16 + 0.52 * rim_hot
    glow[..., 2] = 0.22 + 0.58 * rim_hot
    glow[..., 3] = (
        np.clip(rim_hot * 0.90 + rim_crimson * 0.65 + outer_spill * 0.55, 0.0, 1.0) * edge_fade
    )

    rim_flash = np.exp(-((d_val - 0.98) / 0.14) ** 2)
    core_star = np.exp(-((dx / 0.14) ** 2 + (dy / 0.20) ** 2))
    flash = np.zeros((size, size, 4), dtype=np.float32)
    flash[..., 0] = 1.0
    flash[..., 1] = 0.75 + 0.25 * core_star
    flash[..., 2] = 0.82 + 0.18 * core_star
    flash[..., 3] = np.clip(rim_flash * 0.95 + core_star * 0.85, 0.0, 1.0) * edge_fade

    return (
        _zero_transparent(rgba_unit(body), clear_border=True),
        _zero_transparent(rgba_unit(glow), clear_border=True),
        _zero_transparent(rgba_unit(flash), clear_border=True),
    )


def build_void_halo(size=HALO_SIZE):
    y, x = np.mgrid[:size, :size].astype(np.float32)
    half = (size - 1) * 0.5
    radius = np.hypot(x - half, y - half) / half
    halo = np.zeros((size, size, 4), dtype=np.float32)
    halo[..., 3] = (1.0 - smoothstep(0.35, 1.0, radius)) * 0.80
    return rgba_unit(halo)


def _value_noise_2d(h, w, grid_h, grid_w, rng):
    """Smooth bilinear value noise on [0, 1] with deterministic RNG."""
    coarse = rng.random((grid_h + 1, grid_w + 1), dtype=np.float32)
    y = np.linspace(0.0, grid_h, h, endpoint=False, dtype=np.float32)
    x = np.linspace(0.0, grid_w, w, endpoint=False, dtype=np.float32)
    yi = np.floor(y).astype(np.int32)
    xi = np.floor(x).astype(np.int32)
    fy = y - yi
    fx = x - xi
    fy = fy * fy * (3.0 - 2.0 * fy)
    fx = fx * fx * (3.0 - 2.0 * fx)
    c00 = coarse[yi[:, None], xi[None, :]]
    c10 = coarse[yi[:, None], xi[None, :] + 1]
    c01 = coarse[yi[:, None] + 1, xi[None, :]]
    c11 = coarse[yi[:, None] + 1, xi[None, :] + 1]
    top = c00 + (c10 - c00) * fx[None, :]
    bot = c01 + (c11 - c01) * fx[None, :]
    return top + (bot - top) * fy[:, None]


def _fbm_2d(h, w, octaves, rng):
    """Multi-octave bilinear fBm on [0, 1]."""
    acc = np.zeros((h, w), dtype=np.float32)
    weight_sum = 0.0
    for grid_h, grid_w, weight in octaves:
        acc += _value_noise_2d(h, w, grid_h, grid_w, rng) * weight
        weight_sum += weight
    return acc / max(weight_sum, 1e-6)


def _sample_warped(field, warp_x, warp_y):
    """Bilinearly resample a 2D array with per-pixel displacement."""
    h, w = field.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    sx = np.clip(xx + warp_x, 0.0, w - 1.001)
    sy = np.clip(yy + warp_y, 0.0, h - 1.001)
    x0 = np.floor(sx).astype(np.int32)
    y0 = np.floor(sy).astype(np.int32)
    fx = sx - x0
    fy = sy - y0
    c00 = field[y0, x0]
    c10 = field[y0, x0 + 1]
    c01 = field[y0 + 1, x0]
    c11 = field[y0 + 1, x0 + 1]
    return (c00 + (c10 - c00) * fx) * (1.0 - fy) + (c01 + (c11 - c01) * fx) * fy


def _paint_organic_ribbon(field, xx, yy, p0, p1, p2, w0, w1, warp_n, bristle_n, dry_strength):
    """Accumulate an undulating, organic liquid/brush ribbon into field."""
    samples = 48
    ts = np.linspace(0.0, 1.0, samples, dtype=np.float32)
    omt = 1.0 - ts
    pts_x = (omt * omt) * p0[0] + 2.0 * omt * ts * p1[0] + (ts * ts) * p2[0]
    pts_y = (omt * omt) * p0[1] + 2.0 * omt * ts * p1[1] + (ts * ts) * p2[1]
    # Organic undulating width (swells slightly rather than forming a rigid cone).
    wave = 0.86 + 0.24 * np.sin(ts * 11.0 + p1[1] * 0.07)
    widths = (w0 * (1.0 - ts) ** 0.75 + w1 * ts) * wave

    pad = max(w0, w1) * 3.0
    min_x = max(0, int(np.floor(pts_x.min() - pad)))
    max_x = min(field.shape[1], int(np.ceil(pts_x.max() + pad)))
    min_y = max(0, int(np.floor(pts_y.min() - pad)))
    max_y = min(field.shape[0], int(np.ceil(pts_y.max() + pad)))
    if min_x >= max_x or min_y >= max_y:
        return

    sub_x = xx[min_y:max_y, min_x:max_x]
    sub_y = yy[min_y:max_y, min_x:max_x]
    sub_warp = warp_n[min_y:max_y, min_x:max_x]
    sub_bristle = bristle_n[min_y:max_y, min_x:max_x]
    best = np.zeros_like(sub_x, dtype=np.float32)

    for i in range(samples - 1):
        ax, ay = float(pts_x[i]), float(pts_y[i])
        bx, by = float(pts_x[i + 1]), float(pts_y[i + 1])
        vx, vy = bx - ax, by - ay
        seg_len2 = max(vx * vx + vy * vy, 1e-4)
        proj = np.clip(((sub_x - ax) * vx + (sub_y - ay) * vy) / seg_len2, 0.0, 1.0)
        dx = sub_x - (ax + proj * vx)
        dy = sub_y - (ay + proj * vy)
        t_seg = float(ts[i]) + proj * float(ts[i + 1] - ts[i])
        rad = (float(widths[i]) + proj * float(widths[i + 1] - widths[i])) * (
            0.72 + 0.56 * sub_warp
        )
        dist = np.sqrt(dx * dx + dy * dy)
        cov = 1.0 - smoothstep(rad * 0.55, rad * 1.18, dist)
        if dry_strength > 0.0:
            bristle = 1.0 - dry_strength * (0.28 + 0.72 * (t_seg ** 1.15)) * (1.0 - sub_bristle)
            cov = cov * np.clip(bristle, 0.0, 1.0)
        best = np.maximum(best, cov)

    field[min_y:max_y, min_x:max_x] = np.maximum(field[min_y:max_y, min_x:max_x], best)


def _paint_ink_drop(field, xx, yy, cx, cy, angle, rx, ry, noise_field):
    """Accumulate an organic, slightly irregular liquid ink droplet."""
    bound = int(np.ceil(max(rx, ry) * 2.4)) + 2
    min_x = max(0, int(np.floor(cx)) - bound)
    max_x = min(field.shape[1], int(np.ceil(cx)) + bound)
    min_y = max(0, int(np.floor(cy)) - bound)
    max_y = min(field.shape[0], int(np.ceil(cy)) + bound)
    if min_x >= max_x or min_y >= max_y:
        return
    ca, sa = float(np.cos(angle)), float(np.sin(angle))
    dx = xx[min_y:max_y, min_x:max_x] - cx
    dy = yy[min_y:max_y, min_x:max_x] - cy
    lx = dx * ca + dy * sa
    ly = -dx * sa + dy * ca
    n_local = noise_field[min_y:max_y, min_x:max_x]
    wobble = 0.80 + 0.42 * n_local
    norm_r = np.sqrt((lx / (max(rx, 0.8) * wobble)) ** 2 + (ly / (max(ry, 0.8) * wobble)) ** 2)
    cov = 1.0 - smoothstep(0.68, 1.08, norm_r)
    field[min_y:max_y, min_x:max_x] = np.maximum(field[min_y:max_y, min_x:max_x], cov)


def build_ink_splash_variant(variant_index):
    """Synthesize a painterly directional (+X) sumi-e brushstroke + liquid splatter variant."""
    w, h = INK_SPLASH_HI_SIZE
    rng = np.random.default_rng(701 + variant_index * 97)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    ox = w * INK_SPLASH_ORIGIN_X_RATIO
    oy = h * INK_SPLASH_ORIGIN_Y_RATIO

    # Multi-scale organic noise & crisp dry-brush bristle grain running along +X.
    fbm_organic = _fbm_2d(
        h, w, [(7, 9, 0.44), (16, 20, 0.30), (36, 44, 0.16), (76, 88, 0.10)], rng
    )
    fbm_fine = _fbm_2d(h, w, [(28, 28, 0.50), (72, 72, 0.50)], rng)
    # High-frequency horizontal bristle tracks (many rows, few cols -> crisp streaky brush hairs).
    bristle_coarse = _fbm_2d(h, w, [(38, 4, 0.55), (86, 7, 0.45)], rng)
    bristle_fine = _fbm_2d(h, w, [(140, 8, 0.58), (240, 14, 0.42)], rng)
    bristle_grain = 0.45 * bristle_coarse + 0.55 * bristle_fine

    # Gentle liquid domain warp (more along X to stretch fluid motion, softer along Y).
    warp_x = (_fbm_2d(h, w, [(8, 10, 0.60), (20, 24, 0.40)], rng) - 0.5) * 34.0
    warp_y = (_fbm_2d(h, w, [(8, 10, 0.60), (20, 24, 0.40)], rng) - 0.5) * 26.0

    body = np.zeros((h, w), dtype=np.float32)

    # 1. Layered overlapping sumi-e brush bands swept along +X (uneven staggered entry/exit,
    #    no boxy rectangle — wider around the impact, breaking into frayed bristle tails forward).
    band_offsets = [-0.20, -0.13, -0.06, 0.0, 0.06, 0.13, 0.20]
    for idx, y_off in enumerate(band_offsets):
        edge_factor = abs(y_off) / 0.20
        start_x = ox - w * float(rng.uniform(0.11, 0.20)) * (1.0 - 0.25 * edge_factor)
        end_x = ox + w * float(rng.uniform(0.42, 0.63)) * (1.0 - 0.28 * edge_factor)
        cy_band = oy + h * (y_off + float(rng.uniform(-0.025, 0.025)))
        curve_y = float(rng.uniform(-h * 0.045, h * 0.045))
        p0 = (max(w * 0.06, start_x), cy_band)
        p1 = (0.5 * (p0[0] + end_x), cy_band + curve_y)
        p2 = (min(w * 0.92, end_x), cy_band + curve_y * 1.15)
        w0 = h * float(rng.uniform(0.055, 0.088)) * (1.0 - 0.30 * edge_factor)
        w1 = h * float(rng.uniform(0.016, 0.036)) * (1.0 - 0.20 * edge_factor)
        dry = 0.52 + 0.34 * edge_factor
        _paint_organic_ribbon(
            body, xx, yy, p0, p1, p2, w0, w1, fbm_organic, bristle_grain, dry_strength=dry
        )

    # 2. Expressive flowing liquid splash streams & trailing bristle whips (Image 1 & 3 feel).
    for ang_lo, ang_hi, len_lo, len_hi, w0_r, w1_r in (
        (-0.22, 0.22, 0.48, 0.62, 0.064, 0.010),
        (-0.46, -0.22, 0.34, 0.50, 0.052, 0.010),
        (0.22, 0.46, 0.34, 0.50, 0.052, 0.010),
        (-0.62, -0.40, 0.22, 0.34, 0.038, 0.008),
        (0.40, 0.62, 0.22, 0.34, 0.038, 0.008),
    ):
        ang = float(rng.uniform(ang_lo, ang_hi))
        length = w * float(rng.uniform(len_lo, len_hi))
        sx = ox + float(rng.uniform(-w * 0.05, w * 0.06))
        sy = oy + float(rng.uniform(-h * 0.11, h * 0.11))
        bend = ang + float(rng.uniform(-0.30, 0.30))
        mx = float(np.clip(sx + np.cos(bend) * length * 0.52, w * 0.08, w * 0.90))
        my = float(np.clip(sy + np.sin(bend) * length * 0.52, h * 0.13, h * 0.87))
        ex = float(np.clip(sx + np.cos(ang) * length, w * 0.10, w * 0.93))
        ey = float(np.clip(sy + np.sin(ang) * length, h * 0.12, h * 0.88))
        _paint_organic_ribbon(
            body,
            xx,
            yy,
            (sx, sy),
            (mx, my),
            (ex, ey),
            h * w0_r,
            h * w1_r,
            fbm_organic,
            bristle_grain,
            dry_strength=0.68,
        )

    # 3. Organic wet-ink impact core & scalloped liquid lobes around the flower origin.
    impact_dx = (xx - (ox + w * 0.02)) / (w * 0.17)
    impact_dy = (yy - oy) / (h * 0.23)
    impact_r = np.sqrt(impact_dx * impact_dx + impact_dy * impact_dy)
    impact_pool = 1.0 - smoothstep(0.48, 1.06, impact_r + (fbm_organic - 0.5) * 0.62)
    body = np.maximum(body, impact_pool * 0.95)

    for _ in range(12):
        ang = float(rng.uniform(-np.pi, np.pi))
        dist = h * float(rng.uniform(0.14, 0.27)) * (1.0 + 0.45 * max(np.cos(ang), 0.0))
        cx = ox + w * 0.04 + np.cos(ang) * dist
        cy = oy + np.sin(ang) * dist * 0.86
        rad = float(rng.uniform(10.0, 24.0))
        _paint_ink_drop(
            body, xx, yy, cx, cy, ang, rad * float(rng.uniform(0.9, 1.4)), rad, fbm_fine
        )

    # Apply domain warp so all strokes and lobes have organic painterly contours.
    warped = _sample_warped(body, warp_x, warp_y)

    # Carve crisp dry-brush bristle gaps in the outer edges & forward trailing half (+X),
    # matching the torn sumi-e brushstroke texture in references 2 & 4.
    forward_t = smoothstep(ox + w * 0.06, ox + w * 0.58, xx)
    back_t = smoothstep(ox - w * 0.04, ox - w * 0.22, xx)
    outer_y = smoothstep(h * 0.14, h * 0.34, np.abs(yy - oy))
    dry_zone = np.clip(0.82 * forward_t + 0.55 * back_t + 0.45 * outer_y, 0.0, 1.0)
    bristle_cut = smoothstep(0.26, 0.66, bristle_grain)
    field = warped * (1.0 - dry_zone * 0.72 * (1.0 - bristle_cut))
    # Preserve thin crisp stray bristle hairs extending into the dry tail.
    stray_hairs = (
        smoothstep(0.14, 0.52, warped)
        * smoothstep(0.46, 0.78, bristle_fine)
        * (0.65 + 0.35 * fbm_organic)
    )
    field = np.maximum(field, stray_hairs)

    # 4. Dense painterly liquid ink drops & fine spray mist (scattered around & ahead in cut dir).
    #    Medium rounded/organic ink drops around perimeter and forward spray:
    for _ in range(30):
        ang = (
            float(rng.uniform(-0.88, 0.88))
            if rng.random() < 0.76
            else float(rng.uniform(-np.pi, np.pi))
        )
        dist = w * (
            float(rng.uniform(0.18, 0.64))
            if abs(ang) < 0.92
            else float(rng.uniform(0.12, 0.25))
        )
        cx = ox + np.cos(ang) * dist + float(rng.uniform(-16.0, 16.0))
        cy = oy + np.sin(ang) * dist * 0.78 + float(rng.uniform(-18.0, 18.0))
        if cx < 24.0 or cx > w - 24.0 or cy < 24.0 or cy > h - 24.0:
            continue
        r_base = float(rng.uniform(3.2, 9.5))
        stretch = float(rng.uniform(0.95, 1.45))
        _paint_ink_drop(field, xx, yy, cx, cy, ang, r_base * stretch, r_base, fbm_fine)

    #    Dense pinpoint ink mist speckles (sumi-e spray mist from references 2, 3, 4):
    for _ in range(180):
        cx = float(rng.normal(ox + w * 0.21, w * 0.23))
        cy = float(rng.normal(oy, h * 0.24))
        if cx < 18.0 or cx > w - 18.0 or cy < 18.0 or cy > h - 18.0:
            continue
        r_dot = float(rng.uniform(1.2, 3.8))
        ang = float(np.arctan2(cy - oy, cx - ox))
        _paint_ink_drop(
            field, xx, yy, cx, cy, ang, r_dot * float(rng.uniform(1.0, 1.35)), r_dot, fbm_fine
        )

    # 5. Crisp painterly ink threshold (crisp ink-on-paper edges without blurry smudges).
    margin_x = np.minimum(xx / 18.0, (w - 1.0 - xx) / 18.0)
    margin_y = np.minimum(yy / 18.0, (h - 1.0 - yy) / 18.0)
    border_fade = smoothstep(0.0, 1.0, np.minimum(margin_x, margin_y))
    ink_density = field - (1.0 - fbm_fine) * 0.14
    alpha = np.clip(smoothstep(0.28, 0.50, ink_density) * border_fade, 0.0, 1.0)

    # Rich pitch-black sumi-e ink with very subtle dark crimson-plum wet sheen on inner edges.
    dist_in = exact_edt_2d(alpha > 0.40)
    rim_band = np.exp(-((dist_in - 2.0) / 2.0) ** 2) * alpha
    wash = 0.72 + 0.28 * fbm_organic

    rgba = np.zeros((h, w, 4), dtype=np.float32)
    rgba[..., 0] = 0.016 * wash + 0.11 * rim_band
    rgba[..., 1] = 0.005 * wash + 0.008 * rim_band
    rgba[..., 2] = 0.012 * wash + 0.020 * rim_band
    rgba[..., 3] = alpha * 0.94
    return _zero_transparent(
        rgba_unit(rgba).resize(INK_SPLASH_OUT_SIZE, Image.Resampling.LANCZOS),
        clear_border=True,
    )


def build_ink_splash_atlas():
    iw, ih = INK_SPLASH_OUT_SIZE
    atlas = Image.new('RGBA', (iw, ih * INK_SPLASH_ROWS))
    for row in range(INK_SPLASH_ROWS):
        atlas.paste(build_ink_splash_variant(row), (0, row * ih))
    return atlas


def render():
    pw, ph = PETAL_OUT_SIZE
    atlas = Image.new('RGBA', (pw, ph * PETAL_ROWS))
    glow_atlas = Image.new('RGBA', (pw, ph * PETAL_ROWS))
    mask, dist_in, dist_out, rx, cy_p, length = build_petal_mask()
    base_body, u, v, fine_mask, glow_img = _petal_shared_fields(
        mask, dist_in, dist_out, rx, cy_p, length
    )
    phase = v * 34.0 + u * 9.0
    for i in range(PETAL_ROWS):
        body = base_body.copy()
        body[..., 0] += 0.012 * np.sin(phase + i * 1.1) * fine_mask
        body_img = _zero_transparent(
            rgba_unit(body).resize(PETAL_OUT_SIZE, Image.Resampling.LANCZOS)
        )
        atlas.paste(body_img, (0, i * ph))
        glow_atlas.paste(glow_img, (0, i * ph))
    core_body, core_glow, core_flash = build_core()
    ink_splash = build_ink_splash_atlas()
    return {
        'RainbladePetal.png': atlas,
        'RainbladePetalGlow.png': glow_atlas,
        'RainbladeCore.png': core_body,
        'RainbladeCoreGlow.png': core_glow,
        'RainbladeCoreFlash.png': core_flash,
        'RainbladeVoidHalo.png': build_void_halo(),
        'RainbladeInkSplash.png': ink_splash,
    }


if __name__ == '__main__':
    TEXTURES.mkdir(parents=True, exist_ok=True)
    for name, image in render().items():
        image.save(TEXTURES / name)
