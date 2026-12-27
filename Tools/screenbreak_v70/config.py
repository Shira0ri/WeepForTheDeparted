from __future__ import annotations

import math
import os
from typing import Union

import numpy as np
from PIL import Image, ImageFilter

try:
    import cv2  # type: ignore
except ImportError:  # pragma: no cover
    cv2 = None  # type: ignore

# ---------------------------------------------------------------------------
# Resolution, Geometry & Paths
# ---------------------------------------------------------------------------
W: int = 960
H: int = 540
# Restored v70 off-center composition on the 960x540 design frame (mirrored at runtime for facing left).
CX, CY = 340.0, 228.0
RING_X, RING_Y = 334.0, 266.0
R_BH: float = H * 0.510
HORIZON_Y: float = 288.0
SEAM_ANG: float = math.radians(-11.5)
CA: float = math.cos(SEAM_ANG)
SA: float = math.sin(SEAM_ANG)
NX: float = -SA
NY: float = CA

DEFAULT_REF_CACHE_SDR: str = (
    r"C:\Users\Shiraori\.gemini\antigravity\brain\e8923cf1-05e9-48f2-bf75-aba84d48a5b9"
    r"\scratch\ref_frames_cache_sdr.npz"
)
DEFAULT_OUT_DIR: str = os.path.dirname(os.path.abspath(__file__))
DEFAULT_VER: str = "v38"

# ---------------------------------------------------------------------------
# Phase Timestamps (seconds)
# ---------------------------------------------------------------------------
T_P1_START: float = 11.900
T_P1_FLARE_END: float = 12.033
T_P1_KINK_START: float = 12.160
T_P2_MORPH_START: float = 12.166
T_P2_SHEAR_START: float = 12.250
T_P2_SHEAR_END: float = 12.366
T_P2_SPURS_START: float = 12.465
T_P2_SPURS_PEAK: float = 12.495
T_P2_MORPH_END: float = 12.282
T_SNAP1_START: float = 12.525
T_RING_BUCKLE_START: float = 12.529
T_SNAP2_START: float = 12.558
T_P4_CRACK_START: float = 12.575
T_P4_CRACK_END: float = 12.705
T_P4_TILT_START: float = 12.671
T_P4_TILT_END: float = 12.785
T_P5_HOLD_START: float = 12.867
T_COLLAPSE_START: float = 13.575
T_COLLAPSE_FULL: float = 13.593
T_COLLAPSE_BEAMS_START: float = 13.605
T_BLOWOUT_START: float = 13.698
T_END: float = 13.713

# Phase 2 lateral photon-ring shear envelope (±18px per half-plane -> 36px total break)
P2_SHEAR_TOTAL_PX: float = 36.0
P2_SHEAR_HALF_PX: float = P2_SHEAR_TOTAL_PX * 0.5

T_IMPACT_PEAK, IMPACT_SIGMA = 12.700, .085
T_SPEAR_START, T_SPEAR_FULL = 13.618, 13.631
CRATER_RIGHT_SEAM_OPEN_DEG = 7.5

# Outer slab vertical lighting bounds (clamp upper sky to obsidian, confine silver to horizon zone)
SLAB_UPPER_Y_FRAC: float = 0.48
SLAB_LOWER_Y_MIN_FRAC: float = 0.48
SLAB_LOWER_Y_MAX_FRAC: float = 0.92
SLAB_UPPER_LUM_MIN: float = 6.0 / 255.0
SLAB_UPPER_LUM_MAX: float = 22.0 / 255.0
SLAB_LOWER_SILVER_LUM_MIN: float = 110.0 / 255.0
SLAB_LOWER_SILVER_LUM_MAX: float = 190.0 / 255.0
HORIZON_BAND_Y_MIN_FRAC: float = 0.56
HORIZON_BAND_Y_MAX_FRAC: float = 0.70

# Phase 4B -> Phase 5 tension-hold progression (12.720s -> 13.575s)
T_HOLD_DRIFT_START: float = 12.720
T_HOLD_DRIFT_END: float = T_COLLAPSE_START
HOLD_ZOOM_MAX: float = 1.060
HOLD_SPECULAR_SWEEP_DEG: float = 22.0

# 4-Octave HDR Gaussian Bloom Pyramid & Radiance-Desaturating Tonemapper parameters (v29)
HDR_BLOOM_SIGMAS: tuple[float, float, float, float] = (2.0, 6.0, 16.0, 42.0)
HDR_BLOOM_WEIGHTS: tuple[float, float, float, float] = (0.38, 0.30, 0.20, 0.12)
HDR_BLOOM_THRESHOLD: float = 0.92
HDR_BLOOM_KNEE: float = 0.28
HDR_BLOOM_STRENGTH: float = 0.36
HDR_TONEMAP_KNEE: float = 0.80
HDR_DESAT_START: float = 2.15
HDR_DESAT_RATE: float = 0.48

