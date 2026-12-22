"""Overhauled Phase 2 Shatter Crater Baker: asymmetric crystalline tear, discontinuous rift rim, wafer-thin power-law CS3D v2 razor shards, and hairline tempered-glass cracks."""

import math
import cv2
import numpy as np
from . import config as cfg
from . import mesh3d
from .snap1_spokes import _border_feather, _generate_crystalline_graph

BLOOD_LINEAR_RGB = np.array([1.0, 0.036, 0.054], dtype=np.float32)
SILVER_GLINT_RGB = np.array([0.94, 0.96, 1.00], dtype=np.float32)

_SLASH_ANGLE = math.radians(-11.5)

# Asymmetric crystalline tear silhouette centered around (480, 270):
# long acute spears alternating with tight notched breaks (zero uniform comic-book zig-zags).
_REF_CAVITY_POLY = np.asarray(
    [
        # Left acute slash spear & upper-left asymmetric stepped fractures
        (252.0, 314.0), (318.0, 286.0), (296.0, 260.0), (344.0, 246.0),
        (274.0, 198.0), (362.0, 212.0), (348.0, 168.0), (392.0, 184.0),
        (378.0, 112.0), (424.0, 162.0), (446.0, 136.0), (464.0, 174.0),
        # Upper-right acute crown spear & swept diagonal wing
        (518.0, 96.0),  (514.0, 166.0), (558.0, 148.0), (546.0, 182.0),
        (648.0, 132.0), (586.0, 196.0), (624.0, 210.0), (584.0, 232.0),
        # Right acute slash spear & tight lower-right notches
        (712.0, 218.0), (618.0, 262.0), (644.0, 282.0), (590.0, 294.0),
        (652.0, 356.0), (566.0, 324.0), (584.0, 412.0), (522.0, 344.0),
        # Lower deep asymmetric cleft & twin grounded spears
        (498.0, 374.0), (474.0, 336.0), (442.0, 362.0), (430.0, 338.0),
        (366.0, 418.0), (394.0, 332.0), (352.0, 342.0), (374.0, 304.0),
    ],
    dtype=np.float32,
)

# 3-tier angular tempered-glass cracks rooted directly at the asymmetric cavity vertices.
_REF_GLASS_CRACKS = (
    # Tier 1: Primary structural fractures (thin razor trenches, strong radial taper)
    ([(252.0, 314.0), (144.0, 336.0), (32.0, 358.0)], 1.75, 3.2, 0.95, -1),
    ([(712.0, 218.0), (826.0, 194.0), (936.0, 172.0)], 1.70, 3.0, 0.92, 1),
    ([(518.0, 96.0), (548.0, 46.0), (574.0, 12.0)], 1.55, 2.8, 0.85, 1),
    ([(378.0, 112.0), (344.0, 58.0), (316.0, 12.0)], 1.55, 2.8, 0.82, -1),
    ([(648.0, 132.0), (742.0, 74.0), (836.0, 22.0)], 1.50, 2.6, 0.78, 1),
    ([(274.0, 198.0), (168.0, 146.0), (54.0, 92.0)], 1.50, 2.6, 0.80, 1),
    ([(584.0, 412.0), (656.0, 476.0), (724.0, 528.0)], 1.55, 2.8, 0.84, 1),
    ([(366.0, 418.0), (298.0, 478.0), (232.0, 528.0)], 1.55, 2.8, 0.84, -1),
    # Tier 2: Secondary radial splinters
    ([(348.0, 168.0), (254.0, 94.0), (162.0, 24.0)], 1.05, 1.8, 0.42, 1),
    ([(446.0, 136.0), (438.0, 68.0), (428.0, 16.0)], 0.95, 1.6, 0.36, -1),
    ([(558.0, 148.0), (636.0, 72.0), (702.0, 16.0)], 0.95, 1.6, 0.38, 1),
    ([(624.0, 210.0), (748.0, 248.0), (874.0, 286.0)], 1.00, 1.8, 0.40, 1),
    ([(652.0, 356.0), (764.0, 414.0), (882.0, 468.0)], 1.05, 1.8, 0.44, 1),
    ([(498.0, 374.0), (516.0, 456.0), (534.0, 526.0)], 0.95, 1.6, 0.38, 1),
    ([(442.0, 362.0), (414.0, 452.0), (392.0, 526.0)], 0.95, 1.6, 0.38, -1),
    ([(352.0, 342.0), (232.0, 412.0), (108.0, 482.0)], 1.05, 1.8, 0.42, -1),
    ([(296.0, 260.0), (176.0, 246.0), (58.0, 238.0)], 1.00, 1.7, 0.38, -1),
    # Tier 3: Faint micro-forks & pane-closing chords
    ([(168.0, 146.0), (222.0, 114.0), (254.0, 94.0)], 0.58, 1.0, 0.18, -1),
    ([(742.0, 74.0), (694.0, 88.0), (636.0, 72.0)], 0.55, 1.0, 0.18, 1),
    ([(748.0, 248.0), (768.0, 326.0), (764.0, 414.0)], 0.58, 1.0, 0.18, -1),
    ([(232.0, 412.0), (186.0, 376.0), (144.0, 336.0)], 0.58, 1.0, 0.18, 1),
    ([(548.0, 46.0), (492.0, 58.0), (438.0, 68.0)], 0.52, 0.9, 0.16, -1),
    ([(656.0, 476.0), (584.0, 468.0), (516.0, 456.0)], 0.55, 0.9, 0.16, 1),
    ([(298.0, 478.0), (356.0, 464.0), (414.0, 452.0)], 0.55, 0.9, 0.16, -1),
)


