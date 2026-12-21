from __future__ import annotations

import math
from typing import Optional

import numpy as np
from PIL import Image

from .config import (
    CX,
    CY,
    DX_GRID,
    DY_GRID,
    H,
    HORIZON_SILVER,
    R_BH,
    R_NORM_GRID,
    SLAB_CHARCOAL_HI,
    SLAB_CHARCOAL_LO,
    SLAB_UPPER_Y_FRAC,
    T_COLLAPSE_START,
    T_END,
    T_P4_CRACK_START,
    T_P4_TILT_END,
    T_P4_TILT_START,
    T_SNAP2_START,
    TRENCH_BLACK,
    W,
    XX_GRID,
    YY_GRID,
    alpha_over,
    arterial_crimson_glow,
    clampf,
    eval_tension_hold_curves,
    gaussian_blur,
    sample_bilinear,
    sample_if_moved,
    screen_add,
    smoothstep,
    smoothstep_f,
)

def _linear_noise_2d(h: int, w: int, cell_px: float, seed: int) -> np.ndarray:
    """Piecewise-bilinear noise in [-1, 1] for sharp crystalline fracture kinks."""
    rng = np.random.default_rng(seed)
    gh = max(3, int(round(h / max(cell_px, 4.0))) + 2)
    gw = max(3, int(round(w / max(cell_px, 4.0))) + 2)
    grid = rng.uniform(0.0, 255.0, size=(gh, gw)).astype(np.uint8)
    im = Image.fromarray(grid, mode="L").resize((w, h), Image.Resampling.BILINEAR)
    return (np.asarray(im, dtype=np.float32) / 127.5 - 1.0).astype(np.float32)

def _build_jagged_warp(seed: int) -> tuple[np.ndarray, np.ndarray]:
    """Angular multi-octave coordinate warp so glass plate boundaries look sharply fractured."""
    nx_lo = _linear_noise_2d(H, W, 115.0, seed + 11)
    ny_lo = _linear_noise_2d(H, W, 115.0, seed + 17)
    nx_mid = _linear_noise_2d(H, W, 42.0, seed + 23)
    ny_mid = _linear_noise_2d(H, W, 42.0, seed + 29)
    nx_hi = _linear_noise_2d(H, W, 15.0, seed + 37)
    ny_hi = _linear_noise_2d(H, W, 15.0, seed + 43)

    wx = XX_GRID + nx_lo*12 + nx_mid*2.5 + nx_hi*.55
    wy = YY_GRID + ny_lo*12 + ny_mid*2.5 + ny_hi*.55
    return wx.astype(np.float32), wy.astype(np.float32)

