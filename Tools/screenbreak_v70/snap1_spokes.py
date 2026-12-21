"""Keyed fracture graph: sparse pressure claws, then dark-obsidian lightning rifts."""

import numpy as np
from . import config as cfg

# Linear HDR palette: dark volcanic obsidian core, hyper-saturated blood-crimson
# beveled rim (near-zero linear G/B), and surgical rose-white elbow speculars.
OBSIDIAN_CORE = np.array([0.020, 0.003, 0.005], dtype=np.float32)
BLOOD_RIM_HDR = np.array([2.40, 0.030, 0.045], dtype=np.float32)
BLOOD_AURA_HDR = np.array([1.00, 0.030, 0.045], dtype=np.float32)
ELBOW_SPEC_HDR = np.array([1.95, 0.78, 0.82], dtype=np.float32)

# Screen-space control knots in the 960x540 design frame: x, y, cut depth,
# specular catch. Branches share their parent's elbow, not a polar origin.
# Sign chooses the exposed bank; reach controls Phase 2 anticipation claws.
FAULT_PATHS = (
    (1, 0.55, [(316, 220, 9, 0.2), (279, 212, 7, 0.5), (218, 190, 5, 0.3), (191, 176, 6, 0.1), (161, 171, 11, 0.8), (120, 173, 4, 0.3), (83, 164, 6, 0.8), (11, 105, 0, 0.2)]),
    (-1, 0, [(161, 171, 5, 0.2), (168, 164, 14, 1.0), (127, 104, 0, 0.1)]),
    (1, 0, [(191, 176, 5, 0.1), (210, 167, 16, 1.0), (200, 155, 9, 0.8), (184, 113, 0, 0.3)]),
    (-1, 0.48, [(316, 220, 8, 0.6), (291, 181, 7, 0.7), (267, 166, 4, 0.4), (249, 161, 2, 0.1), (236, 118, 9, 0.3), (85, -8, 0, 0.05)]),
    (1, 0, [(236, 118, 6, 0.1), (249, 104, 15, 0.5), (269, 88, 7, 0.1), (230, -7, 0, 0.05)]),
    (1, 0.47, [(314, 211, 9, 0.1), (310, 188, 5, 0.2), (317, 173, 7, 0.1), (305, 151, 4, 0.3), (321, 137, 6, 0.5), (320, 115, 3, 0.7), (326, 92, 2, 0.1), (308, 57, 0, 0.1)]),
    (-1, 0, [(305, 151, 6, 0.2), (293, 146, 5, 0.5), (286, 133, 3, 0.1), (260, 123, 0, 0.05)]),
    (-1, 0.42, [(320, 218, 8, 0.15), (347, 177, 6, 0.06), (345, 142, 5, 0.8), (350, 127, 9, 0.5), (354, 94, 5, 0.1), (347, 87, 4, 0.5), (339, -9, 0, 0.03)]),
    (1, 0, [(350, 127, 3, 0.2), (342, 103, 7, 0.57), (313, 55, 9, 0.96), (303, 22, 3, 0.36), (291, -16, 0, 0.1)]),
    (1, 0.35, [(345, 142, 7, 0.9), (357, 146, 14, 1.0), (417, 96, 4, 0.2), (431, 25, 0, 0.0)]),
    (-1, 0, [(417, 96, 4, 0.15), (410, 131, 6, 0.1), (413, 166, 10, 1.0), (417, 166, 0, 0.1)]),
    (-1, 0, [(417, 96, 6, 0.3), (457, 108, 9, 0.05), (480, 100, 5, 0.35), (505, 104, 7, 0.7), (578, 76, 0, 0.1)]),
    (1, 0, [(374, 218, 6, 0.35), (435, 201, 5, 0.4), (427, 169, 6, 0.1), (464, 137, 2, 0.5), (485, 111, 0, 0.1)]),
    (-1, 0, [(426, 224, 6, 0.15), (460, 222, 4, 0.9), (513, 235, 0, 0.2)]),
    (-1, 0, [(251, 246, 7, 0.64), (235, 261, 10, 0.79), (202, 275, 4, 0.11), (178, 285, 9, 0.88), (171, 311, 5, 0.3), (153, 366, 2, 0.63), (140, 395, 0, 0.09)]),
    (1, 0.45, [(286, 239, 6, 0.25), (278, 251, 12, 0.82), (238, 279, 7, 0.57), (250, 290, 12, 0.19), (254, 311, 13, 0.83), (240, 349, 6, 0.16), (223, 353, 9, 0.72), (208, 397, 3, 0.28), (207, 410, 12, 0.91), (171, 468, 0, 0.08)]),
    (-1, 0, [(254, 311, 4, 0.14), (236, 322, 8, 0.66), (211, 320, 5, 0.44), (180, 357, 2, 0.08)]),
    (1, 0, [(207, 410, 5, 0.45), (263, 383, 8, 0.65), (274, 370, 4, 0.26), (309, 369, 3, 0.53), (326, 347, 0, 0.2)]),
    (1, 0, [(327, 230, 7, 0.53), (318, 245, 5, 0.12), (314, 281, 9, 0.69), (301, 291, 4, 0.32), (315, 318, 7, 0.68), (328, 344, 9, 0.2), (330, 382, 2, 0.1), (325, 423, 5, 0.89), (297, 483, 0, 0.05)]),
    (-1, 0, [(356, 225, 6, 0.63), (369, 262, 4, 0.23), (360, 274, 10, 0.76), (379, 321, 2, 0.1), (381, 374, 3, 0.2), (372, 448, 0, 0.05)]),
    (1, 0, [(379, 321, 6, 0.5), (403, 365, 5, 0.2), (412, 386, 4, 0.45), (427, 407, 2, 0.02), (467, 481, 0, 0.03)]),
    (-1, 0.49, [(394, 219, 7, 0.62), (386, 250, 7, 0.17), (401, 256, 8, 0.77), (418, 294, 5, 0.05), (424, 315, 5, 0.7), (421, 355, 4, 0.4), (442, 387, 6, 0.1), (518, 423, 10, 0.47), (538, 433, 7, 1.0), (642, 491, 0, 0.03)]),
    (1, 0, [(449, 230, 5, 0.15), (465, 270, 8, 0.2), (480, 323, 7, 0.5), (474, 338, 11, 1.0), (491, 387, 3, 0.15), (538, 433, 0, 0.8)]),
    (-1, 0, [(474, 338, 7, 0.8), (528, 335, 3, 0.35), (601, 345, 0, 0.1)]),
    (1, 0, [(474, 338, 3, 0.5), (507, 359, 2, 0.2), (573, 392, 0, 0.0)]),
)