# Time, radius/H, white core width (px), aura width (px), beam gain, cavity radiance.
COLLAPSE_KEYFRAMES = (
    (13.575, 0.629, 2.0, 14.0, 0.00, 0.00),
    (13.596, 0.612, 3.0, 19.0, 0.00, 0.00),
    (13.630, 0.475, 8.0, 26.0, 0.54, 0.14),
    (13.663, 0.345, 17.5, 39.0, 0.94, 0.54),
    (13.697, 0.255, 30.0, 52.0, 1.25, 0.83),
    (13.706, 0.186, 32.0, 54.0, 1.25, 0.86),
    (13.713, 0.138, 34.0, 56.0, 1.25, 0.89),
)

# Skewed shaft fan: the right spear, three principal shafts and fine needles.
COLLAPSE_BEAM_ANGLES_RAD = tuple(math.radians(a) for a in (
    math.degrees(math.atan2(180-CY,850-CX)),95.5,-158.6,38.0,
    -69.0,-27.5,132.0,145.0,164.0,-177.0,56.0,71.0))
COLLAPSE_BEAM_WIDTHS_PX = (24.,11.,9.,6.5,8.6,3.1,5.5,2.2,4.7,2.,2.7,3.9)
COLLAPSE_BEAM_OFFSETS_PX = ((0,0),(-1,3),(2,2),(1,-2),(0,-2),(2,-1),
                            (3,1),(-3,0),(-2,1),(-1,-3),(2,1),(-1,2))
COLLAPSE_SINGULARITY_RADIUS_H: float = 101.0 / H

def _hex_to_rgb01(hex_str: str) -> np.ndarray:
    h = hex_str.lstrip("#")
    return np.array(
        [int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0],
        dtype=np.float32,
    )

# Pure arterial crimson palette (verified G/B = 0.96-0.99), crisp white-hot specular cores,
# obsidian upper slabs (lum 6-22), and lower-horizon frosted-silver mirror bounds (lum 110-190).
PALETTE: dict[str, np.ndarray] = {
    "OBSIDIAN_CORE": _hex_to_rgb01("#090202"),
    "OBSIDIAN_DEEP": _hex_to_rgb01("#060101"),
    "TRENCH_BLACK": _hex_to_rgb01("#040204"),
    "RUBY_DARK": _hex_to_rgb01("#1E0204"),
    "RUBY_MID": _hex_to_rgb01("#7D040A"),
    "CRIMSON_ARTERIAL": _hex_to_rgb01("#DF0A15"),
    "CRIMSON_VEIN": _hex_to_rgb01("#ED0C19"),
    "CRIMSON_RIM": _hex_to_rgb01("#B40711"),
    "CRIMSON_BEVEL": _hex_to_rgb01("#FA1422"),
    "CREST_HOT": _hex_to_rgb01("#FFE6EC"),
    "WHITE_CORE": _hex_to_rgb01("#FFF8FA"),
    "SLAB_SILVER_LO": _hex_to_rgb01("#6E747E"),
    "SLAB_SILVER_HI": _hex_to_rgb01("#BEC4CE"),
    "SLAB_CHARCOAL_LO": _hex_to_rgb01("#08090C"),
    "SLAB_CHARCOAL_HI": _hex_to_rgb01("#14151A"),
    "HORIZON_SILVER": _hex_to_rgb01("#DCE1EA"),
}
globals().update(PALETTE)

# ---------------------------------------------------------------------------
# Precomputed Coordinate Grids (float32 (H, W))
# ---------------------------------------------------------------------------
YY_GRID, XX_GRID = np.mgrid[0:H, 0:W].astype(np.float32)
DX_GRID: np.ndarray = (XX_GRID - CX).astype(np.float32)
DY_GRID: np.ndarray = (YY_GRID - CY).astype(np.float32)
R_NORM_GRID: np.ndarray = (np.hypot(DX_GRID, DY_GRID) / float(R_BH)).astype(np.float32)
ANG_GRID: np.ndarray = np.arctan2(DY_GRID, DX_GRID).astype(np.float32)

def clampf(x: float, lo: float, hi: float) -> float:
    return lo if x < lo else (hi if x > hi else x)