def prebake_outer_slabs(seed: int = 108) -> dict[str, object]:
    """Twenty angular impact cracks. Slab IDs and line masks share one polar field."""
    rng = np.random.default_rng(seed)
    # Densify rays in the right-hand corridor, where the frame extends furthest.
    degrees = [-173, -155, -136, -113, -88, -67, -37, -21, -11.5, -3,
               7, 16, 26, 41, 70, 94, 117, 139, 153, 167.2]
    ray_angles = [math.radians(a + (0 if i in (8, 19) else rng.uniform(-2, 2)))
                  for i, a in enumerate(degrees)]
    n = len(degrees)
    wx, wy = _build_jagged_warp(seed)
    x, y = wx - CX, wy - CY
    radius = np.hypot(x, y)
    angle = np.arctan2(y, x)
    polar = np.asarray(ray_angles, np.float32)
    sector = (np.searchsorted(polar, angle) - 1) % n
    left, right = polar[sector], polar[(sector + 1) % n]
    dl, dr = (angle - left) % math.tau, (right - angle) % math.tau
    cell_edge_dist = radius * np.sin(np.minimum(dl, dr))
    # Sparse chords cross the rays at uneven radii. These are also physical
    # boundaries of the refracting panes, not extra strokes on top of the UVs.
    branch_dist = np.full_like(radius, 1e5)
    id1 = sector.copy()
    n_cells = n
    for idx, r0, r1 in [(0,325,371), (1,363,318), (5,304,370), (6,365,330),
                        (7,443,494), (9,429,487), (11,506,457), (12,466,399),
                        (17,362,307), (18,304,349), (19,365,330)]:
        a, b = polar[idx], polar[(idx + 1) % n]
        x0, y0 = math.cos(a)*r0, math.sin(a)*r0
        vx, vy = math.cos(b)*r1 - x0, math.sin(b)*r1 - y0
        zone = sector == idx
        distance = ((x[zone]-x0)*vy - (y[zone]-y0)*vx) / math.hypot(vx, vy)
        branch_dist[zone] = np.minimum(branch_dist[zone], np.abs(distance))
        id1[zone] = np.where(distance > 0, n_cells, id1[zone])
        n_cells += 1
    # A long off-axis fragment cuts across the lower fan. Use its signed
    # edge distance for BOTH the pane ID and trench so UVs end on the lip.
    wedge = np.full_like(radius,-1e5)
    points = [(686,333),(914,313),(1002,283),(1002,469),(810,391)]
    for a,b in zip(points,points[1:]+points[:1]):
        vx,vy = b[0]-a[0],b[1]-a[1]
        wedge = np.maximum(wedge,((wx-a[0])*vy-(wy-a[1])*vx)/math.hypot(vx,vy))
    # Outer chord children of sectors 11 and 9, then the crossing shard.
    mirror_ids = (n + 6, n + 5, n_cells)
    id1[wedge<0] = n_cells
    n_cells += 1
    cell_edge_dist = np.where(wedge<0,-wedge,np.minimum(wedge,cell_edge_dist))
    branch_dist[wedge<0] = 1e5
    edge_dist = np.minimum(cell_edge_dist, branch_dist)
    outer_plate_mask = smoothstep(0.68, .92, R_NORM_GRID)
    cell_id = np.where(R_NORM_GRID >= 0.68, id1, -1).astype(np.int32)

    # Per-slab optical tilt, UV stair-stepping, planar gradient, pop delay & crater bounce
    slab_du = np.zeros((H, W), dtype=np.float32)
    slab_dv = np.zeros((H, W), dtype=np.float32)
    slab_is_silver = np.zeros((H, W), dtype=np.float32)
    slab_tilt_nx = np.zeros((H, W), dtype=np.float32)
    slab_tilt_ny = np.zeros((H, W), dtype=np.float32)
    slab_grad = np.zeros((H, W), dtype=np.float32)
    slab_pop_delay = np.zeros((H, W), dtype=np.float32)
    slab_red_catch = np.zeros((H, W), dtype=np.float32)
    slab_tier_map = np.zeros((H, W), dtype=np.float32)

    for idx in range(n_cells):
        mask = cell_id == idx
        if not np.any(mask):
            continue
        xs = XX_GRID[mask]
        ys = YY_GRID[mask]
        cx_c = float(np.mean(xs))
        cy_c = float(np.mean(ys))
        span = max(float(np.hypot(np.std(xs), np.std(ys))) * 2.1, 75.0)
        tier = -1 if cy_c < H * SLAB_UPPER_Y_FRAC else (2 if idx in (17, 26, 27, n_cells-1) else idx % 2)
        sgn_y = 1.0 if idx % 2 else -1.0

        # Real per-slab UV offset (+/-12..34px) + slight rotation (+/-2.2..5.5 deg) to stair-step horizon
        if tier >= 0:
            tx = float(rng.uniform(12.0, 28.0)) * (1.0 if (idx % 2 == 0) else -1.0)
            ty = float(rng.uniform(12.0, 25.0)) * sgn_y
            rot_deg = float(rng.uniform(2.5, 5.2)) * sgn_y
        else:
            # Upper-sky plates shift subtly and never pull bright lower horizon up into the sky
            tx = float(rng.uniform(-16.0, 16.0))
            ty = float(rng.uniform(-16.0, 4.0))
            rot_deg = float(rng.uniform(-3.6, 3.6))

        if idx in mirror_ids:
            ty,rot_deg = ((9.,3.7),(-13.,-3.6),(-11.,-4.8))[mirror_ids.index(idx)]
        elif tier>=0:
            ty = sgn_y*(6+.40*(ty*sgn_y-12))
        rot = math.radians(rot_deg)
        cr, sr = math.cos(rot), math.sin(rot)
        rx = xs - cx_c
        ry = ys - cy_c
        slab_du[mask] = (tx + (cr - 1.0) * rx - sr * ry).astype(np.float32)
        slab_dv[mask] = (ty + sr * rx + (cr - 1.0) * ry).astype(np.float32)

        # Planar surface normal & directional sheen gradient across each plate
        tilt_ang = math.radians(float(rng.uniform(-180.0, 180.0)))
        if tier == 2:
            # Bias frosted-silver plates toward bright upper-left/horizon light for crisp bevel glare
            tilt_ang = math.radians(float(rng.uniform(-75.0, -15.0)))
        elif tier == 1:
            tilt_ang = math.radians(float(rng.uniform(-125.0, 25.0)))
        elif tier == -1:
            tilt_ang = math.radians(float(rng.uniform(-150.0, -30.0)))

        tnx = math.cos(tilt_ang)
        tny = math.sin(tilt_ang)
        slab_tilt_nx[mask] = tnx
        slab_tilt_ny[mask] = tny

        proj = ((rx * tnx + ry * tny) / span).astype(np.float32)
        slab_grad[mask] = np.clip(proj, -1.0, 1.0)

        slab_is_silver[mask] = 1.0 if tier == 2 else 0.0
        slab_tier_map[mask] = float(tier)

        # Staggered ease-out pop delay biased slightly by radial distance from crater
        r_cell = math.hypot(cx_c - CX, cy_c - CY) / float(R_BH)
        delay = clampf((r_cell - 1.05) * 0.22 + float(rng.uniform(0.0, 0.16)), 0.0, 0.45)
        slab_pop_delay[mask] = delay

        # Crater-facing crimson bounce factor
        to_cx = CX - cx_c
        to_cy = CY - cy_c
        to_len = math.hypot(to_cx, to_cy) + 1e-6
        facing = max(0.0, (tnx * to_cx + tny * to_cy) / to_len) * 0.65 + 0.35
        r_px = np.hypot(xs - CX, ys - CY) / float(R_BH)
        dist_falloff = np.clip(1.0 - (r_px - 0.96) / 0.95, 0.0, 1.0) ** 1.45
        tier_boost = 0.85 if tier <= 0 else (0.55 if tier == 1 else 0.28)
        slab_red_catch[mask] = np.clip(dist_falloff * facing * tier_boost, 0.0, 1.0)

    slab_du *= outer_plate_mask
    slab_dv *= outer_plate_mask

    # Crisp dark-obsidian trenches first (3px near R_BH tapering to 1.5px at corners)
    r_taper = np.clip((R_NORM_GRID - 0.95) / 1.45, 0.0, 1.0)
    primary_half_w = (3.85 * (1.0 - r_taper) + .80 * r_taper).astype(np.float32)
    branch_half_w = (1.35 * (1.0 - r_taper) + 0.85 * r_taper).astype(np.float32)

    primary_half_w = np.where(np.abs(wedge)<7,3.15,primary_half_w)
    primary_core = (1.0 - smoothstep(primary_half_w * 0.55, primary_half_w, cell_edge_dist))
    branch_core = (1.0 - smoothstep(branch_half_w * 0.50, branch_half_w, branch_dist)) * 0.88
    trench_alpha = np.clip(np.maximum(primary_core, branch_core) * outer_plate_mask, 0.0, 1.0)

    trench_dark_rgba = np.zeros((H, W, 4), dtype=np.float32)
    trench_dark_rgba[:, :, :3] = TRENCH_BLACK[None, None, :]
    trench_dark_rgba[:, :, 3] = trench_alpha

    # Directional bevel gradients along cracks: crimson rim on crater-facing lip, silver glint on opposite lip
    gy_e, gx_e = np.gradient(edge_dist)
    g_mag = np.hypot(gx_e, gy_e) + 1e-6
    inv_r = 1.0 / (np.hypot(DX_GRID, DY_GRID) + 1e-6)
    rad_dot = (gx_e * DX_GRID + gy_e * DY_GRID) * (inv_r / g_mag)

    crater_lip = smoothstep(-0.15, 0.65, rad_dot)
    outer_lip = smoothstep(-0.15, 0.65, -rad_dot)

    # Tight 1-2px arterial crimson beveled lip highlight (strong within 1.55 R_BH, subtle razor hairline beyond)
    lip_band = (
        smoothstep(primary_half_w * 0.45, primary_half_w * 0.95, edge_dist)
        * (1.0 - smoothstep(primary_half_w * 0.95, primary_half_w + 2.3, edge_dist))
    )
    near_crater = 1.0 - smoothstep(1.02, 1.62, R_NORM_GRID)
    far_hairline = (1.0 - smoothstep(1.50, 2.55, R_NORM_GRID)) * 0.24
    crimson_lip_i = (
        lip_band
        * (0.28 + 0.72 * crater_lip)
        * (near_crater * .93 + far_hairline * .86)
        * outer_plate_mask
    )
    # Soft subtle crimson rim bleed strictly within 1.5 R_BH
    inner_bleed = (
        gaussian_blur(
            (1.0 - smoothstep(primary_half_w * 0.6, primary_half_w + 2.4, cell_edge_dist))
            * near_crater
            * outer_plate_mask,
            1.8,
        )
        * 0.14
    )
    crimson_lip_i = np.maximum(crimson_lip_i,.52*smoothstep(1.7,.42,np.abs(wedge-3.4)))
    crimson_lip_i *= 1-.86*smoothstep(-10,-4,wedge)*smoothstep(0,-2,wedge)
    trench_crimson_rgb = arterial_crimson_glow(np.clip(crimson_lip_i + inner_bleed, 0.0, 1.65))

    # Crisp 1px silver edge glint on bright tilted slab bevels (and subtle steel glint on upper-sky edges)
    glint_band = (
        smoothstep(primary_half_w * 0.65, primary_half_w + 0.35, cell_edge_dist)
        * (1.0 - smoothstep(primary_half_w + 0.35, primary_half_w + 1.85, cell_edge_dist))
    )
    lower_y_gate = smoothstep(0.42 * H, 0.52 * H, YY_GRID)
    slab_glint_wt = np.where(
        slab_tier_map >= 1.5,
        1.0,
        np.where(slab_tier_map >= 0.5, 0.58, np.where(slab_tier_map < 0.0, 0.22, 0.14)),
    ).astype(np.float32)
    silver_edge_glint = np.clip(
        glint_band
        * (.07 + .56 * outer_lip)*(wedge>0)
        * slab_glint_wt
        * (0.28 + 0.72 * lower_y_gate)
        * outer_plate_mask,
        0.0,
        1.0,
    ).astype(np.float32)

    # Phase 5B/6 implosion crack surge mask along primary radial fracture lines
    surge_core = (1.0 - smoothstep(0.8, primary_half_w + 3.2, cell_edge_dist)) * outer_plate_mask
    surge_soft = gaussian_blur(surge_core, 3.2)
    radial_surge_mask = np.clip(
        (surge_core * 0.85 + surge_soft * 0.55) * (1.28 - 0.35 * r_taper),
        0.0,
        1.30,
    ).astype(np.float32)

    # Angularly jittered crack front offset so fracture branches propagate organically
    ang_jitter = (
        0.11 * np.sin(np.arctan2(DY_GRID, DX_GRID) * 5.0 + 0.7)
        + 0.07 * np.cos(np.arctan2(DY_GRID, DX_GRID) * 9.0 - 1.1)
    ).astype(np.float32)

    # Pre-packed helper maps for single-pass fast cv2.remap per frame
    warp_pack = np.stack([slab_du, slab_dv, slab_pop_delay], axis=-1).astype(np.float32)
    shade_pack = np.stack([slab_grad, slab_tilt_nx, slab_tilt_ny, slab_red_catch], axis=-1).astype(
        np.float32
    )
    meta_pack = np.stack(
        [outer_plate_mask, slab_tier_map, silver_edge_glint, R_NORM_GRID + ang_jitter],
        axis=-1,
    ).astype(np.float32)

    return {
        "ray_angles": ray_angles,
        "cell_id": cell_id,
        "mirror_ids": mirror_ids,
        "edge_dist": edge_dist,
        "outer_plate_mask": outer_plate_mask,
        "slab_du": slab_du,
        "slab_dv": slab_dv,
        "slab_is_silver": slab_is_silver,
        "slab_tilt_nx": slab_tilt_nx,
        "slab_tilt_ny": slab_tilt_ny,
        "slab_grad": slab_grad,
        "slab_pop_delay": slab_pop_delay,
        "slab_red_catch": slab_red_catch,
        "silver_edge_glint": silver_edge_glint,
        "trench_dark_rgba": trench_dark_rgba,
        "trench_crimson_rgb": trench_crimson_rgb,
        "radial_surge_mask": radial_surge_mask,
        "_warp_pack": warp_pack,
        "_shade_pack": shade_pack,
        "_meta_pack": meta_pack,
    }

