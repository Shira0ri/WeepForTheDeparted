"""Restored v70 Tempered Glass Burst crater on (340, 228): 51-vertex serrated obsidian glass silhouette with grounded lower wedges, 33 custom-fitted inward-sinking 3D obsidian shards (24 interior + 9 corridor), Sobel directional crimson-to-white rim, arterial ruby underglow, and 30 hole-rooted dark-trench mirror cracks."""

import math
import cv2
import numpy as np
from . import config as cfg
from . import mesh3d
from .snap1_spokes import _border_feather, _generate_crystalline_graph

BLOOD_LINEAR_RGB = np.array([1.0, 0.036, 0.054], dtype=np.float32)
SILVER_GLINT_RGB = np.array([0.92, 0.94, 0.98], dtype=np.float32)

_SLASH_SLOPE = math.tan(cfg.SEAM_ANG)

# Shift relative to v70's native off-center (340, 228) origin (zero when cfg.CX, cfg.CY == 340, 228).
_V70_CX = 340.0
_V70_CY = 228.0
_DX = float(cfg.CX) - _V70_CX
_DY = float(cfg.CY) - _V70_CY

# Stretched v70 Tempered Glass Burst silhouette (51 verts), centered onto (480, 270):
# crisp multi-step angular broken-glass serrations around the upper crown & swept right wing,
# plus stretched grounded twin lower fracture wedges.
_V70_CAVITY_POLY = (
    # Crown (left slash root -> serrated upper-left mountain spires -> V-chevron valley)
    (154.0, 268.0), (117.0, 245.0), (142.0, 218.0), (177.0, 214.0), (158.0, 201.0), (98.0, 166.0),
    (191.0, 173.0), (162.0, 130.0), (208.0, 146.0), (231.0, 111.0), (215.0, 78.0),  (243.0, 91.0),
    (236.0, 37.0),  (264.0, 77.0),  (296.0, 21.0),  (299.0, 65.0),  (319.0, 57.0),  (324.0, 104.0),
    (342.0, 97.0),  (358.0, 141.0),
    # Swept serrated upper-right wing -> right slash root
    (421.0, 86.0),  (450.0, 113.0), (477.0, 94.0),  (495.0, 107.0), (557.0, 77.0),  (544.0, 106.0),
    (596.0, 114.0), (554.0, 137.0), (570.0, 157.0), (591.0, 174.0),
    # Grounded twin lower prongs with stretched middle-of-V arch
    (520.0, 190.0), (532.0, 209.0), (478.0, 211.0), (438.0, 250.0), (473.0, 293.0), (463.0, 300.0),
    (513.0, 424.0), (451.0, 376.0), (398.0, 344.0), (378.0, 362.0), (354.0, 342.0), (318.0, 360.0),
    (292.0, 376.0), (282.0, 364.0), (221.0, 424.0), (240.0, 339.0), (229.0, 317.0), (260.0, 256.0),
    (229.0, 277.0), (222.0, 260.0), (180.0, 275.0),
)

_REF_CAVITY_POLY = np.asarray(
    [(x + _DX, y + _DY) for x, y in _V70_CAVITY_POLY],
    dtype=np.float32,
)

