"""Tempered Glass Burst crater (v69): multi-step serrated obsidian glass silhouette with stretched grounded lower wedges, custom-fitted 3D obsidian shards, synchronized dark-red-to-white-and-back outline & bevel ignition, continuous left/right slash seams, and v60 mirror-refracting cracks."""

import math
import cv2
import numpy as np
from . import config as cfg
from . import mesh3d
from .snap1_spokes import FAULT_PATHS, segments

# Linear HDR deep dark blood-obsidian faces + arterial crimson fracture walls + disciplined crimson-rose bevels
OBSIDIAN_TINT = (0.045, 0.003, 0.005)
WALL_CRIMSON_HDR = (3.65, 0.044, 0.066)
BEVEL_HOT_HDR = (3.85, 2.15, 2.40)

BLOOD_LINEAR_RGB = np.array([1.0, 0.036, 0.054], dtype=np.float32)
RUBY_UNDERGLOW_RGB = np.array([1.35, 0.042, 0.060], dtype=np.float32)
OBSIDIAN_RGB = np.array([0.020, 0.002, 0.004], dtype=np.float32)
BEVEL_ELBOW_RGB = np.array([3.30, 2.28, 2.52], dtype=np.float32)
SILVER_GLINT_RGB = np.array([0.92, 0.94, 0.98], dtype=np.float32)
MELT_CRIMSON_RGB = np.array([1.55, 0.28, 0.31], dtype=np.float32)

_SLASH_SLOPE = -0.215

# Stretched Tempered Glass Burst silhouette (51 verts): crisp multi-step angular broken-glass serrations
# around the upper crown & swept right wing, plus stretched grounded twin lower fracture wedges!
_REF_CAVITY_POLY = np.array(
    [
        # Crown (left slash root -> serrated upper-left mountain spires -> V-chevron valley)
        (154.0, 268.0), (117.0, 245.0), (142.0, 218.0), (177.0, 214.0), (158.0, 201.0), (98.0, 166.0),
        (191.0, 173.0), (162.0, 130.0), (208.0, 146.0), (231.0, 111.0), (215.0, 78.0),  (243.0, 91.0),
        (236.0, 37.0),  (264.0, 77.0),  (296.0, 21.0),  (299.0, 65.0),  (319.0, 57.0),  (324.0, 104.0),
        (342.0, 97.0),  (358.0, 141.0),
        # Swept serrated upper-right wing -> right slash root
        (421.0, 86.0),  (450.0, 113.0), (477.0, 94.0),  (495.0, 107.0), (557.0, 77.0),  (544.0, 106.0),
        (596.0, 114.0), (554.0, 137.0), (570.0, 157.0), (591.0, 174.0),
        # Original Tempered Glass Burst outer prongs (y=424) with the middle of the V stretched downward (y=342..362)!
        (520.0, 190.0), (532.0, 209.0), (478.0, 211.0), (438.0, 250.0), (473.0, 293.0), (463.0, 300.0),
        (513.0, 424.0), (451.0, 376.0), (398.0, 344.0), (378.0, 362.0), (354.0, 342.0), (318.0, 360.0),
        (292.0, 376.0), (282.0, 364.0), (221.0, 424.0), (240.0, 339.0), (229.0, 317.0), (260.0, 256.0),
        (229.0, 277.0), (222.0, 260.0), (180.0, 275.0),
    ],
    dtype=np.float32,
)

