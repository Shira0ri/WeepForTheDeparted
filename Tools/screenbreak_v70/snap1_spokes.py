"""Phase 1 crystalline fracture baker: 3-tier angular cracks + per-cell Voronoi glass refraction."""

import math
import numpy as np
from . import config as cfg

_SLASH_ANGLE = math.radians(-11.5)
_CUT_DX = math.cos(_SLASH_ANGLE)
_CUT_DY = math.sin(_SLASH_ANGLE)
_CUT_NX = -_CUT_DY
_CUT_NY = _CUT_DX


def _border_feather(margin=14.0):
    """Smoothly attenuate masks near the 960x540 art edge to prevent border clipping lines."""
    fx = cfg.smoothstep(0.0, margin, cfg.XX_GRID) * cfg.smoothstep(cfg.W, cfg.W - margin, cfg.XX_GRID)
    fy = cfg.smoothstep(0.0, margin, cfg.YY_GRID) * cfg.smoothstep(cfg.H, cfg.H - margin, cfg.YY_GRID)
    return (fx * fy).astype(np.float32)


def _build_angular_polyline(x0, y0, angle, length, n_segs, kink_amp, rng):
    """Build a sharp, brittle polygonal crack with angular kinks (zero organic curves)."""
    pts = [(float(x0), float(y0))]
    cx, cy = float(x0), float(y0)
    cur_ang = float(angle)
    step = float(length) / max(n_segs, 1)
    for k in range(n_segs):
        seg_len = step * float(rng.uniform(0.75, 1.25))
        if k > 0:
            cur_ang += float(rng.uniform(-kink_amp, kink_amp))
        cx += math.cos(cur_ang) * seg_len
        cy += math.sin(cur_ang) * seg_len
        pts.append((cx, cy))
    return pts


def _generate_crystalline_graph(seed=119):
    """Generate 3-tier crystalline fracture polylines centered on (CX, CY) along -11.5 deg."""
    rng = np.random.default_rng(seed)
    cx, cy = float(cfg.CX), float(cfg.CY)
    cracks = []

    # Tier 1: Primary razor rift along the -11.5 deg diagonal cut (left & right wings from epicenter).
    for sign in (-1.0, 1.0):
        base_ang = _SLASH_ANGLE if sign > 0 else _SLASH_ANGLE + math.pi
        wing_len = 640.0 if sign > 0 else 380.0
        pts = _build_angular_polyline(cx, cy, base_ang, wing_len, 8, 0.085, rng)
        cracks.append((1, pts, 1.75, 2.8, 1.0, 1.0 if sign > 0 else -1.0))

    # Tier 2: 14 sharp angular secondary fractures radiating from along the primary diagonal rift.
    secondary_specs = (
        (-135.0, -142.0, 290.0, 6), (-85.0, -112.0, 265.0, 6), (-38.0, -78.0, 245.0, 5),
        (18.0, -48.0, 255.0, 5), (72.0, -24.0, 310.0, 6), (125.0, 8.0, 295.0, 6),
        (-148.0, 152.0, 305.0, 6), (-92.0, 126.0, 270.0, 6), (-42.0, 96.0, 245.0, 5),
        (12.0, 68.0, 255.0, 5), (68.0, 42.0, 290.0, 6), (128.0, 22.0, 310.0, 6),
        (-12.0, -162.0, 260.0, 5), (14.0, 168.0, 265.0, 5),
    )
    secondary_pts = []
    for along, ang_deg, length, n_segs in secondary_specs:
        ox = cx + _CUT_DX * along + float(rng.uniform(-6.0, 6.0))
        oy = cy + _CUT_DY * along + float(rng.uniform(-6.0, 6.0))
        ang = math.radians(ang_deg + float(rng.uniform(-5.5, 5.5)))
        pts = _build_angular_polyline(ox, oy, ang, length, n_segs, 0.24, rng)
        side = 1.0 if rng.random() > 0.5 else -1.0
        cracks.append((2, pts, 1.15, 1.9, 0.72, side))
        secondary_pts.append((pts, ang))

    # Tier 3: 24 faint sub-pixel hairline micro-fractures branching off Tier 2 stress elbows.
    for pts, parent_ang in secondary_pts:
        for branch_idx in (1, 2):
            if branch_idx >= len(pts) - 1:
                continue
            bx, by = pts[branch_idx]
            fork_sign = 1.0 if ((branch_idx + int(bx)) % 2 == 0) else -1.0
            fork_ang = parent_ang + fork_sign * float(rng.uniform(0.38, 0.92))
            fork_len = float(rng.uniform(52.0, 128.0))
            m_pts = _build_angular_polyline(bx, by, fork_ang, fork_len, 3, 0.28, rng)
            cracks.append((3, m_pts, 0.58, 0.95, 0.34, fork_sign))

    return cracks