def _polygon_sdf(poly_xy, xx, yy):
    """Exact 2D signed distance to a closed polygon (negative inside, positive outside)."""
    n = len(poly_xy)
    min_d2 = np.full(xx.shape, 1e12, dtype=np.float32)
    inside = np.zeros(xx.shape, dtype=bool)
    for i in range(n):
        ax, ay = float(poly_xy[i, 0]), float(poly_xy[i, 1])
        bx, by = float(poly_xy[(i + 1) % n, 0]), float(poly_xy[(i + 1) % n, 1])
        ex, ey = bx - ax, by - ay
        e2 = max(ex * ex + ey * ey, 1e-6)
        wx = xx - ax
        wy = yy - ay
        t = np.clip((wx * ex + wy * ey) / e2, 0.0, 1.0)
        dx = wx - ex * t
        dy = wy - ey * t
        d2 = dx * dx + dy * dy
        np.minimum(min_d2, d2, out=min_d2)
        cond = (ay > yy) != (by > yy)
        x_int = ax + (yy - ay) * (bx - ax) / ((by - ay) + 1e-12)
        inside ^= cond & (xx < x_int)
    dist = np.sqrt(min_d2)
    return np.where(inside, -dist, dist).astype(np.float32)


def _razor_splinter_poly(xc, yc, length, width, angle, n_verts, rng):
    """Build a wafer-thin, acute-angled triangular, needle-like, or irregular trapezoidal splinter."""
    ca, sa = math.cos(angle), math.sin(angle)
    nx, ny = -sa, ca
    hl, hw = 0.5 * length, 0.5 * width
    if n_verts == 3:
        # Acute needle/dagger triangle
        local = [
            (hl * rng.uniform(1.05, 1.30), hw * rng.uniform(-0.12, 0.12)),
            (-hl * rng.uniform(0.62, 0.95), hw * rng.uniform(0.70, 1.05)),
            (-hl * rng.uniform(0.70, 1.02), -hw * rng.uniform(0.55, 0.95)),
        ]
    else:
        # Sharp asymmetric trapezoid / dagger slab (zero chunky rectangles)
        local = [
            (hl * rng.uniform(1.00, 1.25), hw * rng.uniform(-0.18, 0.14)),
            (hl * rng.uniform(-0.08, 0.34), hw * rng.uniform(0.75, 1.08)),
            (-hl * rng.uniform(0.72, 1.05), hw * rng.uniform(-0.10, 0.32)),
            (-hl * rng.uniform(0.45, 0.88), -hw * rng.uniform(0.65, 1.02)),
        ]
    pts = [(xc + ca * lx + nx * ly, yc + sa * lx + ny * ly) for lx, ly in local]
    p = np.asarray(pts, dtype=np.float32)
    c = p.mean(axis=0)
    ang = np.arctan2(p[:, 1] - c[1], p[:, 0] - c[0])
    return p[np.argsort(ang)]