# Primary spokes rooted directly along the diagonal fault (360-degree coverage).
_PRIMARY_INDICES = frozenset({0, 3, 5, 7, 12, 13, 14, 15, 18, 19, 21, 22})

def get_ring_shatter_schedule(t_sec):
    return cfg.T_SNAP1_START <= t_sec < cfg.T_SNAP2_START, t_sec >= cfg.T_SNAP2_START

def segments(path, margin):
    """Evaluate a continuous, crooked signed cut with piecewise-linear nib pressure."""
    pts = np.asarray(path, np.float32)
    lengths = np.maximum(np.hypot(*np.diff(pts[:, :2], axis=0).T), 1e-5)
    total_len = float(lengths.sum())
    distance = 0.0
    for a, b, length in zip(pts, pts[1:], lengths):
        x0, y0 = np.maximum(0, np.minimum(a, b)[:2].astype(int) - margin)
        x1, y1 = np.minimum([cfg.W, cfg.H], np.maximum(a, b)[:2].astype(int) + margin + 1)
        tile = np.s_[y0:y1, x0:x1]
        dx = cfg.XX_GRID[tile] - a[0]
        dy = cfg.YY_GRID[tile] - a[1]
        tx, ty = (b[:2] - a[:2]) / length
        u = (dx * tx + dy * ty) / length
        t = np.clip(u, 0.0, 1.0)
        depth = a[2] + (b[2] - a[2]) * t
        hot = a[3] + (b[3] - a[3]) * t
        # Sharp asymmetric lightning facets: primary off-center kink plus a crisp counter-jog.
        k = 0.28 + 0.38 * ((a[0] * 0.0381 + a[1] * 0.179) % 1.0)
        fold = np.minimum(t / k, (1.0 - t) / (1.0 - k))
        nick = np.maximum(1.0 - np.abs(t - 0.67) * 10.5, 0.0)
        drift = (fold - 0.52 * nick) * np.sin(a[0] + b[1]) * np.minimum(4.4, length * 0.082)
        valid = (u >= -0.015) & (u <= 1.015)
        yield tile, valid, dy * tx - dx * ty - drift, (distance + t * length) / total_len, depth, hot
        distance += float(length)