def _rasterize_crack_tier(pts, root_hw, rim_w, intensity, lit_side, tier, body, rim, arrival, stress_core, rng):
    """Rasterize a razor-sharp polygonal crack with aggressive tip tapering and crisp angular edges."""
    arr = np.asarray(pts, dtype=np.float32)
    diffs = np.diff(arr, axis=0)
    lengths = np.maximum(np.hypot(diffs[:, 0], diffs[:, 1]), 1e-4)
    total_len = float(lengths.sum())
    dist_acc = 0.0
    base_delay = -0.18 if tier == 1 else (float(rng.uniform(0.05, 0.22)) if tier == 2 else float(rng.uniform(0.32, 0.56)))
    tip_delay = 0.28 if tier == 1 else (float(rng.uniform(0.55, 0.82)) if tier == 2 else float(rng.uniform(0.74, 0.98)))
    pad = int(math.ceil(root_hw + rim_w + 5.0))

    for a, b, seg_len in zip(arr, arr[1:], lengths):
        x0 = max(0, int(math.floor(min(a[0], b[0]))) - pad)
        x1 = min(cfg.W, int(math.ceil(max(a[0], b[0]))) + pad + 1)
        y0 = max(0, int(math.floor(min(a[1], b[1]))) - pad)
        y1 = min(cfg.H, int(math.ceil(max(a[1], b[1]))) + pad + 1)
        if x1 <= x0 or y1 <= y0:
            dist_acc += float(seg_len)
            continue

        box = (slice(y0, y1), slice(x0, x1))
        dx = cfg.XX_GRID[box] - a[0]
        dy = cfg.YY_GRID[box] - a[1]
        tx = (b[0] - a[0]) / seg_len
        ty = (b[1] - a[1]) / seg_len
        u = (dx * tx + dy * ty) / seg_len
        valid = (u >= -0.01) & (u <= 1.01)
        t = np.clip(u, 0.0, 1.0)
        s = (dist_acc + t * seg_len) / total_len
        v = dy * tx - dx * ty
        abs_v = np.abs(v)

        # Aggressive tip taper: razor points that vanish completely at tips.
        taper = np.clip(np.maximum(1.0 - s, 0.0) ** (1.15 if tier == 1 else 1.45), 0.0, 1.0)
        hw = root_hw * (0.18 + 0.82 * taper) * (1.0 - cfg.smoothstep(0.92, 1.0, s))
        cut = cfg.smoothstep(hw + 0.45, np.maximum(0.05, hw - 0.35), abs_v) * valid * cfg.smoothstep(1.0, 0.90, s)

        d = v * lit_side
        rw = rim_w * (0.20 + 0.80 * taper)
        pos_lip = (
            cfg.smoothstep(hw - 0.20, hw + 0.35, d)
            * cfg.smoothstep(hw + rw + 0.45, hw + 0.25, d)
            * valid
        )
        neg_lip = (
            cfg.smoothstep(hw - 0.20, hw + 0.28, -d)
            * cfg.smoothstep(hw + rw * 0.42 + 0.35, hw + 0.18, -d)
            * valid
        )
        rim_val = (pos_lip + 0.30 * neg_lip) * intensity * (0.30 + 0.70 * taper)

        onset = base_delay + (tip_delay - base_delay) * s
        foot = np.maximum(cut, rim_val)
        prev = np.maximum(body[box], rim[box])
        arrival[box] = np.where(foot > prev, onset, arrival[box])
        np.maximum(body[box], cut, out=body[box])
        np.maximum(rim[box], rim_val, out=rim[box])

        if tier <= 2:
            claw_gate = cfg.smoothstep(0.42, 0.18, s)
            np.maximum(stress_core[box], cut * claw_gate, out=stress_core[box])

        dist_acc += float(seg_len)