def _build_power_law_shards(rng):
    """
    Power-law razor shard hierarchy (60 shards total):
      - 3 dramatic hero slabs overlapping/breaking across the rift rim (world_mask = 0.88..0.94)
      - 18 mid-sized acute radial splinters & needles (mix of smoked world chunks & dark obsidian)
      - 39 tiny razor chips & luminous deep splinters inside the cavity and along the slash vector
    """
    cx, cy = float(cfg.CX), float(cfg.CY)
    specs = []

    # --- 3 DRAMATIC HERO SLABS (foreground, overlapping rift boundary, carrying cut-out world chunks) ---
    hero_polys = [
        (np.asarray([(332.0, 198.0), (446.0, 142.0), (412.0, 236.0), (298.0, 248.0)], dtype=np.float32), 8.45, 0.20, 0.92),
        (np.asarray([(512.0, 224.0), (648.0, 176.0), (618.0, 266.0), (496.0, 272.0)], dtype=np.float32), 8.65, 0.19, 0.90),
        (np.asarray([(398.0, 286.0), (508.0, 294.0), (464.0, 398.0), (368.0, 362.0)], dtype=np.float32), 8.85, 0.21, 0.88),
    ]
    for poly, z0, thick, wmask in hero_polys:
        specs.append((poly, "hero", z0, thick, wmask))

    # --- 18 MID-SIZED ACUTE SPLINTERS & NEEDLES (radially aligned outward from epicenter) ---
    for i in range(18):
        ang = (math.tau * i / 18.0) + float(rng.uniform(-0.14, 0.14))
        rad = float(rng.uniform(76.0, 196.0))
        xc = cx + math.cos(ang) * rad * 1.18
        yc = cy + math.sin(ang) * rad * 0.86
        slen = float(rng.uniform(52.0, 108.0))
        swid = float(rng.uniform(11.0, 24.0))
        n_v = 3 if (i % 3 != 0) else 4
        poly = _razor_splinter_poly(xc, yc, slen, swid, ang + float(rng.uniform(-0.22, 0.22)), n_v, rng)
        z0 = float(rng.uniform(9.35, 11.15))
        thick = float(rng.uniform(0.11, 0.17))
        wmask = float(rng.uniform(0.45, 0.68)) if (i % 2 == 0) else 0.0
        specs.append((poly, "mid", z0, thick, wmask))

    # --- 39 TINY RAZOR CHIPS & LUMINOUS DEEP SPLINTERS (31 radial cavity/burst + 8 slash-corridor needles) ---
    for i in range(31):
        ang = float(rng.uniform(0.0, math.tau))
        rad = float(rng.uniform(22.0, 235.0))
        xc = cx + math.cos(ang) * rad * 1.24
        yc = cy + math.sin(ang) * rad * 0.88
        slen = float(rng.uniform(14.0, 38.0))
        swid = float(rng.uniform(4.2, 10.5))
        poly = _razor_splinter_poly(xc, yc, slen, swid, ang + float(rng.uniform(-0.35, 0.35)), 3, rng)
        z0 = float(rng.uniform(10.8, 13.8))
        thick = float(rng.uniform(0.07, 0.12))
        specs.append((poly, "chip", z0, thick, 0.0))

    for along in (-385.0, -305.0, -235.0, -175.0, 185.0, 255.0, 330.0, 405.0):
        xc = cx + math.cos(_SLASH_ANGLE) * along + float(rng.uniform(-12.0, 12.0))
        yc = cy + math.sin(_SLASH_ANGLE) * along + float(rng.uniform(-14.0, 14.0))
        slen = float(rng.uniform(26.0, 56.0))
        swid = float(rng.uniform(5.5, 12.0))
        poly = _razor_splinter_poly(xc, yc, slen, swid, _SLASH_ANGLE + float(rng.uniform(-0.18, 0.18)), 3, rng)
        z0 = float(rng.uniform(9.8, 11.4))
        specs.append((poly, "chip", z0, 0.10, 0.0))

    return specs