def prebake_snap1_spokes(seed=119):
    rng = np.random.default_rng(seed)
    body, rim, crest, notch, buckle, stress, stress_core, arrival = np.zeros(
        (8, cfg.H, cfg.W), np.float32
    )
    arrival.fill(2.0)

    for i, (side, reach, path) in enumerate(FAULT_PATHS):
        primary = i in _PRIMARY_INDICES
        scale = 1.0 if primary else 0.74
        # 360-degree simultaneous lightning eruption: primary rifts already pierce
        # the photon ring at 12.529s, while secondary forks whip out across 12.529-12.548s.
        tip_delay = rng.uniform(0.06, 0.24) if primary else rng.uniform(0.32, 0.62)
        base_delay = -0.34 if primary else rng.uniform(-0.04, 0.12)

        for box, valid, v, s, w, hot in segments(path, 35):
            # Angular stepped taper along the fracture (no soft sinusoidal drips).
            jagged = 0.85 + 0.26 * np.abs(((s * 6.5 + i * 0.37) % 1.0) - 0.5) * 2.0
            taper = (1.0 - s) ** 0.78

            # Dark-obsidian carved interior: ~2.5-4.5px near the fault, tapering to ~1px at tips.
            core_hw = (0.48 + (1.35 * taper + 0.055 * w) * scale) * jagged
            core_hw = np.clip(core_hw, 0.45, 2.35)
            cut = cfg.smoothstep(core_hw + 0.48, core_hw - 0.38, np.abs(v)) * valid

            # Signed distance into the exposed bevel bank (d > 0 is the bright cliff).
            d = v * side

            # Tight 2-4px linear HDR blood-crimson beveled rim strictly outside the obsidian core.
            rim_w = (1.55 + 1.85 * taper + 0.075 * w) * scale
            bevel_pos = (
                cfg.smoothstep(core_hw - 0.30, core_hw + 0.42, d)
                * cfg.smoothstep(core_hw + rim_w + 0.65, core_hw + rim_w * 0.30, d)
                * valid
            )
            # Crisp narrow counter-lip on the shadowed side for 3D crack relief.
            neg_w = 0.70 + 0.65 * taper
            bevel_neg = (
                cfg.smoothstep(core_hw - 0.28, core_hw + 0.32, -d)
                * cfg.smoothstep(core_hw + neg_w + 0.45, core_hw + 0.20, -d)
                * valid
            )
            rim_val = bevel_pos * (0.68 + 0.42 * hot) + bevel_neg * (0.24 + 0.14 * hot)

            # Surgical rose-white specular glints strictly on the sharpest high-energy kink elbows.
            kink_gate = cfg.smoothstep(0.70, 0.96, hot) * cfg.smoothstep(0.92, 0.12, s)
            lip = (
                cfg.smoothstep(core_hw - 0.15, core_hw + 0.32, d)
                * cfg.smoothstep(core_hw + 1.45, core_hw + 0.38, d)
                * valid
            )
            glint = kink_gate * lip

            onset = base_delay + (tip_delay - base_delay) * s
            if i == 17:
                onset = 0.35 + 0.45 * s
            elif i in (20, 23, 24):
                onset = 0.10 + 0.55 * s

            footprint = np.maximum(cut, rim_val)
            prev_foot = np.maximum(body[box], rim[box])
            arrival[box] = np.where(footprint > prev_foot, onset, arrival[box])

            np.maximum(body[box], cut, out=body[box])
            np.maximum(rim[box], rim_val, out=rim[box])
            np.maximum(crest[box], glint, out=crest[box])

            # Phase 2 anticipation claws: dark-cored jagged crimson fractures (no white cobwebs).
            if reach:
                claw_gate = cfg.smoothstep(reach, reach - 0.10, s)
                np.maximum(stress_core[box], cut * claw_gate, out=stress_core[box])
                np.maximum(stress[box], rim_val * claw_gate, out=stress[box])

            # 360-degree photon-ring notching and local glass buckle where spokes pierce the ring.
            if primary:
                zone = cfg.smoothstep(0.46, 0.72, s) * valid
                notch[box] = np.maximum(notch[box], zone * cfg.smoothstep(4.5, 1.0, np.abs(v)))
                buckle[box] += zone * 5.0 * np.sign(d) * cfg.smoothstep(32.0, 4.0, np.abs(v))

    # Propagate arrival smoothly into the tight rim halo without smearing out the core.
    support = np.maximum(body, rim)
    near = cfg.gaussian_blur(support, 5)
    field = cfg.gaussian_blur(support * arrival, 5) / np.maximum(near, 1e-4)
    arrival = np.where(support > 0.01, arrival, np.where(near > 0.004, field, 2.0))

    # Tight crimson rim bloom only; strictly occluded over the obsidian interior so
    # fractures stay dark-cored and razor-sharp (zero white plasma blob).
    obsidian_protect = 1.0 - 0.92 * body
    tight_aura = (cfg.gaussian_blur(rim, 2.6) * 0.72 + cfg.gaussian_blur(rim, 6.2) * 0.32) * obsidian_protect
    rim_clean = rim * (1.0 - 0.85 * body)

    emission = (
        rim_clean[..., None] * BLOOD_RIM_HDR
        + tight_aura[..., None] * BLOOD_AURA_HDR
        + (crest * 0.88)[..., None] * ELBOW_SPEC_HDR
    )

    stress_aura = cfg.gaussian_blur(stress, 2.8) * 0.65 * (1.0 - 0.90 * stress_core)
    stress = stress * (1.0 - 0.85 * stress_core) + stress_aura

    return dict(
        ring_notch_mask=notch,
        buckle=buckle,
        body=body,
        emission=emission,
        arrival=arrival,
        stress=stress,
        stress_core=stress_core,
    )