def _owner_sample(arr, x, y):
    # A UV offset interpolated across a crack would sample an unrelated plane.
    ix = np.clip(np.rint(x).astype(np.int32),0,W-1)
    iy = np.clip(np.rint(y).astype(np.int32),0,H-1)
    return arr[iy,ix]


def _coords_moved(sx: np.ndarray, sy: np.ndarray) -> bool:
    if sx is XX_GRID and sy is YY_GRID:
        return False
    return bool(
        abs(float(sx[0, 0])) > 1e-4
        or abs(float(sy[0, 0])) > 1e-4
        or abs(float(sx[-1, -1]) - (W - 1.0)) > 1e-4
        or abs(float(sy[-1, -1]) - (H - 1.0)) > 1e-4
    )

def compute_slab_uv_warp(
    t_sec: float,
    slab_cache: dict[str, object],
    sx: np.ndarray,
    sy: np.ndarray,
) -> tuple[np.ndarray, np.ndarray, np.ndarray, float]:
    """Compute per-slab UV stair-step offset & rotation with smooth ease-out tilt."""
    if t_sec < T_P4_TILT_START:
        z = np.zeros((H, W), dtype=np.float32)
        return z, z, z, 0.0

    raw_u = clampf((t_sec - T_P4_TILT_START) / (T_P4_TILT_END - T_P4_TILT_START + 1e-8), 0.0, 1.0)
    plate_tilt = float(1.0 - (1.0 - raw_u) ** 2.2)

    warp_pack = slab_cache["_warp_pack"]
    assert isinstance(warp_pack, np.ndarray)
    if _coords_moved(sx, sy):
        wp = _owner_sample(warp_pack, sx, sy)
    else:
        wp = warp_pack

    du_base = wp[:, :, 0]
    dv_base = wp[:, :, 1]
    pop_delay = wp[:, :, 2]

    delay_scaled = pop_delay * 0.48
    local_u = np.clip((raw_u - delay_scaled) / np.maximum(1.0 - delay_scaled, 0.25), 0.0, 1.0)
    pop_mask = (1.0 - (1.0 - local_u) ** 2.3).astype(np.float32)

    du_px = (du_base * pop_mask).astype(np.float32)
    dv_px = (dv_base * pop_mask).astype(np.float32)
    return du_px, dv_px, pop_mask, plate_tilt