def _prebake_phase1_voronoi_panes(seed=119):
    """Partition the fractured central zone into irregular Voronoi glass cells with per-cell UV offsets and flat facet glints."""
    rng = np.random.default_rng(seed + 71)
    cx, cy = float(cfg.CX), float(cfg.CY)
    seeds_x, seeds_y = [], []

    # Ring of tight central cells + mid-ring cells + outer ring cells.
    for ring_r, count, jit in ((58.0, 8, 16.0), (145.0, 12, 28.0), (265.0, 14, 42.0)):
        for i in range(count):
            ang = (math.tau * i / count) + float(rng.uniform(-0.18, 0.18))
            rr = ring_r + float(rng.uniform(-jit, jit))
            seeds_x.append(cx + math.cos(ang) * rr * 1.18)
            seeds_y.append(cy + math.sin(ang) * rr * 0.92)

    sx = np.asarray(seeds_x, dtype=np.float32)
    sy = np.asarray(seeds_y, dtype=np.float32)
    n_cells = len(sx)

    # Slight angular domain warp for crisp polygonal facets (not smooth round Voronoi blobs).
    dx_c = cfg.XX_GRID - cx
    dy_c = cfg.YY_GRID - cy
    s_perp = dx_c * _CUT_NX + dy_c * _CUT_NY
    side_sign = np.where(s_perp >= 0.0, 1.0, -1.0).astype(np.float32)

    best_d2 = np.full((cfg.H, cfg.W), 1e12, dtype=np.float32)
    cell_id = np.zeros((cfg.H, cfg.W), dtype=np.int32)
    for idx in range(n_cells):
        # Keep Voronoi cells cleanly split across the primary diagonal cut.
        seed_side = 1.0 if ((sx[idx] - cx) * _CUT_NX + (sy[idx] - cy) * _CUT_NY) >= 0.0 else -1.0
        d2 = (cfg.XX_GRID - sx[idx]) ** 2 + (cfg.YY_GRID - sy[idx]) ** 2
        d2 = np.where(side_sign == seed_side, d2, d2 + 1.0e8)
        closer = d2 < best_d2
        best_d2 = np.where(closer, d2, best_d2)
        cell_id = np.where(closer, idx, cell_id)

    pane_du = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    pane_dv = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    facet_glint = np.zeros((cfg.H, cfg.W), dtype=np.float32)

    zone = (1.0 - cfg.smoothstep(0.65, 1.65, cfg.R_NORM_GRID)) * _border_feather(18.0)

    for idx in range(n_cells):
        mask = cell_id == idx
        if not np.any(mask):
            continue
        xs = cfg.XX_GRID[mask]
        ys = cfg.YY_GRID[mask]
        mx = float(xs.mean())
        my = float(ys.mean())
        tx = float(rng.uniform(-16.0, 16.0))
        ty = float(rng.uniform(-12.0, 12.0))
        rot = math.radians(float(rng.uniform(-3.2, 3.2)))
        cr, sr = math.cos(rot), math.sin(rot)
        rx = xs - mx
        ry = ys - my
        pane_du[mask] = np.clip(tx + (cr - 1.0) * rx - sr * ry, -28.0, 28.0)
        pane_dv[mask] = np.clip(ty + sr * rx + (cr - 1.0) * ry, -28.0, 28.0)

        # ~32% of cells catch crisp flat-shaded specular glints; adjacent cells stay dark.
        if rng.random() < 0.34:
            ang = math.radians(float(rng.uniform(-145.0, -25.0)))
            span = max(float(np.hypot(np.std(xs), np.std(ys))) * 2.2, 36.0)
            grad = np.clip((rx * math.cos(ang) + ry * math.sin(ang)) / span, -1.0, 1.0)
            facet_glint[mask] = (0.38 + 0.58 * cfg.smoothstep(-0.35, 0.85, grad)).astype(np.float32)
        else:
            facet_glint[mask] = float(rng.uniform(0.0, 0.08))

    pane_du *= zone
    pane_dv *= zone
    facet_glint *= zone
    return pane_du, pane_dv, facet_glint


def prebake_snap1_spokes(seed=119):
    rng = np.random.default_rng(seed)
    body = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    rim = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    stress_core = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    arrival = np.full((cfg.H, cfg.W), 1.5, dtype=np.float32)

    cracks = _generate_crystalline_graph(seed)
    for tier, pts, root_hw, rim_w, intensity, lit_side in cracks:
        _rasterize_crack_tier(pts, root_hw, rim_w, intensity, lit_side, tier, body, rim, arrival, stress_core, rng)

    feather = _border_feather(14.0)
    body *= feather
    rim *= feather
    stress_core *= feather

    # Radial energy attenuation: blazing at epicenter, attenuating cleanly toward screen edges.
    radial_energy = (1.0 - 0.72 * cfg.smoothstep(0.28, 1.55, cfg.R_NORM_GRID)).astype(np.float32)
    obsidian_protect = 1.0 - 0.90 * body
    tight_aura = cfg.gaussian_blur(rim, 1.8) * 0.45 * obsidian_protect
    rim_emit = np.clip((rim * (1.0 - 0.82 * body) * 2.25 + tight_aura) * radial_energy, 0.0, 3.0).astype(np.float32)

    support = np.maximum(body, rim)
    near = cfg.gaussian_blur(support, 4.0)
    field = cfg.gaussian_blur(support * arrival, 4.0) / np.maximum(near, 1e-4)
    arrival = np.where(support > 0.01, arrival, np.where(near > 0.004, field, 1.5))

    pane_du, pane_dv, facet_glint = _prebake_phase1_voronoi_panes(seed)

    return dict(
        body=body,
        facet_glint=facet_glint,
        pane_du=pane_du,
        pane_dv=pane_dv,
        rim_emit=rim_emit,
        arrival=arrival,
        stress_core=stress_core,
        cracks=cracks,
    )