def render_snap1_layer(frame, t_sec, snap1_cache, sx, sy, moved):
    if not cfg.T_P2_SPURS_START <= t_sec < cfg.T_SNAP2_START:
        return frame

    def sample(key):
        return cfg.sample_if_moved(snap1_cache[key], sx, sy, moved)

    if t_sec < cfg.T_SNAP1_START:
        seed = cfg.smoothstep_f(cfg.T_P2_SPURS_START, cfg.T_P2_SPURS_PEAK, t_sec)
        occ = np.clip(sample("stress_core") * seed, 0.0, 1.0)[..., None]
        carved = frame * (1.0 - occ) + OBSIDIAN_CORE * occ
        claw_rim = (sample("stress") * seed * 0.72)[..., None] * BLOOD_RIM_HDR
        return carved + claw_rim

    advance = cfg.smoothstep_f(12.529, 12.548, t_sec)
    reveal = cfg.smoothstep(advance + 0.16, advance - 0.14, sample("arrival"))

    # Carve dark-obsidian trenches directly through the background and photon ring.
    occ = np.clip(sample("body") * reveal, 0.0, 1.0)[..., None]
    carved = frame * (1.0 - occ) + OBSIDIAN_CORE * occ

    # Add tight linear HDR blood-crimson beveled rims and pinpoint elbow glints.
    light = sample("emission") * reveal[..., None]
    peak_r = light[..., 0]
    cap = 2.45 + 0.35 * cfg.smoothstep(2.4, 4.0, peak_r)
    scale = np.minimum(1.0, cap / (peak_r + 1e-5))
    light *= scale[..., None]

    return carved + light