def smoothstep(
    e0: Union[float, np.ndarray],
    e1: Union[float, np.ndarray],
    x: np.ndarray,
) -> np.ndarray:
    e0_arr = np.asarray(e0, dtype=np.float32)
    e1_arr = np.asarray(e1, dtype=np.float32)
    x_arr = np.asarray(x, dtype=np.float32)
    t = np.clip((x_arr - e0_arr) / (e1_arr - e0_arr + 1e-8), 0.0, 1.0)
    return (t * t * (3.0 - 2.0 * t)).astype(np.float32)

def smoothstep_f(e0: float, e1: float, x: float) -> float:
    t = clampf((x - e0) / (e1 - e0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)

def eval_p1_echo_strength(t_sec: float) -> float:
    return 1.0 - smoothstep_f(12.084, 12.402, t_sec)


def impact_pulse(t_sec: float) -> float:
    return smoothstep_f(T_SNAP2_START,12.595,t_sec)*math.exp(-.5*((t_sec-T_IMPACT_PEAK)/IMPACT_SIGMA)**2)

def eval_p2_shear_px(t_sec: float) -> float:
    """Total Phase 2 horizontal photon-ring shear across the fault (0 -> 36px over 12.25s..12.366s)."""
    if t_sec <= T_P2_SHEAR_START:
        return 0.0
    u = smoothstep_f(T_P2_SHEAR_START, T_P2_SHEAR_END, t_sec)
    return float(P2_SHEAR_TOTAL_PX * u)

def eval_tension_hold_curves(t_sec: float) -> dict[str, float]:
    """Smooth tension-hold camera push-in (~6%), specular light-angle sweep, and ember drift."""
    u = clampf((t_sec - T_HOLD_DRIFT_START) / (T_HOLD_DRIFT_END - T_HOLD_DRIFT_START + 1e-8), 0.0, 1.0)
    u_smooth = u * u * (3.0 - 2.0 * u)
    zoom_u = 0.35 * u + 0.65 * (u ** 1.30)
    zoom = 1.0 + (HOLD_ZOOM_MAX - 1.0) * zoom_u
    spec_rad = math.radians(HOLD_SPECULAR_SWEEP_DEG) * (0.25 * u + 0.75 * u_smooth)
    spec_gain = 0.84 + 0.38 * u_smooth
    pulse_t = max(t_sec - T_P5_HOLD_START, 0.0)
    envelope = smoothstep_f(0, 0.06, pulse_t) * (1 - smoothstep_f(T_COLLAPSE_START, 13.596, t_sec))
    breath = 1 + envelope * (0.14 * math.sin(pulse_t * 7.8) + 0.05 * math.sin(pulse_t * 19))
    return {
        "drift_u": float(u),
        "zoom": float(zoom),
        "specular_angle_rad": float(spec_rad),
        "specular_gain": float(spec_gain),
        "ember_drift": float(u),
        "breath": float(breath),
    }

def eval_collapse_schedule(t_sec: float) -> dict[str, float]:
    """Interpolate collapse ring onset (13.575s -> full by 13.596s), asymmetric beams, and hollow torus."""
    if t_sec <= COLLAPSE_KEYFRAMES[0][0]:
        _, rh, cpx, hpx, bg, ig = COLLAPSE_KEYFRAMES[0]
    elif t_sec >= COLLAPSE_KEYFRAMES[-1][0]:
        _, rh, cpx, hpx, bg, ig = COLLAPSE_KEYFRAMES[-1]
    else:
        rh, cpx, hpx, bg, ig = COLLAPSE_KEYFRAMES[-1][1:]
        for i in range(len(COLLAPSE_KEYFRAMES) - 1):
            k0 = COLLAPSE_KEYFRAMES[i]
            k1 = COLLAPSE_KEYFRAMES[i + 1]
            if k0[0] <= t_sec <= k1[0]:
                u = clampf((t_sec - k0[0]) / (k1[0] - k0[0] + 1e-8), 0.0, 1.0)
                rh = k0[1] + (k1[1] - k0[1]) * u
                cpx = k0[2] + (k1[2] - k0[2]) * u
                hpx = k0[3] + (k1[3] - k0[3]) * u
                bg = k0[4] + (k1[4] - k0[4]) * u
                ig = k0[5] + (k1[5] - k0[5]) * u
                break

    onset_alpha = smoothstep_f(T_COLLAPSE_START, T_COLLAPSE_FULL, t_sec)
    progress = clampf((t_sec - T_COLLAPSE_START) / (T_END - T_COLLAPSE_START + 1e-8), 0.0, 1.0)
    # Keep torus cleanly hollow through 13.697s; singularity fill and blowout trigger >= 13.699s.
    sing_u = smoothstep_f(13.699, T_END, t_sec)
    sing_rh = COLLAPSE_SINGULARITY_RADIUS_H * sing_u
    blowout = smoothstep_f(T_BLOWOUT_START, T_END, t_sec)
    return {
        "radius_h": float(rh),
        "radius_px": float(rh * H),
        "core_px": float(cpx),
        "halo_px": float(hpx),
        "beam_gain": float(bg),
        "spear_gain": smoothstep_f(T_SPEAR_START,T_SPEAR_FULL,t_sec),
        "hub_overlap": .55 * (1-blowout),
        "inner_glow": float(ig),
        "onset_alpha": float(onset_alpha),
        "progress": float(progress),
        "blowout": float(blowout),
        "singularity_radius_h": float(sing_rh),
        "singularity_radius_px": float(sing_rh * H),
        "singularity_gain": float(sing_u),

    }

def seam_y_at(x: Union[float, np.ndarray]) -> Union[float, np.ndarray]:
    slope = math.tan(SEAM_ANG)
    if isinstance(x, np.ndarray):
        return (CY + (x - CX) * slope).astype(np.float32)
    return CY + (x - CX) * slope

def sample_bilinear(img: np.ndarray, x_map: np.ndarray, y_map: np.ndarray) -> np.ndarray:
    img_f = np.asarray(img, dtype=np.float32)
    xm = np.asarray(x_map, dtype=np.float32)
    ym = np.asarray(y_map, dtype=np.float32)
    h, w = img_f.shape[:2]

    if cv2 is not None and img_f.ndim in (2, 3) and (img_f.ndim == 2 or img_f.shape[2] <= 4):
        out = cv2.remap(
            img_f,
            xm,
            ym,
            interpolation=cv2.INTER_LINEAR,
            borderMode=cv2.BORDER_REPLICATE,
        )
        if img_f.ndim == 3 and out.ndim == 2:
            out = out[:, :, None]
        return out.astype(np.float32)

    x = np.clip(xm, 0.0, w - 1.001)
    y = np.clip(ym, 0.0, h - 1.001)
    x0 = np.floor(x).astype(np.int32)
    y0 = np.floor(y).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    fx = (x - x0).astype(np.float32)
    fy = (y - y0).astype(np.float32)
    if img_f.ndim == 3:
        fx = fx[:, :, None]
        fy = fy[:, :, None]
    top = img_f[y0, x0] * (1.0 - fx) + img_f[y0, x1] * fx
    bot = img_f[y1, x0] * (1.0 - fx) + img_f[y1, x1] * fx
    return (top * (1.0 - fy) + bot * fy).astype(np.float32)

def sample_if_moved(
    img: np.ndarray,
    x_map: np.ndarray,
    y_map: np.ndarray,
    moved: bool,
) -> np.ndarray:
    if not moved:
        return np.asarray(img, dtype=np.float32)
    return sample_bilinear(img, x_map, y_map)

def value_noise_2d(h: int, w: int, scale: float, seed: int = 0) -> np.ndarray:
    rng = np.random.default_rng(seed)
    gh = max(2, int(h / max(scale, 1e-3)) + 2)
    gw = max(2, int(w / max(scale, 1e-3)) + 2)
    grid = rng.uniform(0.0, 1.0, size=(gh, gw)).astype(np.float32)
    im = Image.fromarray((grid * 255.0).astype(np.uint8), mode="L").resize(
        (w, h), Image.Resampling.BICUBIC
    )
    return (np.asarray(im, dtype=np.float32) / 255.0).astype(np.float32)

def smooth_fbm(h: int, w: int, seed: int = 10) -> np.ndarray:
    out = (
        0.55 * value_noise_2d(h, w, 120.0, seed)
        + 0.30 * value_noise_2d(h, w, 52.0, seed + 1)
        + 0.15 * value_noise_2d(h, w, 20.0, seed + 2)
    )
    return np.clip(out, 0.0, 1.0).astype(np.float32)

def segment_sdf(
    gx: np.ndarray,
    gy: np.ndarray,
    p0: tuple[float, float],
    p1: tuple[float, float],
) -> tuple[np.ndarray, np.ndarray]:
    x0, y0 = float(p0[0]), float(p0[1])
    x1, y1 = float(p1[0]), float(p1[1])
    vx = x1 - x0
    vy = y1 - y0
    denom = vx * vx + vy * vy + 1e-12
    t = np.clip(((gx - x0) * vx + (gy - y0) * vy) / denom, 0.0, 1.0).astype(np.float32)
    qx = x0 + vx * t
    qy = y0 + vy * t
    dist = np.hypot(gx - qx, gy - qy).astype(np.float32)
    return dist, t

def gaussian_blur(arr: np.ndarray, sigma: float) -> np.ndarray:
    arr_f = np.asarray(arr, dtype=np.float32)
    if sigma <= 1e-4:
        return arr_f.copy()
    if cv2 is not None:
        ksize = int(math.ceil(sigma * 3.0)) * 2 + 1
        ksize = max(3, min(ksize, 255))
        blurred = cv2.GaussianBlur(arr_f, (ksize, ksize), sigmaX=sigma, sigmaY=sigma)
        if arr_f.ndim == 3 and blurred.ndim == 2:
            blurred = blurred[:, :, None]
        return np.asarray(blurred, dtype=np.float32)

    peak_scale = max(float(np.max(arr_f)), 1.0)
    inv_scale = 255.0 / peak_scale
    if arr_f.ndim == 2:
        u8 = np.clip(arr_f * inv_scale, 0.0, 255.0).astype(np.uint8)
        im = Image.fromarray(u8, mode="L").filter(ImageFilter.GaussianBlur(radius=sigma))
        return (np.asarray(im, dtype=np.float32) * (peak_scale / 255.0)).astype(np.float32)
    chans = []
    for c in range(arr_f.shape[2]):
        u8 = np.clip(arr_f[:, :, c] * inv_scale, 0.0, 255.0).astype(np.uint8)
        im = Image.fromarray(u8, mode="L").filter(ImageFilter.GaussianBlur(radius=sigma))
        chans.append(np.asarray(im, dtype=np.float32) * (peak_scale / 255.0))
    return np.stack(chans, axis=-1).astype(np.float32)

def anisotropic_blur(
    arr: np.ndarray,
    sigma_along: float,
    sigma_perp: float,
    angle_rad: float,
) -> np.ndarray:
    arr_f = np.asarray(arr, dtype=np.float32)
    if sigma_along <= 1e-4 and sigma_perp <= 1e-4:
        return arr_f.copy()
    h, w = arr_f.shape[:2]
    deg = math.degrees(angle_rad)
    if arr_f.ndim == 2:
        if cv2 is not None:
            cx_r, cy_r = w * 0.5, h * 0.5
            mat = cv2.getRotationMatrix2D((cx_r, cy_r), deg, 1.0)
            cos_a = abs(mat[0, 0])
            sin_a = abs(mat[0, 1])
            nw = int(math.ceil(h * sin_a + w * cos_a))
            nh = int(math.ceil(h * cos_a + w * sin_a))
            mat[0, 2] += (nw - w) * 0.5
            mat[1, 2] += (nh - h) * 0.5
            rot = cv2.warpAffine(
                arr_f,
                mat,
                (nw, nh),
                flags=cv2.INTER_LINEAR,
                borderMode=cv2.BORDER_CONSTANT,
                borderValue=0.0,
            )
            kx = max(1, min(int(math.ceil(sigma_along * 3.0)) * 2 + 1, 251))
            ky = max(1, min(int(math.ceil(sigma_perp * 3.0)) * 2 + 1, 251))
            rot = cv2.GaussianBlur(
                rot,
                (kx, ky),
                sigmaX=max(sigma_along, 0.0),
                sigmaY=max(sigma_perp, 0.0),
            )
            inv_mat = cv2.getRotationMatrix2D((nw * 0.5, nh * 0.5), -deg, 1.0)
            inv_mat[0, 2] += (w - nw) * 0.5
            inv_mat[1, 2] += (h - nh) * 0.5
            back = cv2.warpAffine(
                rot,
                inv_mat,
                (w, h),
                flags=cv2.INTER_LINEAR,
                borderMode=cv2.BORDER_CONSTANT,
                borderValue=0.0,
            )
            return np.asarray(back, dtype=np.float32)

        peak_scale = max(float(np.max(arr_f)), 1.0)
        im = Image.fromarray(
            np.clip(arr_f * (255.0 / peak_scale), 0.0, 255.0).astype(np.uint8), mode="L"
        )
        rot_im = im.rotate(deg, resample=Image.Resampling.BILINEAR, expand=True)
        rot_arr = np.asarray(rot_im, dtype=np.float32) * (peak_scale / 255.0)
        rot_arr = gaussian_blur(rot_arr, max(sigma_along, sigma_perp))
        back_im = Image.fromarray(
            np.clip(rot_arr * (255.0 / peak_scale), 0.0, 255.0).astype(np.uint8), mode="L"
        ).rotate(-deg, resample=Image.Resampling.BILINEAR, expand=False)
        rw, rh = back_im.size
        ox = max(0, (rw - w) // 2)
        oy = max(0, (rh - h) // 2)
        crop = back_im.crop((ox, oy, ox + w, oy + h))
        return (np.asarray(crop, dtype=np.float32) * (peak_scale / 255.0)).astype(np.float32)

    chans = [
        anisotropic_blur(arr_f[:, :, c], sigma_along, sigma_perp, angle_rad)
        for c in range(arr_f.shape[2])
    ]
    return np.stack(chans, axis=-1).astype(np.float32)

def clip_polygon_halfplane(
    poly: list[tuple[float, float]],
    px: float,
    py: float,
    nx: float,
    ny: float,
) -> list[tuple[float, float]]:
    if not poly:
        return []
    out: list[tuple[float, float]] = []
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        da = (a[0] - px) * nx + (a[1] - py) * ny
        db = (b[0] - px) * nx + (b[1] - py) * ny
        if da >= 0.0:
            out.append(a)
        if (da >= 0.0) != (db >= 0.0):
            t = da / (da - db + 1e-12)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out

def poly_area(poly: list[tuple[float, float]]) -> float:
    if len(poly) < 3:
        return 0.0
    s = 0.0
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        s += x0 * y1 - x1 * y0
    return abs(s) * 0.5

def arterial_crimson_glow(intensity: np.ndarray) -> np.ndarray:
    """(H, W) -> HDR float32 (H, W, 3) arterial crimson (G/B ~ 0.96-0.98).

    Preserves linear HDR headroom up to radiance ~6.5 (e.g. intensity=3.6 -> [4.0, 0.36, 0.37])
    so the 4-octave HDR bloom pyramid + radiance-desaturating tonemapper organically roll
    hot peaks into incandescent white-pink cores without artificial chalk lifts.
    """
    x = np.clip(np.asarray(intensity, dtype=np.float32), 0.0, 6.5)
    x_lo = np.minimum(x, 1.0)
    x_hi = np.maximum(x - 1.0, 0.0)
    r = x * 1.18
    g = (x_lo ** 2.10) * 0.032 + x_lo * 0.008 + x_hi * 0.042
    b = (x_lo ** 1.95) * 0.040 + x_lo * 0.011 + x_hi * 0.052
    return np.stack([r, g, b], axis=-1).astype(np.float32)

def arterial_white_emissive(core: np.ndarray, halo: np.ndarray) -> np.ndarray:
    """3-tier HDR emissive ramp -> float32 (H, W, 3): arterial crimson halo -> hot rose -> white core."""
    halo_rgb = arterial_crimson_glow(halo)
    c = np.clip(np.asarray(core, dtype=np.float32), 0.0, 6.5)

    crimson_shoulder = smoothstep(0.35, 0.78, c)
    white_ignite = smoothstep(0.64, 0.96, c)
    white_over = np.maximum(c - 0.96, 0.0)

    core_r = c * 1.44 + white_ignite * 0.42
    core_g = crimson_shoulder * 0.14 + (white_ignite ** 1.28) * 0.78 + white_over * 1.12
    core_b = crimson_shoulder * 0.17 + (white_ignite ** 1.25) * 0.82 + white_over * 1.16
    core_rgb = np.stack([core_r, core_g, core_b], axis=-1)
    halo_weight = (1.0 - white_ignite * 0.85)[:, :, None]
    out = np.maximum(halo_rgb, core_rgb) + halo_rgb * 0.20 * halo_weight
    return np.clip(out, 0.0, 10.0).astype(np.float32)

def alpha_over(
    dst_rgb: np.ndarray,
    src_rgba: np.ndarray,
    weight: Union[float, np.ndarray] = 1.0,
) -> np.ndarray:
    dst = np.asarray(dst_rgb, dtype=np.float32)
    src = np.asarray(src_rgba, dtype=np.float32)
    w = np.asarray(weight, dtype=np.float32)
    if w.ndim == 2:
        w = w[:, :, None]
    a = np.clip(src[:, :, 3:4] * w, 0.0, 1.0)
    return (dst * (1.0 - a) + src[:, :, :3] * a).astype(np.float32)

def screen_add(
    dst_rgb: np.ndarray,
    add_rgb: np.ndarray,
    gain: Union[float, np.ndarray] = 1.0,
) -> np.ndarray:
    d = np.clip(np.asarray(dst_rgb, dtype=np.float32), 0.0, 12.0)
    g = np.asarray(gain, dtype=np.float32)
    if g.ndim == 2:
        g = g[:, :, None]
    a = np.clip(np.asarray(add_rgb, dtype=np.float32) * g, 0.0, 12.0)
    d01 = np.clip(d, 0.0, 1.0)
    a01 = np.clip(a, 0.0, 1.0)
    screened = 1.0 - (1.0 - d01) * (1.0 - a01)
    overflow = np.maximum(d - 1.0, 0.0) + np.maximum(a - 1.0, 0.0) * 0.75
    return np.clip(screened + overflow, 0.0, 12.0).astype(np.float32)

def additive_clamp(
    dst_rgb: np.ndarray,
    add_rgb: np.ndarray,
    gain: Union[float, np.ndarray] = 1.0,
) -> np.ndarray:
    dst = np.asarray(dst_rgb, dtype=np.float32)
    add = np.asarray(add_rgb, dtype=np.float32)
    g = np.asarray(gain, dtype=np.float32)
    if g.ndim == 2:
        g = g[:, :, None]
    return np.clip(dst + add * g, 0.0, 12.0).astype(np.float32)

def _resize_hdr_rgb(img: np.ndarray, out_w: int, out_h: int, down: bool) -> np.ndarray:
    if cv2 is not None:
        interp = cv2.INTER_AREA if down else cv2.INTER_LINEAR
        return np.asarray(cv2.resize(img, (out_w, out_h), interpolation=interp), dtype=np.float32)
    peak_scale = max(float(np.max(img)), 1.0)
    inv_scale = 255.0 / peak_scale
    resample = Image.Resampling.BOX if down else Image.Resampling.BILINEAR
    chans = []
    for c in range(img.shape[2]):
        u8 = np.clip(img[:, :, c] * inv_scale, 0.0, 255.0).astype(np.uint8)
        im = Image.fromarray(u8, mode="L").resize((out_w, out_h), resample=resample)
        chans.append(np.asarray(im, dtype=np.float32) * (peak_scale / 255.0))
    return np.stack(chans, axis=-1).astype(np.float32)

def hdr_bloom_pyramid(
    rgb_hdr: np.ndarray,
    sigmas: tuple[float, ...] = HDR_BLOOM_SIGMAS,
    weights: tuple[float, ...] = HDR_BLOOM_WEIGHTS,
    threshold: float = HDR_BLOOM_THRESHOLD,
    knee: float = HDR_BLOOM_KNEE,
    strength: float = HDR_BLOOM_STRENGTH,
) -> np.ndarray:
    """True 4-octave HDR Gaussian Bloom Pyramid (sigma=2.0, 6.0, 16.0, 42.0).

    Extracts excess HDR radiance using a quadratic soft-knee on peak channel radiance so
    high-energy crimson ridges (e.g. [4.0, 0.35, 0.36]) bloom richly across tight and wide
    octaves while dark obsidian troughs and midtone silver slabs stay razor sharp.
    Returns the additive bloom RGB layer (float32 (H, W, 3)).
    """
    x = np.maximum(np.asarray(rgb_hdr, dtype=np.float32), 0.0)
    if strength <= 1e-5 or not sigmas:
        return np.zeros_like(x, dtype=np.float32)

    h, w = x.shape[:2]
    peak = np.max(x, axis=-1)
    k = max(float(knee), 1e-4)
    rq = np.clip(peak - float(threshold) + k, 0.0, 2.0 * k)
    rq = (rq * rq) / (4.0 * k)
    contrib = np.maximum(rq, peak - float(threshold)) / np.maximum(peak, 1e-5)
    bright = x * contrib[:, :, None]

    # Soft high-energy governor prevents wide octaves from flooding the frame during collapse.
    b_peak = np.max(bright, axis=-1, keepdims=True)
    bright = bright / (1.0 + 0.12 * b_peak)

    accum = np.zeros_like(x, dtype=np.float32)
    w_sum = sum(float(wt) for wt in weights) + 1e-8
    for sigma, wt in zip(sigmas, weights):
        if wt <= 0.0:
            continue
        s = float(sigma)
        if s <= 3.5:
            ds = 1
        elif s <= 9.0:
            ds = 2
        elif s <= 22.0:
            ds = 4
        else:
            ds = 8

        if ds == 1:
            octave = gaussian_blur(bright, s)
        else:
            dw = max(4, int(round(w / ds)))
            dh = max(4, int(round(h / ds)))
            down = _resize_hdr_rgb(bright, dw, dh, down=True)
            blurred = gaussian_blur(down, s / float(ds))
            octave = _resize_hdr_rgb(blurred, w, h, down=False)
        accum += octave * np.float32(wt / w_sum)

    return (accum * np.float32(strength)).astype(np.float32)

def soft_filmic_tonemap(rgb_hdr: np.ndarray) -> np.ndarray:
    """Physical radiance-desaturating filmic tonemapper.

    - Shadows & midtones (<= 0.80) stay strictly linear (deep obsidian, crisp silver, G/B=0.96-0.99 crimson).
    - High HDR radiance (e.g. crimson [4.0, 0.35, 0.36]) smoothly desaturates along a physical
      path-to-white curve and compresses via a C1 filmic shoulder into incandescent white-pink
      ridge cores (240-255) without orange shift or cel-shaded chalk outlines.
    """
    x = np.maximum(np.asarray(rgb_hdr, dtype=np.float32), 0.0)

    peak = np.max(x, axis=-1, keepdims=True)
    luma = (
        np.float32(0.2126) * x[:, :, 0:1]
        + np.float32(0.7152) * x[:, :, 1:2]
        + np.float32(0.0722) * x[:, :, 2:3]
    )
    radiance = np.float32(0.72) * peak + np.float32(0.28) * luma

    excess = np.maximum(radiance - np.float32(HDR_DESAT_START), np.float32(0.0))
    desat = np.float32(1.0) - np.exp(-np.float32(HDR_DESAT_RATE) * (excess ** np.float32(1.20)))
    x_desat = x * (np.float32(1.0) - desat) + peak * desat

    knee = np.float32(HDR_TONEMAP_KNEE)
    span = np.float32(1.0 - HDR_TONEMAP_KNEE)
    d = np.maximum(x_desat - knee, np.float32(0.0))
    shoulder = knee + span * (d / (d + span))
    y = np.where(x_desat <= knee, x_desat, shoulder)
    return np.clip(y, 0.0, 1.0).astype(np.float32)

def apply_hdr_bloom_and_tonemap(
    rgb_hdr: np.ndarray,
    bloom_strength: float = HDR_BLOOM_STRENGTH,
    threshold: float = HDR_BLOOM_THRESHOLD,
    knee: float = HDR_BLOOM_KNEE,
    sigmas: tuple[float, ...] = HDR_BLOOM_SIGMAS,
    weights: tuple[float, ...] = HDR_BLOOM_WEIGHTS,
) -> np.ndarray:
    """End-of-frame HDR post-process: 4-octave Gaussian bloom pyramid + radiance-desaturating tonemap."""
    x = np.maximum(np.asarray(rgb_hdr, dtype=np.float32), 0.0)
    if bloom_strength > 1e-5:
        bloom = hdr_bloom_pyramid(
            x,
            sigmas=sigmas,
            weights=weights,
            threshold=threshold,
            knee=knee,
            strength=bloom_strength,
        )
        x = x + bloom
    return soft_filmic_tonemap(x)

def load_ref_frames(cache_path: str = DEFAULT_REF_CACHE_SDR) -> list[tuple[float, np.ndarray]]:
    data = np.load(cache_path)
    times = data["times"].tolist()
    frames = data["frames"]
    return [(float(t), np.asarray(frames[i], dtype=np.uint8)) for i, t in enumerate(times)]

def phase_label(t_sec: float) -> str:
    if t_sec < T_P2_MORPH_START:
        return "1. Crimson Twin-Rail"
    if t_sec < T_P2_SPURS_START:
        return "2. Fracture Fault + Shear"
    if t_sec < T_SNAP1_START:
        return "2B. Stress Fissures"
    if t_sec < T_SNAP2_START:
        return "3A. SNAP 1: Obsidian Rifts"
    if t_sec < T_P4_CRACK_START:
        return "3B. SNAP 2: Crater Atlas"
    if t_sec < T_P4_TILT_START:
        return "4A. Outer Trenches"
    if t_sec < T_P5_HOLD_START:
        return "4B. Mirror Slabs"
    if t_sec < T_COLLAPSE_START:
        return "5. Tension Hold"
    return "6. Collapse & Blowout"

def resolve_output_paths(out_dir: str, ver: str) -> dict[str, str]:
    os.makedirs(out_dir, exist_ok=True)
    return {
        "solo_mp4": os.path.join(out_dir, f"preview_{ver}_solo.mp4"),
        "sbs_mp4": os.path.join(out_dir, f"preview_{ver}_side_by_side.mp4"),
        "comparison_png": os.path.join(out_dir, f"preview_{ver}_comparison_sheet.png"),
        "collapse_png": os.path.join(out_dir, f"preview_{ver}_collapse_sheet.png"),
    }