# Original v70 hole-rooted glass fracture graph (30 bold dark-trench cracks anchored to _V70_CAVITY_POLY).
_V70_GLASS_CRACKS = (
    # --- 1. PRIMARY HERO STRUCTURAL CRACKS ---
    ([(358.0, 141.0), (421.0, 86.0), (472.5, 49.9), (516.0, 0.0)], 3.4, 7.2, 1.05, 1),
    ([(358.0, 141.0), (324.0, 104.0), (320.0, 0.0)], 2.6, 5.6, 0.85, -1),
    ([(236.0, 37.0), (224.0, 0.0)], 2.2, 4.6, 0.72, -1),
    ([(296.0, 21.0), (299.0, 0.0)], 2.0, 4.2, 0.68, -1),
    ([(98.0, 166.0), (47.0, 126.2), (0.0, 88.0)], 3.4, 7.0, 1.00, 1),
    ([(154.0, 268.0), (0.0, 297.2)], 3.8, 7.6, 1.12, -1),
    ([(117.0, 245.0), (53.8, 262.0), (0.0, 281.0)], 2.8, 5.6, 0.84, 1),
    ([(554.0, 137.0), (636.0, 124.0), (798.0, 103.0)], 2.8, 5.8, 0.88, -1),
    ([(591.0, 174.0), (960.0, 101.9)], 2.8, 5.8, 0.86, -1),
    ([(221.0, 424.0), (184.0, 482.0), (146.0, 540.0)], 3.0, 6.2, 0.92, -1),
    ([(513.0, 424.0), (582.0, 482.0), (651.0, 540.0)], 3.0, 6.2, 0.92, 1),
    # --- 2. SECONDARY RADIAL GLASS CRACKS ---
    ([(162.0, 130.0), (126.0, 62.4), (104.0, 0.0)], 1.8, 3.0, 0.35, 1),
    ([(231.0, 111.0), (220.5, 58.8), (210.0, 0.0)], 1.5, 2.5, 0.28, -1),
    ([(191.0, 173.0), (96.0, 106.0), (0.0, 42.0)], 1.7, 2.8, 0.32, 1),
    ([(142.0, 218.0), (96.0, 210.0), (0.0, 218.0)], 1.8, 3.0, 0.36, -1),
    ([(450.0, 113.0), (525.0, 73.5), (582.0, 38.0), (620.0, 0.0)], 1.6, 2.8, 0.32, 1),
    ([(554.0, 137.0), (630.0, 64.4), (726.0, 0.0)], 1.4, 2.4, 0.26, 1),
    ([(520.0, 190.0), (636.0, 262.0), (772.0, 294.0)], 1.8, 2.8, 0.34, 1),
    ([(438.0, 250.0), (612.0, 332.0), (804.0, 412.0)], 2.0, 3.4, 0.42, 1),
    ([(260.0, 256.0), (166.0, 350.0), (72.0, 444.0), (0.0, 504.0)], 2.2, 4.0, 0.54, -1),
    ([(154.0, 268.0), (104.0, 336.0), (0.0, 392.0)], 1.8, 3.2, 0.38, -1),
    ([(318.0, 360.0), (314.0, 434.0), (306.0, 492.0), (298.0, 540.0)], 1.8, 3.0, 0.34, -1),
    ([(354.0, 342.0), (370.0, 428.0), (382.0, 488.0), (392.0, 540.0)], 1.8, 3.0, 0.34, 1),
    ([(398.0, 344.0), (464.0, 458.0), (506.0, 540.0)], 1.9, 3.4, 0.42, -1),
    # --- 3. SUBTLE DIAGONAL Y-FORKS & UPPER RING BRIDGES ---
    ([(166.0, 350.0), (114.0, 450.0), (72.0, 540.0)], 1.5, 2.6, 0.28, 1),
    ([(221.0, 424.0), (231.0, 488.0), (239.0, 540.0)], 1.4, 2.4, 0.24, 1),
    ([(513.0, 424.0), (730.0, 482.0), (836.0, 540.0)], 1.7, 3.0, 0.36, 1),
    ([(126.0, 62.4), (169.0, 66.4), (220.5, 58.8)], 1.3, 2.0, 0.20, -1),
    ([(472.5, 49.9), (506.5, 53.9), (525.0, 73.5)], 1.3, 2.2, 0.22, 1),
    ([(525.0, 73.5), (567.0, 65.5), (630.0, 64.4)], 1.3, 2.0, 0.20, -1),
)


def _shift_and_extend_crack(pts_xy):
    """Shift a v70 crack onto (480, 270) and ray-extend any border-touching tip cleanly to the frame edge."""
    shifted = [(x + _DX, y + _DY) for x, y in pts_xy]
    if len(shifted) < 2:
        return shifted
    orig_last_x, orig_last_y = pts_xy[-1]
    touched_border = (
        orig_last_x <= 0.5
        or orig_last_x >= cfg.W - 0.5
        or orig_last_y <= 0.5
        or orig_last_y >= cfg.H - 0.5
    )
    if not touched_border:
        return shifted
    x0, y0 = shifted[-2]
    x1, y1 = shifted[-1]
    if x1 <= 0.0 or x1 >= cfg.W or y1 <= 0.0 or y1 >= cfg.H:
        return shifted
    dx, dy = x1 - x0, y1 - y0
    t_candidates = []
    if dx < -1e-5:
        t_candidates.append((0.0 - x0) / dx)
    elif dx > 1e-5:
        t_candidates.append((float(cfg.W) - x0) / dx)
    if dy < -1e-5:
        t_candidates.append((0.0 - y0) / dy)
    elif dy > 1e-5:
        t_candidates.append((float(cfg.H) - y0) / dy)
    forward = [t for t in t_candidates if t >= 1.0]
    if forward:
        t_hit = min(forward)
        shifted[-1] = (x0 + dx * t_hit, y0 + dy * t_hit)
    return shifted