def render_outer_slabs_shading(
    frame: np.ndarray,
    t_sec: float,
    slab_cache: dict[str, object],
    pop_mask: np.ndarray,
    plate_tilt: float,
    sx: np.ndarray,
    sy: np.ndarray,
    moved: bool,
    pinch_du: Optional[np.ndarray] = None,
    pinch_dv: Optional[np.ndarray] = None,
) -> np.ndarray:
    """Shade tilted glass mirror slabs with charcoal-vs-frosted-silver contrast & specular sweep."""
    if plate_tilt <= 1e-4 or t_sec < T_P4_TILT_START:
        return frame

    if pinch_du is not None and pinch_dv is not None:
        ux = (sx + pinch_du).astype(np.float32)
        uy = (sy + pinch_dv).astype(np.float32)
        need_sample = True
    else:
        ux, uy = sx, sy
        need_sample = moved

    shade_pack = sample_if_moved(slab_cache["_shade_pack"], ux, uy, need_sample)  # type: ignore[arg-type]
    meta_pack = sample_if_moved(slab_cache["_meta_pack"], ux, uy, need_sample)  # type: ignore[arg-type]

    s_grad = shade_pack[:, :, 0]
    s_nx = shade_pack[:, :, 1]
    s_ny = shade_pack[:, :, 2]
    s_red = shade_pack[:, :, 3]

    outer_mask = meta_pack[:, :, 0]
    tier_map = meta_pack[:, :, 1]
    edge_glint = meta_pack[:, :, 2]

    w_plate = np.clip(pop_mask * outer_mask, 0.0, 1.0).astype(np.float32)

    # Phase 5 specular light glide (15-22 deg sweep across tilted glass surfaces)
    hold = eval_tension_hold_curves(t_sec)
    sweep_rad = hold["specular_angle_rad"]
    spec_gain = hold["specular_gain"]
    light_ang = math.radians(-52.0) + sweep_rad
    lx = math.cos(light_ang)
    ly = math.sin(light_ang)

    ndotl = np.clip(s_nx * lx + s_ny * ly, -1.0, 1.0)
    swept_grad = np.clip(s_grad + 0.32 * math.sin(sweep_rad * 2.2) + 0.22 * ndotl, -1.0, 1.0)

    # Vertical split: strict dark-obsidian/gunmetal upper sky (y < 0.48 H), mirror contrast below
    y_samp = uy if need_sample else YY_GRID
    lower_gate = smoothstep((SLAB_UPPER_Y_FRAC - 0.04) * H, (SLAB_UPPER_Y_FRAC + 0.05) * H, y_samp)
    upper_gate = (1.0 - lower_gate).astype(np.float32)

    # Protect HDR photon-ring arcs from slab darkening
    frame_luma = (
        0.299 * frame[:, :, 0] + 0.587 * frame[:, :, 1] + 0.114 * frame[:, :, 2]
    ).astype(np.float32)
    ring_protect = (1.0 - smoothstep(0.78, 1.12, frame_luma) * 0.75).astype(np.float32)

    # Tilt changes the position of the reflected horizon along the local
    # normal. A narrow grazing lobe replaces the constant silver floor.
    is_silver = smoothstep(1.35, 1.75, tier_map) * lower_gate
    facing = .58 + .42*np.maximum(ndotl, 0)**2
    grazing = np.exp(-((s_grad + .27 - .83*math.sin(sweep_rad*2.2))/.39)**2)
    flare = smoothstep_f(12.735,13.118,t_sec)*(1-smoothstep_f(13.243,13.532,t_sec))
    frost = (.036*grazing + is_silver*(.012+flare*(.174+.12*grazing)))*facing*spec_gain
    frost += .077*is_silver*(1-smoothstep_f(12.735,12.94,t_sec))
    frost *= 1-.83*smoothstep_f(13.38,13.57,t_sec)
    ramp = smoothstep(-.78,.90,swept_grad)
    charcoal = SLAB_CHARCOAL_LO+(SLAB_CHARCOAL_HI-SLAB_CHARCOAL_LO)*ramp[...,None]
    albedo = charcoal*(.66+.31*lower_gate)[...,None]
    transmission = .47+.29*lower_gate-.56*is_silver
    transmission *= 1-.79*smoothstep_f(13.29,13.58,t_sec)*lower_gate
    reflected = frame*transmission[...,None]+albedo
    reflected += np.array([1.,.95,.97],np.float32)*(frost*(1-.82*upper_gate))[...,None]
    out = frame + (reflected - frame) * (w_plate * ring_protect)[..., None]

    # Successive planes reflect the horizon, then fall back into charcoal.
    # The same hard owner selects the UV transform and the optical response.
    owner = _owner_sample(slab_cache['cell_id'],ux,uy)
    mirrors = slab_cache['mirror_ids']
    mirror_light = np.zeros_like(s_grad)
    for pane,peak,sigma,amplitude in zip(mirrors,(12.73,12.83,13.16),(.14,.10,.15),(.316,.42,.49)):
        mirror_light[owner==pane] = amplitude*math.exp(-.5*((t_sec-peak)/sigma)**2)
    mirror_light *= 1.0-.19*s_grad
    neutral = .075+.024*ramp + .052*(1-smoothstep_f(13.30,13.565,t_sec))*(owner==mirrors[0])
    mirror = np.array([1.,.952,.977],np.float32)*(neutral+mirror_light)[...,None] + frame*.14
    reflect = smoothstep_f(T_P4_TILT_START,12.720,t_sec)*np.isin(owner,mirrors)
    out += (mirror-out)*reflect[...,None]

    # Crater-facing arterial crimson bounce light on near-crater tilted shards
    red_gain = (0.16 + 0.05 * math.sin(max(t_sec - T_P4_TILT_START, 0.0) * 4.5)) * (1.0 - 0.55 * is_silver)
    bounce_rgb = arterial_crimson_glow(s_red * w_plate * red_gain * 1.15)
    out = screen_add(out, bounce_rgb, 1.0)

    # Crisp 1px silver bevel catch-light along bright tilted shard edges
    glint_mod = (0.68 + 0.36 * np.clip(0.5 + 0.5 * ndotl, 0.0, 1.0)) * spec_gain
    glint_color = np.array([0.91, 0.93, 0.96], dtype=np.float32)
    glint_rgb = glint_color[None, None, :] * (edge_glint * w_plate * glint_mod * 0.85)[:, :, None]
    out = screen_add(out, glint_rgb, 1.0)

    return out.astype(np.float32)