def _prebake_inner_mirror_panes(sdf_cavity, rng):
    """Partition the shattered glass surrounding the tear into irregular tempered-glass panes with strong UV stagger."""
    barrier = np.zeros((cfg.H, cfg.W), dtype=np.uint8)
    barrier[sdf_cavity <= 2.0] = 255
    for pts_xy, _, _, _, _ in _REF_GLASS_CRACKS:
        arr = np.round(np.asarray(pts_xy, dtype=np.float32)).astype(np.int32).reshape(-1, 1, 2)
        cv2.polylines(barrier, [arr], False, 255, thickness=2, lineType=cv2.LINE_8)

    open_mask = (barrier == 0).astype(np.uint8)
    n_labels, labels = cv2.connectedComponents(open_mask, connectivity=4)

    pane_du = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    pane_dv = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    pane_sheen = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    pane_dark = np.zeros((cfg.H, cfg.W), dtype=np.float32)

    inner_zone = (
        cfg.smoothstep(0.0, 6.0, sdf_cavity)
        * (1.0 - cfg.smoothstep(1.05, 1.48, cfg.R_NORM_GRID))
        * _border_feather(14.0)
    ).astype(np.float32)

    for lbl in range(1, n_labels):
        m = labels == lbl
        if int(np.sum(m)) < 45:
            continue
        xs = cfg.XX_GRID[m]
        ys = cfg.YY_GRID[m]
        cx_p = float(xs.mean())
        cy_p = float(ys.mean())
        span = max(float(np.hypot(np.std(xs), np.std(ys))) * 2.0, 48.0)

        sgn_x = 1.0 if (lbl % 2 == 0) else -1.0
        sgn_y = 1.0 if ((lbl // 2) % 2 == 0) else -1.0
        tx = float(rng.uniform(9.5, 20.0)) * sgn_x
        ty = float(rng.uniform(7.5, 17.5)) * sgn_y
        rot = math.radians(float(rng.uniform(2.0, 4.6)) * sgn_y)
        cr, sr = math.cos(rot), math.sin(rot)
        rx = xs - cx_p
        ry = ys - cy_p

        pane_du[m] = np.clip(tx + (cr - 1.0) * rx - sr * ry, -24.0, 24.0).astype(np.float32)
        pane_dv[m] = np.clip(ty + sr * rx + (cr - 1.0) * ry, -24.0, 24.0).astype(np.float32)

        ang = math.radians(float(rng.uniform(-160.0, 20.0)))
        proj = np.clip((rx * math.cos(ang) + ry * math.sin(ang)) / span, -1.0, 1.0)
        if lbl % 3 == 0:
            pane_sheen[m] = (0.10 + 0.16 * cfg.smoothstep(-0.5, 0.85, proj)).astype(np.float32)
            pane_dark[m] = 0.05
        else:
            pane_sheen[m] = (0.01 + 0.04 * cfg.smoothstep(-0.4, 0.9, proj)).astype(np.float32)
            pane_dark[m] = float(rng.uniform(0.10, 0.24))

    kernel = np.ones((3, 3), np.uint8)
    valid_px = (labels > 0).astype(np.uint8)
    for arr in (pane_du, pane_dv, pane_sheen, pane_dark):
        dil = cv2.dilate(arr, kernel)
        arr[valid_px == 0] = dil[valid_px == 0]

    pane_du *= inner_zone
    pane_dv *= inner_zone
    pane_sheen *= inner_zone
    pane_dark *= inner_zone
    return pane_du, pane_dv, pane_sheen, pane_dark, inner_zone


def _prebake_fault_seam():
    """Prebake thin Phase 1 primary fault continuation for seamless Phase 1 -> Phase 2 bridge."""
    occ = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    cracks = _generate_crystalline_graph(119)
    for tier, pts, root_hw, _, _, _ in cracks:
        if tier > 2:
            continue
        arr = np.asarray(pts, dtype=np.float32)
        diffs = np.diff(arr, axis=0)
        lengths = np.maximum(np.hypot(diffs[:, 0], diffs[:, 1]), 1e-4)
        total_len = float(lengths.sum())
        dist_acc = 0.0
        for a, b, sl in zip(arr, arr[1:], lengths):
            pad = 4
            x0 = max(0, int(math.floor(min(a[0], b[0]))) - pad)
            x1 = min(cfg.W, int(math.ceil(max(a[0], b[0]))) + pad + 1)
            y0 = max(0, int(math.floor(min(a[1], b[1]))) - pad)
            y1 = min(cfg.H, int(math.ceil(max(a[1], b[1]))) + pad + 1)
            if x1 <= x0 or y1 <= y0:
                dist_acc += float(sl)
                continue
            box = (slice(y0, y1), slice(x0, x1))
            dx = cfg.XX_GRID[box] - a[0]
            dy = cfg.YY_GRID[box] - a[1]
            tx = (b[0] - a[0]) / sl
            ty = (b[1] - a[1]) / sl
            u = (dx * tx + dy * ty) / sl
            valid = (u >= -0.01) & (u <= 1.01)
            s = (dist_acc + np.clip(u, 0.0, 1.0) * sl) / total_len
            hw = root_hw * 0.65 * (np.clip(1.0 - s, 0.0, 1.0) ** 1.2)
            cut = cfg.smoothstep(hw + 0.40, np.maximum(0.05, hw - 0.30), np.abs(dy * tx - dx * ty)) * valid
            np.maximum(occ[box], cut, out=occ[box])
            dist_acc += float(sl)
    occ *= _border_feather(14.0)
    return occ


def _rasterize_glass_crack(pts_xy, root_hw, bevel_w, lip_gain, lit_side, occ_buf, wall_buf, crest_buf, glint_buf):
    """Rasterize a crisp hairline glass crack (thin dark trench + single-sided grazing highlight + radial attenuation)."""
    n = len(pts_xy)
    if n < 2:
        return
    segs = []
    total_len = 0.0
    for i in range(n - 1):
        x0, y0 = float(pts_xy[i][0]), float(pts_xy[i][1])
        x1, y1 = float(pts_xy[i + 1][0]), float(pts_xy[i + 1][1])
        sl = math.hypot(x1 - x0, y1 - y0)
        if sl > 1e-3:
            segs.append((x0, y0, x1, y1, sl, total_len, total_len + sl))
            total_len += sl
    if total_len < 1e-3:
        return

    pad = int(math.ceil(root_hw + bevel_w + 6.0))
    for x0, y0, x1, y1, sl, d0, d1 in segs:
        s0, s1 = d0 / total_len, d1 / total_len
        bx0 = max(0, int(math.floor(min(x0, x1))) - pad)
        bx1 = min(cfg.W, int(math.ceil(max(x0, x1))) + pad + 1)
        by0 = max(0, int(math.floor(min(y0, y1))) - pad)
        by1 = min(cfg.H, int(math.ceil(max(y0, y1))) + pad + 1)
        if bx1 <= bx0 or by1 <= by0:
            continue

        tx, ty = (x1 - x0) / sl, (y1 - y0) / sl
        xs = cfg.XX_GRID[by0:by1, bx0:bx1]
        ys = cfg.YY_GRID[by0:by1, bx0:bx1]
        dx, dy = xs - x0, ys - y0
        u = (dx * tx + dy * ty) / sl
        valid = (u >= -0.015) & (u <= 1.015)
        t = np.clip(u, 0.0, 1.0)
        v = dy * tx - dx * ty
        d = float(lit_side) * v
        abs_v = np.abs(v)
        s_loc = s0 + t * (s1 - s0)

        taper = np.clip((1.0 - s_loc) ** 1.15, 0.08, 1.0)
        tip_fade = cfg.smoothstep(1.0, 0.88, s_loc)
        hw = np.maximum(0.28, root_hw * taper)
        bw_pos = bevel_w * (0.20 + 0.80 * taper)

        cut = cfg.smoothstep(hw + 0.42, np.maximum(0.05, hw - 0.35), abs_v) * valid * tip_fade
        bevel_pos = (
            cfg.smoothstep(hw - 0.20, hw + 0.38, d)
            * cfg.smoothstep(hw + bw_pos + 0.65, hw + 0.25, d)
            * (0.25 + 0.75 * taper)
            * valid
            * tip_fade
        )
        lip_spec = (
            cfg.smoothstep(hw - 0.12, hw + 0.32, d)
            * cfg.smoothstep(hw + 1.15 + 0.65 * taper, hw + 0.28, d)
            * lip_gain
            * (taper ** 1.65)
            * valid
            * tip_fade
        )
        silver_glint = (
            cfg.smoothstep(hw - 0.08, hw + 0.32, -d)
            * cfg.smoothstep(hw + 1.45, hw + 0.32, -d)
            * (0.35 + 0.50 * taper)
            * valid
            * tip_fade
        )

        box = (slice(by0, by1), slice(bx0, bx1))
        np.maximum(occ_buf[box], cut, out=occ_buf[box])
        np.maximum(wall_buf[box], bevel_pos, out=wall_buf[box])
        np.maximum(crest_buf[box], lip_spec, out=crest_buf[box])
        np.maximum(glint_buf[box], silver_glint, out=glint_buf[box])


def _prebake_exact_ref_cracks(sdf_cavity):
    """Prebake crisp hairline glass cracks strictly outside the cavity, radially attenuated toward edges."""
    occ = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    wall = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    crest = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    glint = np.zeros((cfg.H, cfg.W), dtype=np.float32)

    for pts_xy, root_hw, bevel_w, lip_gain, lit_side in _REF_GLASS_CRACKS:
        _rasterize_glass_crack(pts_xy, root_hw, bevel_w, lip_gain, lit_side, occ, wall, crest, glint)

    outside_cavity = cfg.smoothstep(-2.0, 2.5, sdf_cavity) * _border_feather(14.0)
    radial_energy = (1.0 - 0.75 * cfg.smoothstep(0.45, 1.65, cfg.R_NORM_GRID)).astype(np.float32)
    occ *= outside_cavity
    wall *= outside_cavity * radial_energy
    crest *= outside_cavity * radial_energy
    glint *= outside_cavity

    obsidian_protect = 1.0 - 0.90 * occ
    bloom_n = cfg.gaussian_blur(wall, 1.8) * obsidian_protect
    wall_clean = wall * (1.0 - 0.85 * occ)
    tear_wall_hdr = (wall_clean * 1.35 + 0.24 * bloom_n)[..., None] * BLOOD_LINEAR_RGB
    tear_crest_mask = (crest * (1.0 - 0.78 * occ) * 0.72).astype(np.float32)
    tear_glint_hdr = (glint * (1.0 - 0.72 * occ) * 0.55)[..., None] * SILVER_GLINT_RGB
    return occ, tear_wall_hdr, tear_crest_mask, tear_glint_hdr


def _prebake_cavity_and_underglow(cx, cy, r_bh):
    """
    Prebake pitch-black abyssal void cavity + focused epicenter crimson glow +
    discontinuous, noise-modulated, variable-width rift rim (blazing at acute stress vertices,
    dropping to dark jagged obsidian silhouettes along other edges).
    """
    sdf = _polygon_sdf(_REF_CAVITY_POLY, cfg.XX_GRID, cfg.YY_GRID)
    dy = (cfg.YY_GRID - cy) / max(r_bh * 0.95, 1.0)
    r_ell = np.hypot((cfg.XX_GRID - cx) / max(r_bh * 1.15, 1.0), dy)

    # Pitch-black abyssal void inside the cavity (sharp crystalline edge).
    cavity_dark = np.clip(0.98 * cfg.smoothstep(2.0, -3.5, sdf), 0.0, 0.98).astype(np.float32)

    # Focused crimson epicenter glow (strictly central, keeping outer cavity pitch-black for figure-ground contrast).
    core_ruby = np.exp(-((r_ell / 0.36) ** 2.0)) * 0.62 * cfg.smoothstep(2.0, -6.0, sdf)
    underglow = core_ruby.astype(np.float32)

    # Discontinuous, variable-width rim: compute vertex proximity + angular noise breaks.
    vertex_hot = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    n_v = len(_REF_CAVITY_POLY)
    for i in range(n_v):
        vx, vy = float(_REF_CAVITY_POLY[i, 0]), float(_REF_CAVITY_POLY[i, 1])
        prev_p = _REF_CAVITY_POLY[(i - 1) % n_v]
        next_p = _REF_CAVITY_POLY[(i + 1) % n_v]
        e1 = np.array([vx - float(prev_p[0]), vy - float(prev_p[1])], dtype=np.float32)
        e2 = np.array([float(next_p[0]) - vx, float(next_p[1]) - vy], dtype=np.float32)
        l1 = max(float(np.hypot(e1[0], e1[1])), 1e-4)
        l2 = max(float(np.hypot(e2[0], e2[1])), 1e-4)
        sharpness = float(np.clip(0.5 * (1.0 + (e1[0] * e2[0] + e1[1] * e2[1]) / (l1 * l2)), 0.0, 1.0))
        # Acute outer spears (low dot / high turn) blaze hottest.
        turn = 1.0 - sharpness
        if turn < 0.18:
            continue
        d2 = (cfg.XX_GRID - vx) ** 2 + (cfg.YY_GRID - vy) ** 2
        spot = np.exp(-d2 / (2.0 * (16.0 + 18.0 * turn) ** 2)) * (0.45 + 0.75 * turn)
        np.maximum(vertex_hot, spot, out=vertex_hot)

    ang = np.arctan2(cfg.YY_GRID - cy, cfg.XX_GRID - cx)
    rim_noise = (
        0.52 * np.sin(ang * 7.0 + 0.9)
        + 0.30 * np.sin(ang * 17.0 - 1.4)
        + 0.18 * np.sin(ang * 31.0 + 2.3)
    )
    # Discontinuity gate: drops to 0.0 along ~45% of edges so dark obsidian silhouette breaks the outline!
    discontinuity = cfg.smoothstep(0.08, 0.55, np.maximum(vertex_hot * 0.95, 0.35 + 0.65 * rim_noise))
    rim_width = 1.35 + 2.45 * vertex_hot

    rim_core = np.exp(-((sdf / rim_width) ** 2)) * discontinuity * (0.55 + 0.85 * vertex_hot)
    rim_aura = np.exp(-((sdf / (rim_width * 2.8)) ** 2)) * discontinuity * 0.28
    feather = _border_feather(14.0)
    break_rim_red = ((rim_core + rim_aura) * feather).astype(np.float32)
    break_rim_spec = (
        np.exp(-((sdf / 1.35) ** 2)) * cfg.smoothstep(0.35, 0.92, vertex_hot) * 1.15 * feather
    ).astype(np.float32)
    return sdf, cavity_dark, underglow, break_rim_red, break_rim_spec


def prebake_crater_atlas(seed=204):
    """Construct asymmetric crystalline tear, 60 wafer-thin power-law CS3D v2 shards, and hairline glass cracks."""
    rng = np.random.default_rng(seed)
    cx, cy = float(cfg.CX), float(cfg.CY)
    r_bh = float(cfg.R_BH)

    shards = []
    anim_meta = []
    shard_id = 0

    def _add_shard(poly, z0, thickness, bevel_inset, bevel_depth, tilt_rx, tilt_ry, tier, world_mask):
        nonlocal shard_id
        sh = mesh3d.build_beveled_prism_mesh(
            poly,
            z0=z0,
            thickness=thickness,
            bevel_inset=bevel_inset,
            bevel_depth=bevel_depth,
            tilt_rx=tilt_rx,
            tilt_ry=tilt_ry,
            shard_id=shard_id,
            world_mask=world_mask,
        )
        shards.append(sh)

        px, py = float(sh["pivot"][0]), float(sh["pivot"][1])
        dist = math.hypot(px, py)
        if dist > 1e-4:
            ux, uy = px / dist, py / dist
        else:
            ang = float(rng.uniform(0.0, math.tau))
            ux, uy = math.cos(ang), math.sin(ang)

        tx, ty = -uy, ux
        slip = float(rng.uniform(-0.22, 0.22))

        # Explosive radial outward trajectories + foreshortening:
        # Note Mesh3D.cs uses (-ux * pull), so negative pull moves OUTWARD radially from epicenter,
        # and negative z moves CLOSER to camera for dramatic foreshortening on hero/mid shards!
        if tier == "hero":
            z_snap, z_suck = -float(rng.uniform(0.38, 0.65)), -float(rng.uniform(0.75, 1.25))
            pull_snap, pull_suck = -float(rng.uniform(0.14, 0.24)), -float(rng.uniform(0.28, 0.48))
            tilt_mag = float(rng.uniform(0.14, 0.26))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.20, 0.42))
        elif tier == "mid":
            z_snap, z_suck = -float(rng.uniform(0.18, 0.42)), -float(rng.uniform(0.38, 0.82))
            pull_snap, pull_suck = -float(rng.uniform(0.18, 0.34)), -float(rng.uniform(0.35, 0.68))
            tilt_mag = float(rng.uniform(0.18, 0.36))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.32, 0.68))
        else:
            z_snap, z_suck = float(rng.uniform(-0.25, 0.45)), float(rng.uniform(-0.45, 0.85))
            pull_snap, pull_suck = -float(rng.uniform(0.22, 0.46)), -float(rng.uniform(0.45, 0.92))
            tilt_mag = float(rng.uniform(0.24, 0.48))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.45, 0.95))

        tilt_dir_x = -uy * tilt_mag + float(rng.uniform(-0.08, 0.08))
        tilt_dir_y = ux * tilt_mag + float(rng.uniform(-0.08, 0.08))
        jitter_freq = float(rng.uniform(44.0, 74.0))
        jitter_phase = float(rng.uniform(0.0, math.tau))
        jitter_amp = float(rng.uniform(0.004, 0.011))
        base_rz = float(rng.uniform(-0.18, 0.18))

        anim_meta.append(
            (
                ux, uy, tx, ty, slip,
                pull_snap, pull_suck,
                z_snap, z_suck,
                tilt_dir_x, tilt_dir_y, twist_dir, base_rz,
                jitter_freq, jitter_phase, jitter_amp,
            )
        )
        shard_id += 1

    for poly, tier, z0, thick, wmask in _build_power_law_shards(rng):
        c_xy = poly.mean(axis=0)
        ang = math.atan2(c_xy[1] - cy, c_xy[0] - cx)
        ca, sa = math.cos(ang), math.sin(ang)
        ang_mag = float(rng.uniform(0.14, 0.32)) if tier == "hero" else float(rng.uniform(0.28, 0.68))
        rand_axis = float(rng.uniform(-math.pi, math.pi))
        ax_x = 0.50 * (-sa) + 0.50 * math.cos(rand_axis)
        ax_y = 0.50 * ca + 0.50 * math.sin(rand_axis)
        ax_n = max(1e-4, math.hypot(ax_x, ax_y))
        b_inset = 0.035 if tier == "hero" else 0.045
        b_depth = 0.042 if tier == "hero" else 0.035
        _add_shard(
            poly,
            z0=z0,
            thickness=thick,
            bevel_inset=b_inset,
            bevel_depth=b_depth,
            tilt_rx=(ax_x / ax_n) * ang_mag,
            tilt_ry=(ax_y / ax_n) * ang_mag,
            tier=tier,
            world_mask=wmask,
        )

    sdf, cavity_dark, underglow, break_rim_red, break_rim_spec = _prebake_cavity_and_underglow(cx, cy, r_bh)
    pane_du, pane_dv, pane_sheen, pane_dark, _ = _prebake_inner_mirror_panes(sdf, rng)
    tear_occ, tear_wall_hdr, tear_crest_mask, tear_glint_hdr = _prebake_exact_ref_cracks(sdf)
    fault_occ = _prebake_fault_seam()

    return dict(
        shards=shards,
        anim_meta=anim_meta,
        cavity_dark=cavity_dark,
        underglow=underglow,
        break_rim_red=break_rim_red,
        break_rim_spec=break_rim_spec,
        pane_du=pane_du,
        pane_dv=pane_dv,
        pane_sheen=pane_sheen,
        pane_dark=pane_dark,
        tear_occ=tear_occ,
        tear_wall_hdr=tear_wall_hdr,
        tear_crest_mask=tear_crest_mask,
        tear_glint_hdr=tear_glint_hdr,
        fault_occ=fault_occ,
        shatter_mask=np.clip(np.maximum(cavity_dark, tear_occ), 0.0, 1.0),
    )