# Hole-rooted glass fracture graph anchored directly to the Tempered Glass Burst silhouette vertices!
# Restored v60 disciplined dark-trench glass-crack style (zero laser beams!), plus exact left/right slash-seam continuity.
_REF_GLASS_CRACKS = (
    # --- 1. PRIMARY HERO STRUCTURAL CRACKS ---
    ([(358.0, 141.0), (421.0, 86.0), (472.5, 49.9), (516.0, 0.0)], 3.4, 7.2, 1.05, 1),
    ([(358.0, 141.0), (324.0, 104.0), (320.0, 0.0)], 2.6, 5.6, 0.85, -1),
    ([(236.0, 37.0), (224.0, 0.0)], 2.2, 4.6, 0.72, -1),
    ([(296.0, 21.0), (299.0, 0.0)], 2.0, 4.2, 0.68, -1),
    ([(98.0, 166.0), (47.0, 126.2), (0.0, 88.0)], 3.4, 7.0, 1.00, 1),
    ([(154.0, 268.0), (0.0, 301.1)], 3.8, 7.6, 1.12, -1),
    ([(117.0, 245.0), (53.8, 262.0), (0.0, 281.0)], 2.8, 5.6, 0.84, 1),
    ([(554.0, 137.0), (636.0, 124.0), (798.0, 103.0)], 2.8, 5.8, 0.88, -1),
    ([(591.0, 174.0), (960.0, 94.7)], 2.8, 5.8, 0.86, -1),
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
    """Build a crisp, non-overlapping angular 3/4/5-vertex obsidian glass plate (locked v58 style)."""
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
    Tempered Glass Burst 3D obsidian plates (20 crisp angular plates + 4 traced hero facets),
    fitted cleanly inside the serrated Tempered Glass Burst silhouette with stretched lower wedges!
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
        (_angular_plate_poly(xc, yc, slen, swid, math.radians(ang_deg), nv, rng), tier, z0, thick)
        for xc, yc, slen, swid, ang_deg, nv, tier, z0, thick in plate_specs
    ]

    # --- 4 TRACED HERO FACETS (crown spire + original lower wedges + extended middle-of-V bridge facet!) ---
    hero_facets = [
        ([(268.0, 107.0), (292.0, 47.0), (311.0, 111.0), (289.0, 131.0)],                 "mid_out", 10.85, 0.66),
        ([(382.0, 274.0), (428.0, 249.0), (454.0, 294.0), (496.0, 399.0), (448.0, 353.0)], "mid_out", 10.85, 0.66),
        ([(268.0, 260.0), (305.0, 297.0), (278.0, 329.0), (235.0, 397.0), (249.0, 327.0)], "mid_out", 10.85, 0.66),
        ([(289.0, 251.0), (366.0, 232.0), (394.0, 286.0), (374.0, 344.0), (318.0, 346.0)], "core",    12.20, 0.74),
    ]
    for pts, tier, z0, thick in hero_facets:
        plates.append((np.asarray(pts, dtype=np.float32), tier, z0, thick))
    return plates