def render_outer_trenches(
    frame: np.ndarray,
    t_sec: float,
    slab_cache: dict[str, object],
    sx: np.ndarray,
    sy: np.ndarray,
    moved: bool,
    pinch_du: Optional[np.ndarray] = None,
    pinch_dv: Optional[np.ndarray] = None,
) -> np.ndarray:
    """Render crisp pitch-black obsidian outer trenches + tight 1-2px crimson beveled lip."""
    if t_sec < T_SNAP2_START:
        return frame

    if pinch_du is not None and pinch_dv is not None:
        ux = (sx + pinch_du).astype(np.float32)
        uy = (sy + pinch_dv).astype(np.float32)
        need_sample = True
    else:
        ux, uy = sx, sy
        need_sample = moved

    trench_dark = sample_if_moved(slab_cache["trench_dark_rgba"], ux, uy, need_sample)  # type: ignore[arg-type]
    trench_crim = sample_if_moved(slab_cache["trench_crimson_rgb"], ux, uy, need_sample)  # type: ignore[arg-type]
    meta_pack = sample_if_moved(slab_cache["_meta_pack"], ux, uy, need_sample)  # type: ignore[arg-type]
    r_front_map = meta_pack[:, :, 3]

    # Fast ease-out crack propagation reaching all 4 screen corners decisively by 12.665s
    if t_sec < T_P4_CRACK_START:
        u_stub = clampf((t_sec - T_SNAP2_START) / (T_P4_CRACK_START - T_SNAP2_START + 1e-8), 0.0, 1.0)
        r_front = 1.06 + 0.16 * u_stub
        opacity = 0.68 + 0.20 * u_stub
    else:
        u_crack = clampf((t_sec - T_P4_CRACK_START) / (12.665 - T_P4_CRACK_START + 1e-8), 0.0, 1.0)
        eased = 1.0 - (1.0 - u_crack) ** 2.4
        r_front = 1.22 + 1.72 * eased
        opacity = 0.88 + 0.12 * smoothstep_f(T_P4_CRACK_START, 12.615, t_sec)

    creep_mask = (1.0 - smoothstep(r_front - 0.14, r_front + 0.04, r_front_map)) * opacity
    creep_mask *= 1 - .18*smoothstep_f(13.630, 13.697, t_sec)

    # Dark obsidian trench FIRST (sharp pitch-black fracture channel), tight crimson lip SECOND
    out = alpha_over(frame, trench_dark, creep_mask)

    lip_boost = 1.05 if t_sec < T_P4_TILT_START else 0.92
    out = screen_add(out, trench_crim, creep_mask * lip_boost)

    # Subtle radial crack ignition during Phase 6 collapse (13.592s+)
    if t_sec >= T_COLLAPSE_START:
        surge_u = .28*smoothstep_f(T_COLLAPSE_START, 13.605, t_sec)*(1-smoothstep_f(13.605,13.630,t_sec))
        surge_mask = sample_if_moved(slab_cache["radial_surge_mask"], ux, uy, need_sample)  # type: ignore[arg-type]
        out = screen_add(out, arterial_crimson_glow(surge_mask * (0.45 * surge_u)), 1.0)

    return out.astype(np.float32)