_REF_GLASS_CRACKS = tuple(
    (_shift_and_extend_crack(pts), root_hw, bevel_w, lip_gain, lit_side)
    for pts, root_hw, bevel_w, lip_gain, lit_side in _V70_GLASS_CRACKS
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


def _angular_plate_poly(xc, yc, length, width, angle, n_verts, rng):
    """Build a crisp, non-overlapping angular 3/4/5-vertex obsidian glass plate (locked v58/v70 style)."""
    ca, sa = math.cos(angle), math.sin(angle)
    nx, ny = -sa, ca
    hl, hw = 0.5 * length, 0.5 * width
    if n_verts == 3:
        local = [
            (hl * rng.uniform(0.95, 1.15), hw * rng.uniform(-0.22, 0.22)),
            (-hl * rng.uniform(0.55, 0.85), hw * rng.uniform(0.75, 1.05)),
            (-hl * rng.uniform(0.60, 0.90), -hw * rng.uniform(0.70, 1.02)),
        ]
    elif n_verts == 5:
        local = [
            (hl * rng.uniform(0.92, 1.12), hw * rng.uniform(-0.28, 0.18)),
            (hl * rng.uniform(0.18, 0.52), hw * rng.uniform(0.78, 1.05)),
            (-hl * rng.uniform(0.65, 0.92), hw * rng.uniform(0.52, 0.88)),
            (-hl * rng.uniform(0.75, 1.02), -hw * rng.uniform(0.45, 0.82)),
            (hl * rng.uniform(0.05, 0.42), -hw * rng.uniform(0.75, 1.02)),
        ]
    else:
        local = [
            (hl * rng.uniform(0.88, 1.10), hw * rng.uniform(0.32, 0.68)),
            (-hl * rng.uniform(0.72, 0.98), hw * rng.uniform(0.65, 1.02)),
            (-hl * rng.uniform(0.82, 1.08), -hw * rng.uniform(0.55, 0.92)),
            (hl * rng.uniform(0.76, 1.02), -hw * rng.uniform(0.48, 0.85)),
        ]
    pts = [(xc + ca * lx + nx * ly, yc + sa * lx + ny * ly) for lx, ly in local]
    p = np.asarray(pts, dtype=np.float32)
    c = p.mean(axis=0)
    ang = np.arctan2(p[:, 1] - c[1], p[:, 0] - c[0])
    return p[np.argsort(ang)]


def _build_ref_architectural_shards(rng):
    """
    Restored v70 Tempered Glass Burst 3D obsidian plates (20 crisp angular plates + 4 traced hero facets),
    centered onto (480, 270) inside the 51-vertex serrated silhouette.
    """
    plate_specs = [
        (153.0, 183.0, 53.0, 21.0,  12.0, 4, "rim",     10.10, 0.58),
        (178.0, 238.0, 63.0, 23.0, -19.0, 5, "rim",     10.10, 0.58),
        (212.0, 193.0, 54.0, 33.0, -12.0, 4, "mid_out", 10.85, 0.65),
        (232.0, 150.0, 46.0, 23.0, -53.0, 3, "mid_out", 10.85, 0.65),
        (250.0,  92.0, 43.0, 18.0,  68.0, 4, "rim",     10.10, 0.58),
        (259.0, 178.0, 51.0, 31.0, -25.0, 4, "mid_in",  11.70, 0.71),
        (305.0, 146.0, 48.0, 21.0, -30.0, 5, "mid_in",  11.70, 0.71),
        (330.0, 183.0, 50.0, 31.0,  11.0, 4, "core",    12.85, 0.76),
        (284.0, 208.0, 51.0, 29.0,  -9.0, 3, "mid_in",  11.70, 0.71),
        (235.0, 234.0, 55.0, 25.0, -16.0, 4, "mid_out", 10.85, 0.65),
        (320.0, 229.0, 41.0, 21.0, -12.0, 4, "core",    12.85, 0.76),
        (382.0, 151.0, 50.0, 20.0, -38.0, 5, "mid_in",  11.70, 0.71),
        (424.0, 128.0, 41.0, 25.0,  13.0, 4, "mid_out", 10.85, 0.65),
        (464.0, 149.0, 55.0, 28.0, -23.0, 3, "mid_out", 10.85, 0.65),
        (516.0, 123.0, 55.0, 22.0, -36.0, 4, "rim",     10.10, 0.58),
        (540.0, 159.0, 42.0, 25.0,   2.0, 4, "rim",     10.10, 0.58),
        (490.0, 184.0, 57.0, 27.0,  -5.0, 5, "mid_out", 10.85, 0.65),
        (421.0, 184.0, 66.0, 33.0, -12.0, 4, "mid_in",  11.70, 0.71),
        (373.0, 210.0, 43.0, 29.0, -28.0, 3, "core",    12.85, 0.76),
        (432.0, 221.0, 51.0, 22.0, -14.0, 4, "mid_in",  11.70, 0.71),
    ]
    plates = [
        (
            _angular_plate_poly(xc + _DX, yc + _DY, slen, swid, math.radians(ang_deg), nv, rng),
            tier,
            z0,
            thick,
        )
        for xc, yc, slen, swid, ang_deg, nv, tier, z0, thick in plate_specs
    ]

    # --- 4 TRACED HERO FACETS (crown spire + grounded twin lower wedges + middle-of-V bridge) ---
    hero_facets = [
        ([(268.0, 107.0), (292.0, 47.0), (311.0, 111.0), (289.0, 131.0)],                 "mid_out", 10.85, 0.66),
        ([(382.0, 274.0), (428.0, 249.0), (454.0, 294.0), (496.0, 399.0), (448.0, 353.0)], "mid_out", 10.85, 0.66),
        ([(268.0, 260.0), (305.0, 297.0), (278.0, 329.0), (235.0, 397.0), (249.0, 327.0)], "mid_out", 10.85, 0.66),
        ([(289.0, 251.0), (366.0, 232.0), (394.0, 286.0), (374.0, 344.0), (318.0, 346.0)], "core",    12.20, 0.74),
    ]
    for pts, tier, z0, thick in hero_facets:
        shifted = np.asarray([(x + _DX, y + _DY) for x, y in pts], dtype=np.float32)
        plates.append((shifted, tier, z0, thick))
    return plates


def _prebake_inner_mirror_panes(sdf_cavity, rng):
    """
    Partition the shattered glass surrounding the hole into physical mirror panes bounded by _REF_GLASS_CRACKS.
    Each pane gets its own UV refraction offset/rotation and tilted mirror sheen.
    """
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
        cfg.smoothstep(0.0, 8.0, sdf_cavity)
        * (1.0 - cfg.smoothstep(1.02, 1.38, cfg.R_NORM_GRID))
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
        tx = float(rng.uniform(6.5, 14.5)) * sgn_x
        ty = float(rng.uniform(5.5, 12.5)) * sgn_y
        if cy_p < cfg.H * 0.46:
            ty = min(ty, 4.0)
        rot = math.radians(float(rng.uniform(1.6, 3.6)) * sgn_y)
        cr, sr = math.cos(rot), math.sin(rot)
        rx = xs - cx_p
        ry = ys - cy_p

        pane_du[m] = np.clip(tx + (cr - 1.0) * rx - sr * ry, -24.0, 24.0).astype(np.float32)
        pane_dv[m] = np.clip(ty + sr * rx + (cr - 1.0) * ry, -24.0, 24.0).astype(np.float32)

        ang = math.radians(float(rng.uniform(-160.0, 20.0)))
        proj = np.clip((rx * math.cos(ang) + ry * math.sin(ang)) / span, -1.0, 1.0)
        is_bright_pane = (lbl % 3 == 0) and (cy_p > cfg.H * 0.44)
        if is_bright_pane:
            pane_sheen[m] = (0.09 + 0.14 * cfg.smoothstep(-0.6, 0.85, proj)).astype(np.float32)
            pane_dark[m] = 0.05
        else:
            pane_sheen[m] = (0.02 + 0.05 * cfg.smoothstep(-0.5, 0.9, proj)).astype(np.float32)
            pane_dark[m] = float(rng.uniform(0.06, 0.13)) if (cy_p > cfg.H * 0.45) else float(rng.uniform(0.14, 0.26))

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
    """Rasterize a v70 mirror-glass fracture trench (pitch-black carved core + crimson bevel lip + silver glint)."""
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

    pad = int(math.ceil(root_hw + bevel_w + 10.0))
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
        valid = (u >= -0.02) & (u <= 1.02)
        t = np.clip(u, 0.0, 1.0)
        v = dy * tx - dx * ty
        d = float(lit_side) * v
        abs_v = np.abs(v)
        s_loc = s0 + t * (s1 - s0)

        taper = np.clip((1.0 - s_loc) ** 0.78, 0.14, 1.0)
        hw = np.maximum(0.55, root_hw * taper)
        bw_pos = bevel_w * (0.28 + 0.72 * taper)
        bw_neg = (0.25 * bevel_w) * (0.25 + 0.75 * taper)

        cut = cfg.smoothstep(hw + 0.55, np.maximum(0.08, hw - 0.45), abs_v) * valid
        bevel_pos = (
            cfg.smoothstep(hw - 0.25, hw + 0.50, d)
            * cfg.smoothstep(hw + bw_pos + 1.0, hw + bw_pos * 0.20, d)
            * (0.36 + 0.64 * taper)
            * valid
        )
        bevel_neg = (
            cfg.smoothstep(hw - 0.25, hw + 0.40, -d)
            * cfg.smoothstep(hw + bw_neg + 0.8, hw + 0.22, -d)
            * (0.16 + 0.24 * taper)
            * valid
        )
        wall_val = np.maximum(bevel_pos, bevel_neg)

        lip_w = 1.05 + 1.15 * taper
        lip_spec = (
            cfg.smoothstep(hw - 0.15, hw + 0.45, d)
            * cfg.smoothstep(hw + lip_w + 0.70, hw + 0.35, d)
            * lip_gain
            * (taper ** 1.35)
            * valid
        )
        silver_glint = (
            cfg.smoothstep(hw - 0.10, hw + 0.45, -d)
            * cfg.smoothstep(hw + 1.85, hw + 0.45, -d)
            * (0.35 + 0.45 * (1.0 - taper))
            * valid
        )

        box = (slice(by0, by1), slice(bx0, bx1))
        np.maximum(occ_buf[box], cut, out=occ_buf[box])
        np.maximum(wall_buf[box], wall_val, out=wall_buf[box])
        np.maximum(crest_buf[box], lip_spec, out=crest_buf[box])
        np.maximum(glint_buf[box], silver_glint, out=glint_buf[box])


def _prebake_exact_ref_cracks(sdf_cavity):
    """Prebake v70 dark-trench glass cracks clipped cleanly outside the serrated aperture."""
    occ = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    wall = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    crest = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    glint = np.zeros((cfg.H, cfg.W), dtype=np.float32)

    for pts_xy, root_hw, bevel_w, lip_gain, lit_side in _REF_GLASS_CRACKS:
        _rasterize_glass_crack(pts_xy, root_hw, bevel_w, lip_gain, lit_side, occ, wall, crest, glint)

    obsidian_protect = 1.0 - 0.88 * occ
    bloom_n = cfg.gaussian_blur(wall, 2.4) * obsidian_protect
    bloom_w = cfg.gaussian_blur(wall, 7.5) * obsidian_protect
    wall_clean = wall * (1.0 - 0.82 * occ)
    tear_wall_hdr = (wall_clean * 1.58 + 0.38 * bloom_n + 0.14 * bloom_w)[..., None] * BLOOD_LINEAR_RGB
    tear_crest_mask = (crest * (1.0 - 0.75 * occ) * 0.65).astype(np.float32)
    tear_glint_hdr = (glint * (1.0 - 0.70 * occ) * 0.42)[..., None] * SILVER_GLINT_RGB

    glass_clip = (cfg.smoothstep(-6.0, 0.0, sdf_cavity) * _border_feather(14.0)).astype(np.float32)
    occ *= glass_clip
    tear_crest_mask *= glass_clip
    tear_wall_hdr *= glass_clip[..., None]
    tear_glint_hdr *= glass_clip[..., None]
    return occ, tear_wall_hdr, tear_crest_mask, tear_glint_hdr


def _prebake_cavity_and_underglow(cx, cy, r_bh):
    """
    Restored v70 unified dark cavity + cohesive arterial ruby underglow (core + rim + slash corridor) +
    Sobel directional glass-bevel outline masks for temporal dark-red -> white -> crimson shift.
    """
    sdf = _polygon_sdf(_REF_CAVITY_POLY, cfg.XX_GRID, cfg.YY_GRID)
    dy = (cfg.YY_GRID - cy) / max(r_bh * 1.10, 1.0)
    r_ell = np.hypot((cfg.XX_GRID - cx) / max(r_bh, 1.0), dy)

    cavity_dark = np.clip(
        0.90 * cfg.smoothstep(3.8, -11.0, sdf) + 0.12 * cfg.smoothstep(12.0, -2.0, sdf),
        0.0,
        0.92,
    ).astype(np.float32)

    # Cohesive arterial ruby underglow throughout the extended cavity + left/right slash corridors.
    core_ruby = np.exp(-((r_ell / 0.54) ** 1.5)) * 0.56 * cfg.smoothstep(6.0, -8.0, sdf)
    rim_under = np.exp(-((sdf / 13.0) ** 2)) * 0.52

    seam_dist_y = (cfg.YY_GRID - (cy + _SLASH_SLOPE * (cfg.XX_GRID - cx))) / 28.0
    seam_x_falloff = np.exp(-((np.abs(cfg.XX_GRID - cx) / (r_bh * 2.85)) ** 1.6))
    left_seam_boost = 1.0 + 0.55 * cfg.smoothstep(cx - 100.0, cx - 250.0, cfg.XX_GRID)
    corridor_glow = np.exp(-(seam_dist_y ** 2)) * seam_x_falloff * left_seam_boost

    underglow = (core_ruby + rim_under + 0.40 * corridor_glow).astype(np.float32)

    # Smooth the SDF slightly in the lower V-arch zone so the glowing rim rounds smoothly.
    lower_smooth_mask = cfg.smoothstep(224.0 + _DY, 265.0 + _DY, cfg.YY_GRID)
    sdf_blur = cfg.gaussian_blur(sdf, 1.8)
    sdf_rim = sdf + (sdf_blur - sdf) * (0.75 * lower_smooth_mask)

    gx = cv2.Sobel(sdf_rim, cv2.CV_32F, 1, 0, ksize=3)
    gy = cv2.Sobel(sdf_rim, cv2.CV_32F, 0, 1, ksize=3)
    gn = np.maximum(np.hypot(gx, gy), 1e-4)
    nx, ny = gx / gn, gy / gn

    # Dual key-light response: catches upper/V-chevron/wing ridges AND lower downward-pointing shard bevels.
    lit_upper = np.clip(0.32 * nx - 0.88 * ny, 0.0, 1.0)
    lit_lower = np.clip(0.55 * np.abs(nx) + 0.65 * ny, 0.0, 1.0) * cfg.smoothstep(
        210.0 + _DY, 290.0 + _DY, cfg.YY_GRID
    )
    lit_edge = np.clip(np.maximum(lit_upper, lit_lower * 0.92), 0.0, 1.0)

    feather = _border_feather(14.0)
    rim_core = np.exp(-((sdf_rim / 3.4) ** 2)) * (0.72 + 0.52 * lit_edge)
    rim_aura = np.exp(-((sdf_rim / 11.5) ** 2)) * 0.42
    break_rim_red = ((rim_core + rim_aura) * feather).astype(np.float32)
    break_rim_spec = (
        np.exp(-((sdf_rim / 1.85) ** 2)) * (0.14 + 0.34 * (lit_edge ** 1.25)) * feather
    ).astype(np.float32)
    return sdf, cavity_dark, underglow, break_rim_red, break_rim_spec


def prebake_crater_atlas(seed=204):
    """Construct centered v70 Tempered Glass Burst cavity, 33 thick inward-sinking obsidian shards, and 30 glass cracks."""
    rng = np.random.default_rng(seed)
    cx, cy = float(cfg.CX), float(cfg.CY)
    r_bh = float(cfg.R_BH)

    shards = []
    anim_meta = []
    shard_id = 0

    def _add_shard(poly, z0, thickness, bevel_inset, bevel_depth, tilt_rx, tilt_ry, tier):
        nonlocal shard_id
        # Subtle smoked-obsidian front reflection mask (modulated live by Fresnel viewing angle).
        if tier in ("rim", "corridor"):
            wmask = float(rng.uniform(0.32, 0.46))
        elif tier == "mid_out":
            wmask = float(rng.uniform(0.28, 0.40))
        elif tier == "mid_in":
            wmask = float(rng.uniform(0.22, 0.32))
        else:
            wmask = float(rng.uniform(0.16, 0.25))

        sh = mesh3d.build_beveled_prism_mesh(
            poly,
            z0=z0,
            thickness=thickness,
            bevel_inset=bevel_inset,
            bevel_depth=bevel_depth,
            tilt_rx=tilt_rx,
            tilt_ry=tilt_ry,
            shard_id=shard_id,
            world_mask=wmask,
        )
        shards.append(sh)

        epic_scale = float(z0) / mesh3d.FOCAL
        epic_x = (cx - float(cfg.W) * 0.5) * epic_scale
        epic_y = (cy - float(cfg.H) * 0.5) * epic_scale
        px, py = float(sh["pivot"][0]) - epic_x, float(sh["pivot"][1]) - epic_y
        dist = math.hypot(px, py)
        if dist > 1e-4:
            ux, uy = px / dist, py / dist
        else:
            ang = float(rng.uniform(0.0, math.tau))
            ux, uy = math.cos(ang), math.sin(ang)

        tx, ty = -uy, ux
        slip = float(rng.uniform(-0.35, 0.35))

        # Restored v70 inward-sinking optical-flow motion (positive pull toward center, positive z receding).
        if tier == "core":
            z_snap, z_suck = float(rng.uniform(0.35, 0.72)), float(rng.uniform(0.88, 1.55))
            pull_snap, pull_suck = float(rng.uniform(0.03, 0.065)), float(rng.uniform(0.095, 0.185))
            tilt_mag = float(rng.uniform(0.11, 0.22))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.28, 0.58))
        elif tier == "mid_in":
            z_snap, z_suck = float(rng.uniform(0.24, 0.52)), float(rng.uniform(0.62, 1.18))
            pull_snap, pull_suck = float(rng.uniform(0.025, 0.052)), float(rng.uniform(0.075, 0.15))
            tilt_mag = float(rng.uniform(0.09, 0.18))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.22, 0.48))
        elif tier == "mid_out":
            z_snap, z_suck = float(rng.uniform(0.15, 0.36)), float(rng.uniform(0.42, 0.85))
            pull_snap, pull_suck = float(rng.uniform(0.02, 0.042)), float(rng.uniform(0.055, 0.11))
            tilt_mag = float(rng.uniform(0.07, 0.15))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.18, 0.40))
        elif tier == "rim":
            z_snap, z_suck = float(rng.uniform(0.10, 0.25)), float(rng.uniform(0.28, 0.60))
            pull_snap, pull_suck = float(rng.uniform(0.015, 0.032)), float(rng.uniform(0.042, 0.088))
            tilt_mag = float(rng.uniform(0.05, 0.12))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.14, 0.32))
        else:
            z_snap, z_suck = float(rng.uniform(0.12, 0.28)), float(rng.uniform(0.28, 0.62))
            pull_snap, pull_suck = float(rng.uniform(0.015, 0.032)), float(rng.uniform(0.038, 0.075))
            tilt_mag = float(rng.uniform(0.06, 0.13))
            twist_dir = float(rng.choice([-1.0, 1.0])) * float(rng.uniform(0.14, 0.32))

        tilt_dir_x = -uy * tilt_mag + float(rng.uniform(-0.07, 0.07))
        tilt_dir_y = ux * tilt_mag + float(rng.uniform(-0.07, 0.07))

        jitter_freq = float(rng.uniform(44.0, 74.0))
        jitter_phase = float(rng.uniform(0.0, math.tau))
        jitter_amp = float(rng.uniform(0.005, 0.013))
        base_rz = float(rng.uniform(-0.24, 0.24)) if tier != "corridor" else float(rng.uniform(-0.18, 0.18))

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

    for poly, tier, z0, thick in _build_ref_architectural_shards(rng):
        c_xy = poly.mean(axis=0)
        ang = math.atan2(c_xy[1] - cy, c_xy[0] - cx)
        ca, sa = math.cos(ang), math.sin(ang)

        roll_u = float(rng.random())
        if roll_u < 0.32:
            ang_mag = float(rng.uniform(0.68, 0.96))
        elif roll_u < 0.74:
            ang_mag = float(rng.uniform(0.40, 0.68))
        else:
            ang_mag = float(rng.uniform(0.24, 0.42))

        rand_axis = float(rng.uniform(-math.pi, math.pi))
        ax_x = 0.45 * (-sa) + 0.55 * math.cos(rand_axis)
        ax_y = 0.45 * ca + 0.55 * math.sin(rand_axis)
        ax_n = max(1e-4, math.hypot(ax_x, ax_y))
        b_inset = 0.08 if tier in ("core", "mid_in") else 0.065
        _add_shard(
            poly,
            z0=z0,
            thickness=thick,
            bevel_inset=b_inset,
            bevel_depth=float(rng.uniform(0.08, 0.13)),
            tilt_rx=(ax_x / ax_n) * ang_mag,
            tilt_ry=(ax_y / ax_n) * ang_mag,
            tier=tier,
        )

    slash_angle = math.atan(_SLASH_SLOPE)
    seam_specs = [
        # 3 continuous left-corridor slash seam plates bridging x=0..154 into the v70 hole's left slash root
        (30.0,  -6.0, 58.0, 21.0, -0.10, 10.05, 0.62),
        (82.0,   7.0, 62.0, 23.0,  0.11,  9.88, 0.64),
        (132.0, -6.0, 56.0, 21.0, -0.09, 10.08, 0.60),
        # 6 continuous right-corridor slash seam plates bridging x=591..960 from the v70 hole's right slash root
        (618.0, -8.0, 62.0, 22.0, -0.11, 10.05, 0.62),
        (678.0,  9.0, 66.0, 24.0,  0.12,  9.85, 0.64),
        (738.0, -7.0, 64.0, 23.0, -0.11, 10.12, 0.62),
        (798.0,  8.0, 64.0, 22.0,  0.10, 10.00, 0.60),
        (858.0, -8.0, 62.0, 22.0, -0.11,  9.92, 0.60),
        (918.0,  7.0, 56.0, 19.0,  0.10, 10.05, 0.56),
    ]
    for xc, y_off, slen, swid, ajit, z0, thick in seam_specs:
        yc = cy + _SLASH_SLOPE * (xc - cx) + y_off
        poly = _angular_plate_poly(xc, yc, slen, swid, slash_angle + ajit, 4, rng)
        s_mag = float(rng.uniform(0.38, 0.88))
        s_axis = float(rng.uniform(-math.pi, math.pi))
        _add_shard(
            poly,
            z0=z0,
            thickness=thick,
            bevel_inset=0.065,
            bevel_depth=float(rng.uniform(0.08, 0.12)),
            tilt_rx=math.cos(s_axis) * s_mag,
            tilt_ry=math.sin(s_axis) * s_mag,
            tier="corridor",
        )

    sdf, cavity_dark, underglow, break_rim_red, break_rim_spec = _prebake_cavity_and_underglow(cx, cy, r_bh)
    pane_du, pane_dv, pane_sheen, pane_dark, _ = _prebake_inner_mirror_panes(sdf, rng)
    tear_occ, tear_wall_hdr, tear_crest_mask, tear_glint_hdr = _prebake_exact_ref_cracks(sdf)
    fault_occ = _prebake_fault_seam() * cfg.smoothstep(-6.0, 0.0, sdf).astype(np.float32)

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