def _prebake_inner_mirror_panes(sdf_cavity, rng):
    """
    Partition the shattered glass surrounding the hole into REAL physical mirror panes bounded by _REF_GLASS_CRACKS!
    Each pane gets its own UV refraction offset/rotation and tilted mirror sheen so the white ring & floor
    visibly break and stair-step across every inner crack line!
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
    ).astype(np.float32)

    for lbl in range(1, n_labels):
        m = labels == lbl
        cnt = int(np.sum(m))
        if cnt < 45:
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

        pane_du[m] = (tx + (cr - 1.0) * rx - sr * ry).astype(np.float32)
        pane_dv[m] = (ty + sr * rx + (cr - 1.0) * ry).astype(np.float32)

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


def _prebake_fault_seam(rng):
    """Prebake subtle Snap 1 FAULT_PATHS fracture trenches for seamless Snap 1 -> Snap 2 continuity."""
    occ = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    wall = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    crest = np.zeros((cfg.H, cfg.W), dtype=np.float32)

    for side, _, path in FAULT_PATHS:
        for box, valid, v, s, depth, hot in segments(path, 35):
            d = side * v
            taper = (1.0 - s) ** 0.72
            core_hw = np.clip(0.50 + 1.15 * taper + 0.05 * depth, 0.45, 2.20)
            cut = cfg.smoothstep(core_hw + 0.45, core_hw - 0.35, np.abs(v)) * valid

            rim_w = 1.45 + 1.85 * taper + 0.075 * depth
            bevel_pos = (
                cfg.smoothstep(core_hw - 0.25, core_hw + 0.40, d)
                * cfg.smoothstep(core_hw + rim_w + 0.60, core_hw + rim_w * 0.25, d)
                * valid
            )
            neg_w = 0.70 + 0.60 * taper
            bevel_neg = (
                cfg.smoothstep(core_hw - 0.25, core_hw + 0.30, -d)
                * cfg.smoothstep(core_hw + neg_w + 0.45, core_hw + 0.18, -d)
                * valid
            )
            w_val = bevel_pos * (0.64 + 0.40 * hot) + bevel_neg * (0.20 + 0.14 * hot)

            kink_gate = cfg.smoothstep(0.68, 0.96, hot) * cfg.smoothstep(0.90, 0.08, s)
            lip = (
                cfg.smoothstep(core_hw - 0.15, core_hw + 0.32, d)
                * cfg.smoothstep(core_hw + 1.35, core_hw + 0.32, d)
                * valid
            )
            glint = kink_gate * lip * rng.uniform(0.85, 1.15)

            np.maximum(occ[box], cut, out=occ[box])
            np.maximum(wall[box], w_val, out=wall[box])
            np.maximum(crest[box], glint, out=crest[box])

    obsidian_protect = 1.0 - 0.85 * occ
    narrow = cfg.gaussian_blur(wall, 2.8)
    wide = cfg.gaussian_blur(wall, 9.5)
    radial_gate = 0.42 + 0.58 * cfg.smoothstep(0.10, 0.55, cfg.R_NORM_GRID)
    scatter_scalar = (0.50 * narrow + 0.52 * wide) * obsidian_protect * radial_gate
    wall_clean = wall * (1.0 - 0.74 * occ)

    fault_wall_hdr = (wall_clean * 1.05)[..., None] * BLOOD_LINEAR_RGB
    fault_scatter_hdr = (scatter_scalar * 0.46)[..., None] * BLOOD_LINEAR_RGB
    fault_crest_hdr = (crest * 0.48)[..., None] * BEVEL_ELBOW_RGB
    return occ, fault_wall_hdr, fault_crest_hdr, fault_scatter_hdr


def _rasterize_glass_crack(pts_xy, root_hw, bevel_w, lip_gain, lit_side, occ_buf, wall_buf, crest_buf, glint_buf):
    """Rasterize a real mirror-glass fracture trench (pitch-black carved core + tight crimson lip + 1px silver glint)."""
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
        s0 = d0 / total_len
        s1 = d1 / total_len
        bx0 = max(0, int(math.floor(min(x0, x1))) - pad)
        bx1 = min(cfg.W, int(math.ceil(max(x0, x1))) + pad + 1)
        by0 = max(0, int(math.floor(min(y0, y1))) - pad)
        by1 = min(cfg.H, int(math.ceil(max(y0, y1))) + pad + 1)
        if bx1 <= bx0 or by1 <= by0:
            continue

        tx = (x1 - x0) / sl
        ty = (y1 - y0) / sl
        xs = cfg.XX_GRID[by0:by1, bx0:bx1]
        ys = cfg.YY_GRID[by0:by1, bx0:bx1]
        dx = xs - x0
        dy = ys - y0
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


def _prebake_exact_ref_cracks():
    """Prebake crisp dark-trench glass cracks with tight crimson lips & silver mirror edge glints."""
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
    # Keep tear_crest_mask as scalar so render_crater_layer can drive its dark-red -> hot-white -> crimson colorshift!
    tear_crest_mask = (crest * (1.0 - 0.75 * occ) * 0.65).astype(np.float32)
    tear_glint_hdr = (glint * (1.0 - 0.70 * occ) * 0.42)[..., None] * SILVER_GLINT_RGB
    return occ, tear_wall_hdr, tear_crest_mask, tear_glint_hdr


def _prebake_cavity_and_underglow(cx, cy, r_bh):
    """Prebake unified extended REF dark cavity + scalar rim masks for temporal dark-red -> white -> crimson outline shift."""
    sdf = _polygon_sdf(_REF_CAVITY_POLY, cfg.XX_GRID, cfg.YY_GRID)
    dy = (cfg.YY_GRID - cy) / max(r_bh * 1.10, 1.0)
    r_ell = np.hypot((cfg.XX_GRID - cx) / max(r_bh, 1.0), dy)

    cavity_dark = np.clip(
        0.90 * cfg.smoothstep(3.8, -11.0, sdf) + 0.12 * cfg.smoothstep(12.0, -2.0, sdf),
        0.0,
        0.92,
    ).astype(np.float32)

    # Cohesive arterial ruby underglow throughout the entire extended cavity (upper + lower shards!)
    core_ruby = np.exp(-((r_ell / 0.54) ** 1.5)) * 0.56 * cfg.smoothstep(6.0, -8.0, sdf)
    rim_under = np.exp(-((sdf / 13.0) ** 2)) * 0.52

    # Strong slash-corridor underglow on BOTH left & right sides so the left seam stays unbroken!
    seam_dist_y = (cfg.YY_GRID - (cy + _SLASH_SLOPE * (cfg.XX_GRID - cx))) / 28.0
    seam_x_falloff = np.exp(-((np.abs(cfg.XX_GRID - cx) / (r_bh * 2.85)) ** 1.6))
    left_seam_boost = 1.0 + 0.55 * cfg.smoothstep(240.0, 90.0, cfg.XX_GRID)
    corridor_glow = np.exp(-(seam_dist_y ** 2)) * seam_x_falloff * left_seam_boost

    underglow = (core_ruby + rim_under + 0.40 * corridor_glow).astype(np.float32)

    # Smooth the SDF slightly in the lower V-arch zone so the glowing rim rounds smoothly without polygon faceting!
    lower_smooth_mask = cfg.smoothstep(224.0, 265.0, cfg.YY_GRID)
    sdf_blur = cfg.gaussian_blur(sdf, 1.8)
    sdf_rim = sdf + (sdf_blur - sdf) * (0.75 * lower_smooth_mask)

    # Full-perimeter organic glass-bevel outline extending around BOTH upper ridges AND lower shard tips!
    # Keep break_rim_red & break_rim_spec as scalars so render_crater_layer shifts them dark-red -> white -> crimson!
    gx = cv2.Sobel(sdf_rim, cv2.CV_32F, 1, 0, ksize=3)
    gy = cv2.Sobel(sdf_rim, cv2.CV_32F, 0, 1, ksize=3)
    gn = np.maximum(np.hypot(gx, gy), 1e-4)
    nx, ny = gx / gn, gy / gn

    # Dual key-light response: catches upper/V-chevron/wing ridges AND lower downward-pointing shard bevels!
    lit_upper = np.clip(0.32 * nx - 0.88 * ny, 0.0, 1.0)
    lit_lower = np.clip(0.55 * np.abs(nx) + 0.65 * ny, 0.0, 1.0) * cfg.smoothstep(210.0, 290.0, cfg.YY_GRID)
    lit_edge = np.clip(np.maximum(lit_upper, lit_lower * 0.92), 0.0, 1.0)

    rim_core = np.exp(-((sdf_rim / 3.4) ** 2)) * (0.72 + 0.52 * lit_edge)
    rim_aura = np.exp(-((sdf_rim / 11.5) ** 2)) * 0.42
    break_rim_red = (rim_core + rim_aura).astype(np.float32)
    break_rim_spec = (np.exp(-((sdf_rim / 1.85) ** 2)) * (0.14 + 0.34 * (lit_edge ** 1.25))).astype(np.float32)
    return sdf, cavity_dark, underglow, break_rim_red, break_rim_spec


def prebake_crater_atlas(seed=204):
    """Construct pixel-verified REF center silhouette, locked v58 3D obsidian shards, and mirror-refracting inner cracks."""
    rng = np.random.default_rng(seed)
    cx, cy = float(cfg.CX), float(cfg.CY)
    r_bh = float(cfg.R_BH)

    shards = []
    anim_meta = []
    shard_id = 0

    def _add_shard(poly, z0, thickness, bevel_inset, bevel_depth, tilt_rx, tilt_ry, tier, drift_dir=None):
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
        )
        shards.append(sh)

        px, py = float(sh["pivot"][0]), float(sh["pivot"][1])
        dist = math.hypot(px, py)
        if drift_dir is not None:
            ux, uy = drift_dir
        elif dist > 1e-4:
            ux, uy = px / dist, py / dist
        else:
            ang = float(rng.uniform(0.0, 2.0 * math.pi))
            ux, uy = math.cos(ang), math.sin(ang)

        tx, ty = -uy, ux
        slip = float(rng.uniform(-0.35, 0.35))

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
        jitter_phase = float(rng.uniform(0.0, 2.0 * math.pi))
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

    plates = _build_ref_architectural_shards(rng)
    for poly, tier, z0, thick in plates:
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
        tilt_rx = (ax_x / ax_n) * ang_mag
        tilt_ry = (ax_y / ax_n) * ang_mag

        b_inset = 0.08 if tier in ("core", "mid_in") else 0.065
        _add_shard(
            poly,
            z0=z0,
            thickness=thick,
            bevel_inset=b_inset,
            bevel_depth=float(rng.uniform(0.08, 0.13)),
            tilt_rx=tilt_rx,
            tilt_ry=tilt_ry,
            tier=tier,
        )

    slash_angle = math.atan(_SLASH_SLOPE)
    seam_specs = [
        # 4 continuous left-corridor slash seam plates bridging x=0..186 right into the left side of the hole!
        (26.0,  -6.0,  62.0, 22.0, -0.10, 10.05, 0.62),
        (78.0,   8.0,  66.0, 24.0,  0.12,  9.85, 0.64),
        (130.0, -7.0,  64.0, 23.0, -0.11, 10.12, 0.62),
        (182.0,  6.0,  58.0, 21.0,  0.09, 10.00, 0.60),
        # 5 continuous right-corridor slash seam plates
        (628.0, -10.0, 62.0, 22.0, -0.12,  9.85, 0.64),
        (704.0,  11.0, 68.0, 24.0,  0.14, 10.18, 0.64),
        (780.0,  -9.0, 66.0, 22.0, -0.11,  9.92, 0.60),
        (852.0,   9.0, 60.0, 20.0,  0.13, 10.22, 0.58),
        (918.0,  -6.0, 52.0, 18.0, -0.09, 10.05, 0.54),
    ]
    for xc, y_off, slen, swid, ajit, z0, thick in seam_specs:
        yc = cy + _SLASH_SLOPE * (xc - cx) + y_off
        poly = _angular_plate_poly(xc, yc, slen, swid, slash_angle + ajit, 4, rng)
        s_mag = float(rng.uniform(0.38, 0.88))
        s_axis = float(rng.uniform(-math.pi, math.pi))
        tilt_rx = math.cos(s_axis) * s_mag
        tilt_ry = math.sin(s_axis) * s_mag
        _add_shard(
            poly,
            z0=z0,
            thickness=thick,
            bevel_inset=0.065,
            bevel_depth=float(rng.uniform(0.08, 0.12)),
            tilt_rx=tilt_rx,
            tilt_ry=tilt_ry,
            tier="corridor",
        )

    fault_occ, fault_wall_hdr, fault_crest_hdr, fault_scatter_hdr = _prebake_fault_seam(rng)
    tear_occ, tear_wall_hdr, tear_crest_mask, tear_glint_hdr = _prebake_exact_ref_cracks()
    sdf_cavity, cavity_dark, ruby_underglow, break_rim_red, break_rim_spec = _prebake_cavity_and_underglow(cx, cy, r_bh)
    pane_du, pane_dv, pane_sheen, pane_dark, pane_zone = _prebake_inner_mirror_panes(sdf_cavity, rng)

    # Clip outer crack radiance cleanly outside the serrated aperture so no crack bleeds inside the dark void!
    glass_clip = cfg.smoothstep(-6.0, 0.0, sdf_cavity).astype(np.float32)
    fault_occ *= glass_clip
    tear_occ *= glass_clip
    tear_crest_mask *= glass_clip
    fault_wall_hdr *= glass_clip[..., None]
    fault_crest_hdr *= glass_clip[..., None]
    fault_scatter_hdr *= glass_clip[..., None]
    tear_wall_hdr *= glass_clip[..., None]
    tear_glint_hdr *= glass_clip[..., None]

    _, rest_alpha, _ = mesh3d.render_shards_3d(
        shards,
        transforms=None,
        obsidian_tint=OBSIDIAN_TINT,
        wall_crimson_hdr=WALL_CRIMSON_HDR,
        bevel_hot_hdr=BEVEL_HOT_HDR,
        front_subsurface=0.14,
        front_spec_scale=0.06,
    )
    shatter_mask = np.maximum(np.maximum(rest_alpha, fault_occ), tear_occ)

    return dict(
        shards=shards,
        anim_meta=anim_meta,
        shatter_mask=shatter_mask,
        cavity_dark=cavity_dark,
        break_rim_red=break_rim_red,
        break_rim_spec=break_rim_spec,
        fault_occ=fault_occ,
        fault_wall_hdr=fault_wall_hdr,
        fault_crest_hdr=fault_crest_hdr,
        fault_scatter_hdr=fault_scatter_hdr,
        tear_occ=tear_occ,
        tear_wall_hdr=tear_wall_hdr,
        tear_crest_mask=tear_crest_mask,
        tear_glint_hdr=tear_glint_hdr,
        ruby_underglow=ruby_underglow,
        pane_du=pane_du,
        pane_dv=pane_dv,
        pane_sheen=pane_sheen,
        pane_dark=pane_dark,
        pane_zone=pane_zone,
    )


def _compute_shard_transforms(anim_meta, t_sec):
    """REF-measured optical-flow motion curve with 3-axis 3D rotations."""
    dt = max(0.0, float(t_sec) - float(cfg.T_SNAP2_START))
    u_snap = 1.0 - math.exp(-22.0 * dt)
    u_suck = (min(dt, 1.15) / 0.95) ** 1.25

    jitter_env = cfg.smoothstep_f(13.20, 13.56, t_sec) * (1.0 - cfg.smoothstep_f(13.62, 13.70, t_sec))

    transforms = []
    for (
        ux, uy, tx, ty, slip,
        pull_snap, pull_suck,
        z_snap, z_suck,
        tilt_dir_x, tilt_dir_y, twist_dir, base_rz,
        jitter_freq, jitter_phase, jitter_amp,
    ) in anim_meta:
        pull = pull_snap * u_snap + pull_suck * u_suck
        dtx = (-ux + tx * slip * 0.40) * pull
        dty = (-uy + ty * slip * 0.40) * pull
        dtz = z_snap * u_snap + z_suck * u_suck

        tilt_t = 0.10 * u_snap + 0.24 * u_suck
        drx = tilt_dir_x * tilt_t
        dry = tilt_dir_y * tilt_t
        drz = base_rz + twist_dir * (0.025 * u_snap + 0.075 * u_suck)

        if jitter_env > 0.0:
            j_scale = jitter_amp * jitter_env
            dtx += j_scale * math.sin(t_sec * jitter_freq + jitter_phase)
            dty += j_scale * math.cos(t_sec * (jitter_freq * 1.19) + jitter_phase * 1.3)
            dtz += (0.75 * j_scale) * math.sin(t_sec * (jitter_freq * 0.87) + jitter_phase * 0.7)
            drx += (0.45 * j_scale) * math.sin(t_sec * (jitter_freq * 1.09) + jitter_phase * 2.1)
            dry += (0.45 * j_scale) * math.cos(t_sec * (jitter_freq * 0.93) + jitter_phase * 1.7)

        transforms.append((dtx, dty, dtz, drx, dry, drz))
    return transforms


def render_crater_layer(
    frame,
    t_sec,
    crater_atlas,
    sx,
    sy,
    moved,
    pinch_du=None,
    pinch_dv=None,
    dark_keep=1.0,
    ridge_surge=1.0,
):
    """Render pixel-verified REF center silhouette, locked v58 3D obsidian shards, and mirror-refracting inner cracks."""
    if t_sec < cfg.T_SNAP2_START:
        return frame

    frame = np.array(frame, copy=True)

    if pinch_du is not None:
        sx, sy, moved = sx + pinch_du, sy + pinch_dv, True

    dt = max(0.0, float(t_sec) - float(cfg.T_SNAP2_START))
    u_exp = 1.0 - math.exp(-5.4 * dt)

    pulse = float(cfg.impact_pulse(t_sec))
    breath = float(cfg.eval_tension_hold_curves(t_sec)["breath"])
    surge_ramp = float(cfg.smoothstep_f(12.562, 12.729, t_sec))
    hold_decay = 1.0 - 0.24 * float(cfg.smoothstep_f(12.729, 13.520, t_sec))
    afterglow = float(
        cfg.smoothstep_f(12.650, 12.850, t_sec) * (1.0 - cfg.smoothstep_f(13.44, 13.615, t_sec))
    )
    melt = 0.82 * float(cfg.smoothstep_f(13.630, 13.697, t_sec))

    # Layer 0: Inner shattered-mirror pane UV refraction & subtle planar tilt sheen
    pane_env = float(cfg.smoothstep_f(12.562, 12.665, t_sec)) * (1.0 - 0.85 * melt)
    if pane_env > 1e-3:
        p_du = cfg.sample_if_moved(crater_atlas["pane_du"], sx, sy, moved) * pane_env
        p_dv = cfg.sample_if_moved(crater_atlas["pane_dv"], sx, sy, moved) * pane_env
        p_sheen = cfg.sample_if_moved(crater_atlas["pane_sheen"], sx, sy, moved) * pane_env
        p_dark = cfg.sample_if_moved(crater_atlas["pane_dark"], sx, sy, moved) * pane_env
        p_zone = cfg.sample_if_moved(crater_atlas["pane_zone"], sx, sy, moved) * pane_env

        ref_x = np.clip(cfg.XX_GRID + p_du, 0.0, cfg.W - 1.0).astype(np.float32)
        ref_y = np.clip(cfg.YY_GRID + p_dv, 0.0, cfg.H - 1.0).astype(np.float32)
        refracted = cfg.sample_bilinear(frame, ref_x, ref_y)

        luma = 0.299 * refracted[..., 0] + 0.587 * refracted[..., 1] + 0.114 * refracted[..., 2]
        ring_protect = 1.0 - 0.72 * cfg.smoothstep(0.75, 1.15, luma)
        mirror_shaded = refracted * (1.0 - p_dark * ring_protect)[..., None] + SILVER_GLINT_RGB * (p_sheen * ring_protect)[..., None]
        frame = frame + (mirror_shaded - frame) * p_zone[..., None]

    # Layer 1: Crisp polygonal dark cavity + focused ruby underglow + dark carved glass trenches
    cavity_dark = cfg.sample_if_moved(crater_atlas["cavity_dark"], sx, sy, moved)
    break_rim_red = cfg.sample_if_moved(crater_atlas["break_rim_red"], sx, sy, moved)
    break_rim_spec = cfg.sample_if_moved(crater_atlas["break_rim_spec"], sx, sy, moved)
    underglow = cfg.sample_if_moved(crater_atlas["ruby_underglow"], sx, sy, moved)
    fault_occ = cfg.sample_if_moved(crater_atlas["fault_occ"], sx, sy, moved)
    fault_wall = cfg.sample_if_moved(crater_atlas["fault_wall_hdr"], sx, sy, moved)
    fault_crest = cfg.sample_if_moved(crater_atlas["fault_crest_hdr"], sx, sy, moved)
    fault_scatter = cfg.sample_if_moved(crater_atlas["fault_scatter_hdr"], sx, sy, moved)
    tear_occ = cfg.sample_if_moved(crater_atlas["tear_occ"], sx, sy, moved)
    tear_wall = cfg.sample_if_moved(crater_atlas["tear_wall_hdr"], sx, sy, moved)
    tear_crest_mask = cfg.sample_if_moved(crater_atlas["tear_crest_mask"], sx, sy, moved)
    tear_glint = cfg.sample_if_moved(crater_atlas["tear_glint_hdr"], sx, sy, moved)

    radius = np.hypot(sx - cfg.CX, sy - cfg.CY) / cfg.R_BH
    tear_reach = 0.55 + 1.45 * u_exp
    tear_mask = cfg.smoothstep(tear_reach + 0.22, tear_reach - 0.14, radius)

    cav_occ = np.clip(cavity_dark * float(dark_keep) * (1.0 - 0.80 * melt), 0.0, 0.92)
    trench_occ = np.clip(np.maximum(fault_occ * 0.65, tear_occ * tear_mask) * float(dark_keep) * (1.0 - 0.55 * melt), 0.0, 1.0)
    total_dark = np.maximum(cav_occ, trench_occ)

    base = frame * (1.0 - total_dark[..., None]) + OBSIDIAN_RGB * total_dark[..., None]

    ruby_floor = underglow * (0.42 + 0.22 * surge_ramp + 0.10 * pulse) * hold_decay * (1.0 - 0.35 * melt)
    base = base + ruby_floor[..., None] * RUBY_UNDERGLOW_RGB

    seam_gain = (0.42 + 0.16 * surge_ramp + 0.12 * pulse + 0.06 * afterglow) * hold_decay * (1.0 - 0.45 * melt)
    crest_gain = (0.42 + 0.14 * surge_ramp + 0.08 * pulse) * float(ridge_surge) * hold_decay * (1.0 - 0.65 * melt)
    base = (
        base
        + fault_wall * seam_gain
        + fault_scatter * (seam_gain * 0.55)
        + fault_crest * crest_gain
    )

    # Layer 2: Locked v58 upper + REF-traced lower 3D beveled obsidian glass shards
    # Temporal dark-red -> hot-white bevel ignition over ~8-10 frames (12.562s -> 12.725s), then settling to rich rose-crimson!
    transforms = _compute_shard_transforms(crater_atlas["anim_meta"], t_sec)
    light_dir = (
        0.26 + 0.10 * u_exp,
        -0.34 + 0.06 * u_exp,
        -0.90,
    )

    ignite_rise = float(cfg.smoothstep_f(12.562, 12.725, t_sec))
    ignite_cool = float(cfg.smoothstep_f(12.795, 13.090, t_sec))
    bevel_hot_t = ignite_rise * (1.0 - 0.48 * ignite_cool)
    shimmer_wave = 0.06 * math.sin(t_sec * 28.0) * ignite_rise
    hot_mix = float(np.clip(bevel_hot_t + shimmer_wave, 0.0, 1.0))

    dyn_wall_hdr = (
        2.45 + 1.55 * hot_mix,
        0.028 + 0.095 * (hot_mix ** 1.4),
        0.042 + 0.125 * (hot_mix ** 1.4),
    )
    dyn_bevel_hdr = (
        1.85 + 2.95 * hot_mix,
        0.05 + 3.55 * (hot_mix ** 1.35),
        0.07 + 3.80 * (hot_mix ** 1.35),
    )

    wall_gain = (0.94 + 0.30 * surge_ramp + 0.20 * pulse + 0.10 * (breath - 1.0)) * hold_decay * (1.0 - 0.35 * melt)
    bevel_gain = (0.72 + 0.46 * hot_mix + 0.16 * pulse) * float(ridge_surge) * hold_decay * (1.0 - 0.55 * melt)
    spec_gain = (0.78 + 0.42 * hot_mix + 0.16 * afterglow) * hold_decay * (1.0 - 0.45 * melt)

    rgb_3d, alpha_3d, _ = mesh3d.render_shards_3d(
        crater_atlas["shards"],
        transforms=transforms,
        light_dir=light_dir,
        core_light_pos=(0.0, 0.0, 12.8),
        obsidian_tint=OBSIDIAN_TINT,
        wall_crimson_hdr=dyn_wall_hdr,
        bevel_hot_hdr=dyn_bevel_hdr,
        wall_gain=wall_gain,
        bevel_gain=bevel_gain,
        spec_gain=spec_gain,
        width=cfg.W,
        height=cfg.H,
        edge_softness=0.0,
        front_subsurface=0.14,
        front_spec_scale=0.06,
    )

    hot_r = np.maximum(rgb_3d[..., 0] - 0.50, 0.0)
    bloom_tight = cfg.gaussian_blur(hot_r, 2.6)
    bloom_wide = cfg.gaussian_blur(hot_r, 7.5)
    shard_halo = np.maximum(0.0, cfg.gaussian_blur(alpha_3d, 2.8) - alpha_3d) * 0.55
    obsidian_protect = 1.0 - 0.94 * alpha_3d * cfg.smoothstep(0.45, 0.08, rgb_3d[..., 0])
    shimmer = 1.0 + 0.05 * math.sin(t_sec * 38.0) * (0.35 + 0.65 * afterglow)
    bloom_scalar = (
        (0.22 * bloom_tight + 0.07 * bloom_wide) * obsidian_protect
        + shard_halo * (0.65 + 0.25 * surge_ramp) * hold_decay
    ) * shimmer * (1.0 - 0.45 * melt)
    bloom_3d = bloom_scalar[..., None] * BLOOD_LINEAR_RGB

    if moved:
        rgb_3d = cfg.sample_if_moved(rgb_3d, sx, sy, True)
        alpha_3d = cfg.sample_if_moved(alpha_3d, sx, sy, True)
        bloom_3d = cfg.sample_if_moved(bloom_3d, sx, sy, True)

    if melt > 0.0:
        rgb_3d = rgb_3d + (MELT_CRIMSON_RGB * alpha_3d[..., None] - rgb_3d) * melt

    occ_3d = np.clip(alpha_3d * float(dark_keep), 0.0, 1.0)
    result = base * (1.0 - occ_3d[..., None]) + rgb_3d + bloom_3d

    # Layer 4: Unified extended silhouette outline + v60 dark-trench crack lips with synchronized dark-red -> white -> crimson shift!
    dyn_rim_core_rgb = np.array(
        [1.10 + 0.55 * hot_mix, 0.032 + 0.095 * (hot_mix ** 1.4), 0.048 + 0.125 * (hot_mix ** 1.4)],
        dtype=np.float32,
    )
    dyn_rim_spec_rgb = np.array(
        [1.45 + 3.05 * hot_mix, 0.045 + 3.35 * (hot_mix ** 1.35), 0.065 + 3.60 * (hot_mix ** 1.35)],
        dtype=np.float32,
    )

    rim_fg_gain = (0.76 + 0.34 * hot_mix + 0.16 * pulse + 0.08 * afterglow) * hold_decay * (1.0 - 0.45 * melt)
    rim_spec_gain = (0.45 + 0.65 * hot_mix + 0.14 * pulse) * float(ridge_surge) * hold_decay * (1.0 - 0.60 * melt)
    tear_gain = (0.92 + 0.28 * surge_ramp + 0.18 * pulse + 0.10 * afterglow) * hold_decay * (1.0 - 0.45 * melt)
    tear_crest_gain = (0.48 + 0.62 * hot_mix + 0.14 * pulse) * float(ridge_surge) * hold_decay * (1.0 - 0.65 * melt)
    glint_gain = (0.78 + 0.28 * surge_ramp) * hold_decay * (1.0 - 0.70 * melt)
    result = (
        result
        + (break_rim_red * rim_fg_gain)[..., None] * dyn_rim_core_rgb
        + (break_rim_spec * rim_spec_gain)[..., None] * dyn_rim_spec_rgb
        + tear_wall * (tear_mask * tear_gain)[..., None]
        + (tear_crest_mask * tear_mask * tear_crest_gain)[..., None] * dyn_rim_spec_rgb
        + tear_glint * (tear_mask * glint_gain)[..., None]
    )

    red = result[..., 0]
    shoulder = 2.35 + 0.28 * pulse + 0.85 * cfg.smoothstep(2.70, 4.2, red) + 1.40 * melt
    limit = np.minimum(1.0, shoulder / (red + 1e-5))
    crater_zone = cfg.smoothstep(1.15, 0.72, radius) * (1.0 - 0.85 * melt)
    return result * (1.0 + (limit - 1.0) * crater_zone)[..., None]

