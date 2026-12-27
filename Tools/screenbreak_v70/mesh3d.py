"""Pure Python/NumPy 3D beveled-prism mesh builder and Z-buffer renderer for WeepForTheDeparted."""

import math
import numpy as np
from . import config as cfg

FOCAL: float = 820.0

FACE_FRONT: int = 0
FACE_BEVEL: int = 1
FACE_WALL: int = 2

def _rot_xyz(rx: float, ry: float, rz: float) -> np.ndarray:
    """Return a 3x3 float32 Euler rotation matrix (Rz @ Ry @ Rx)."""
    cx, sx = math.cos(rx), math.sin(rx)
    cy, sy = math.cos(ry), math.sin(ry)
    cz, sz = math.cos(rz), math.sin(rz)
    return np.array(
        [
            [cz * cy, cz * sy * sx - sz * cx, cz * sy * cx + sz * sx],
            [sz * cy, sz * sy * sx + cz * cx, sz * sy * cx - cz * sx],
            [-sy, cy * sx, cy * cx],
        ],
        dtype=np.float32,
    )

def _normalize(v: np.ndarray) -> np.ndarray:
    """Normalize vectors along the last axis safely."""
    norm = np.linalg.norm(v, axis=-1, keepdims=True)
    return v / np.maximum(norm, 1e-8)

def build_beveled_prism_mesh(
    poly_xy: list[tuple[float, float]] | np.ndarray,
    z0: float = 10.0,
    thickness: float = 1.0,
    bevel_inset: float = 0.12,
    bevel_depth: float = 0.12,
    tilt_rx: float = 0.0,
    tilt_ry: float = 0.0,
    pivot_xyz: tuple[float, float, float] | None = None,
    shard_id: int = 0,
    world_mask: float = 0.0,
) -> dict:
    """Build a 3D beveled obsidian-glass prism mesh in local shard coordinates with CS3D v2 rest-pose UVs."""
    pts = np.asarray(poly_xy, dtype=np.float32)
    if pts.ndim != 2 or pts.shape[0] < 3 or pts.shape[1] != 2:
        piv = np.zeros(3, dtype=np.float32) if pivot_xyz is None else np.asarray(pivot_xyz, dtype=np.float32)
        return {
            "verts_local": np.zeros((0, 3), dtype=np.float32),
            "tris": np.zeros((0, 3), dtype=np.int32),
            "face_types": np.zeros((0,), dtype=np.int8),
            "vert_uv": np.zeros((0, 2), dtype=np.float32),
            "vert_world_mask": np.zeros((0,), dtype=np.float32),
            "pivot": piv,
            "base_rot": np.array([tilt_rx, tilt_ry, 0.0], dtype=np.float32),
            "shard_id": int(shard_id),
        }

    # Ensure consistent CW screen-space winding (positive signed area in Y-down space)
    x, y = pts[:, 0], pts[:, 1]
    area2 = float(np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y))
    if area2 < 0.0:
        pts = pts[::-1].copy()

    n = pts.shape[0]
    scale = float(z0) / FOCAL
    frame_cx = float(cfg.W) * 0.5
    frame_cy = float(cfg.H) * 0.5
    outer_xy = np.empty((n, 2), dtype=np.float32)
    outer_xy[:, 0] = (pts[:, 0] - frame_cx) * scale
    outer_xy[:, 1] = (pts[:, 1] - frame_cy) * scale

    center_xy = outer_xy.mean(axis=0)
    inset = max(0.01, min(0.48, float(bevel_inset)))
    b_depth = max(0.0, float(bevel_depth))
    thick = max(0.02, float(thickness))

    front_xy = outer_xy + (center_xy - outer_xy) * inset
    z_front = float(z0) - b_depth
    z_outer = float(z0)
    z_back = float(z0) + thick

    # Slightly taper back rim toward the crater epicenter (CX, CY) for sunken cavity depth
    back_taper = 0.94
    epic_xy = np.array(
        [(float(cfg.CX) - frame_cx) * scale, (float(cfg.CY) - frame_cy) * scale],
        dtype=np.float32,
    )
    back_xy = epic_xy + (outer_xy - epic_xy) * back_taper

    # Vertex layout: [0] = front center, [1..n] = front rim, [n+1..2n] = outer rim, [2n+1..3n] = back rim
    verts = np.empty((1 + 3 * n, 3), dtype=np.float32)
    verts[0] = (center_xy[0], center_xy[1], z_front)
    verts[1 : 1 + n, :2] = front_xy
    verts[1 : 1 + n, 2] = z_front
    verts[1 + n : 1 + 2 * n, :2] = outer_xy
    verts[1 + n : 1 + 2 * n, 2] = z_outer
    verts[1 + 2 * n :, :2] = back_xy
    verts[1 + 2 * n :, 2] = z_back

    if pivot_xyz is None:
        pivot = np.array([center_xy[0], center_xy[1], z_outer], dtype=np.float32)
    else:
        pivot = np.asarray(pivot_xyz, dtype=np.float32)

    verts_local = verts - pivot

    # Assemble triangles: n front fan + 2n chamfer bevel + 2n extruded side wall = 5n tris
    tris = np.empty((5 * n, 3), dtype=np.int32)
    face_types = np.empty((5 * n,), dtype=np.int8)

    idx = np.arange(n, dtype=np.int32)
    nxt = (idx + 1) % n

    f_i, f_j = 1 + idx, 1 + nxt
    o_i, o_j = 1 + n + idx, 1 + n + nxt
    b_i, b_j = 1 + 2 * n + idx, 1 + 2 * n + nxt

    # Front face fan (outward normal toward -Z camera)
    tris[0:n, 0] = 0
    tris[0:n, 1] = f_j
    tris[0:n, 2] = f_i
    face_types[0:n] = FACE_FRONT

    # Chamfer bevel strip (outward + forward angled normal)
    tris[n : 2 * n, 0] = f_i
    tris[n : 2 * n, 1] = f_j
    tris[n : 2 * n, 2] = o_j
    tris[2 * n : 3 * n, 0] = f_i
    tris[2 * n : 3 * n, 1] = o_j
    tris[2 * n : 3 * n, 2] = o_i
    face_types[n : 3 * n] = FACE_BEVEL

    # Extruded 3D side walls (outward lateral normal)
    tris[3 * n : 4 * n, 0] = o_i
    tris[3 * n : 4 * n, 1] = o_j
    tris[3 * n : 4 * n, 2] = b_j
    tris[4 * n : 5 * n, 0] = o_i
    tris[4 * n : 5 * n, 1] = b_j
    tris[4 * n : 5 * n, 2] = b_i
    face_types[3 * n : 5 * n] = FACE_WALL

    # Per-vertex radial/depth metadata for smooth v46 shading
    front_dist = np.linalg.norm(front_xy - center_xy, axis=1)
    max_r = max(float(front_dist.max()), 1e-5)
    vert_radial = np.empty(1 + 3 * n, dtype=np.float32)
    vert_radial[0] = 0.0
    vert_radial[1 : 1 + n] = np.clip(front_dist / max_r, 0.0, 1.0)
    vert_radial[1 + n : 1 + 2 * n] = 1.0
    vert_radial[1 + 2 * n :] = 1.0

    vert_depth_t = np.empty(1 + 3 * n, dtype=np.float32)
    vert_depth_t[0] = 0.0
    vert_depth_t[1 : 1 + n] = 0.0
    vert_depth_t[1 + n : 1 + 2 * n] = 0.0
    vert_depth_t[1 + 2 * n :] = 1.0

    # CS3D v2 rest-pose screen-space UVs so hero shards carry rigid cut-out chunks of the broken scene.
    inv_z = FOCAL / np.maximum(verts[:, 2], 1e-3)
    vert_uv = np.empty((1 + 3 * n, 2), dtype=np.float32)
    vert_uv[:, 0] = np.clip(0.5 + (verts[:, 0] * inv_z) / float(cfg.W), 0.002, 0.998)
    vert_uv[:, 1] = np.clip(0.5 + (verts[:, 1] * inv_z) / float(cfg.H), 0.002, 0.998)

    vert_world_mask = np.zeros(1 + 3 * n, dtype=np.float32)
    wm = float(np.clip(world_mask, 0.0, 1.0))
    if wm > 0.0:
        vert_world_mask[0 : 1 + n] = wm

    return {
        "verts_local": verts_local,
        "tris": tris,
        "face_types": face_types,
        "vert_radial": vert_radial,
        "vert_depth_t": vert_depth_t,
        "vert_uv": vert_uv,
        "vert_world_mask": vert_world_mask,
        "pivot": pivot,
        "base_rot": np.array([tilt_rx, tilt_ry, 0.0], dtype=np.float32),
        "shard_id": int(shard_id),
    }

def render_shards_3d(
    shards: list[dict],
    transforms: list[tuple[float, float, float, float, float, float]] | None = None,
    light_dir: tuple[float, float, float] = (0.28, -0.34, -0.90),
    core_light_pos: tuple[float, float, float] = (0.0, 0.0, 10.8),
    obsidian_tint: tuple[float, float, float] = (0.032, 0.005, 0.008),
    wall_crimson_hdr: tuple[float, float, float] = (3.4, 0.055, 0.085),
    bevel_hot_hdr: tuple[float, float, float] = (3.8, 2.85, 3.10),
    wall_gain: float = 1.0,
    bevel_gain: float = 1.0,
    spec_gain: float = 1.0,
    width: int = cfg.W,
    height: int = cfg.H,
    core_glow_falloff: float = 1.0,
    edge_softness: float = 0.0,
    front_subsurface: float = 1.0,
    front_spec_scale: float = 1.0,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Transform, per-vertex HDR light, project, and Z-buffer rasterize 3D beveled shards."""
    rgb_hdr = np.zeros((height, width, 3), dtype=np.float32)
    alpha_mask = np.zeros((height, width), dtype=np.float32)
    inv_zbuf = np.zeros((height, width), dtype=np.float32)

    if not shards:
        depth_buf = np.full((height, width), np.inf, dtype=np.float32)
        return rgb_hdr, alpha_mask, depth_buf

    # 1. Per-shard 3D transform and batch assembly
    v_chunks: list[np.ndarray] = []
    t_chunks: list[np.ndarray] = []
    f_chunks: list[np.ndarray] = []
    r_chunks: list[np.ndarray] = []
    d_chunks: list[np.ndarray] = []
    v_offset = 0

    for i, sh in enumerate(shards):
        vl = sh["verts_local"]
        tr = sh["tris"]
        if vl.shape[0] == 0 or tr.shape[0] == 0:
            continue
        if transforms is not None and i < len(transforms) and transforms[i] is not None:
            dtx, dty, dtz, drx, dry, drz = transforms[i]
        else:
            dtx = dty = dtz = drx = dry = drz = 0.0

        br = sh["base_rot"]
        rot = _rot_xyz(float(br[0]) + drx, float(br[1]) + dry, float(br[2]) + drz)
        pos = sh["pivot"] + np.array([dtx, dty, dtz], dtype=np.float32)
        v_world = vl @ rot.T + pos

        n_v = vl.shape[0]
        vr = sh.get("vert_radial")
        if vr is None or vr.shape[0] != n_v:
            vr = np.zeros(n_v, dtype=np.float32)
        vd = sh.get("vert_depth_t")
        if vd is None or vd.shape[0] != n_v:
            vd = np.zeros(n_v, dtype=np.float32)

        v_chunks.append(v_world)
        t_chunks.append(tr + v_offset)
        f_chunks.append(sh["face_types"])
        r_chunks.append(vr)
        d_chunks.append(vd)
        v_offset += n_v

    if not t_chunks:
        depth_buf = np.full((height, width), np.inf, dtype=np.float32)
        return rgb_hdr, alpha_mask, depth_buf

    all_verts = np.concatenate(v_chunks, axis=0)
    all_tris = np.concatenate(t_chunks, axis=0)
    all_ftypes = np.concatenate(f_chunks, axis=0)
    all_radial = np.concatenate(r_chunks, axis=0)
    all_depth_t = np.concatenate(d_chunks, axis=0)

    # 2. Vectorized smooth vertex normals (area-weighted accumulation per face type)
    v0 = all_verts[all_tris[:, 0]]
    v1 = all_verts[all_tris[:, 1]]
    v2 = all_verts[all_tris[:, 2]]

    cross_n = np.cross(v1 - v0, v2 - v0)
    tri_area = np.linalg.norm(cross_n, axis=-1, keepdims=True)
    n_vec = cross_n / np.maximum(tri_area, 1e-8)

    n_verts = all_verts.shape[0]
    v_norm_front = np.zeros((n_verts, 3), dtype=np.float32)
    v_norm_bevel = np.zeros((n_verts, 3), dtype=np.float32)
    v_norm_wall = np.zeros((n_verts, 3), dtype=np.float32)

    weighted_n = n_vec * np.maximum(tri_area, 1e-6)
    for k_idx in range(3):
        ti = all_tris[:, k_idx]
        m0 = all_ftypes == FACE_FRONT
        if np.any(m0):
            np.add.at(v_norm_front, ti[m0], weighted_n[m0])
        m1 = all_ftypes == FACE_BEVEL
        if np.any(m1):
            np.add.at(v_norm_bevel, ti[m1], weighted_n[m1])
        m2 = all_ftypes == FACE_WALL
        if np.any(m2):
            np.add.at(v_norm_wall, ti[m2], weighted_n[m2])

    v_norm_front = _normalize(v_norm_front)
    v_norm_bevel = _normalize(v_norm_bevel)
    v_norm_wall = _normalize(v_norm_wall)

    # 3. Per-vertex 3D HDR shading (zero extra geometry cost; barycentric-interpolated per pixel)
    l_dir = _normalize(np.asarray(light_dir, dtype=np.float32))
    core_pos = np.asarray(core_light_pos, dtype=np.float32)
    z_core = float(core_pos[2])

    view_v = _normalize(-all_verts)
    to_core_v = core_pos[None, :] - all_verts
    core_dist_xy = np.hypot(all_verts[:, 0] - core_pos[0], all_verts[:, 1] - core_pos[1])
    falloff = max(0.1, float(core_glow_falloff))
    core_prox = np.exp(-((core_dist_xy / (4.2 * falloff)) ** 1.35))
    z_prox = np.exp(-np.abs(all_verts[:, 2] - z_core) / 4.5)
    core_weight = np.clip(core_prox * (0.55 + 0.45 * z_prox), 0.0, 1.0)
    l_core_v = _normalize(to_core_v)

    h_dir = _normalize(l_dir[None, :] + view_v)
    h_core_v = _normalize(l_core_v + view_v)

    obs = np.asarray(obsidian_tint, dtype=np.float32)
    wall_c = np.asarray(wall_crimson_hdr, dtype=np.float32)
    bevel_c = np.asarray(bevel_hot_hdr, dtype=np.float32)
    sheen_c = np.array([0.42, 0.34, 0.40], dtype=np.float32)
    glint_c = np.array([2.65, 2.25, 2.45], dtype=np.float32)
    core_glint_c = np.array([0.85, 0.10, 0.16], dtype=np.float32)

    # Select vertex normal per triangle corner according to face_type
    t0, t1, t2 = all_tris[:, 0], all_tris[:, 1], all_tris[:, 2]
    n_v0 = np.empty_like(v0)
    n_v1 = np.empty_like(v1)
    n_v2 = np.empty_like(v2)

    for mask, v_norm_table in (
        (all_ftypes == FACE_FRONT, v_norm_front),
        (all_ftypes == FACE_BEVEL, v_norm_bevel),
        (all_ftypes == FACE_WALL, v_norm_wall),
    ):
        if np.any(mask):
            n_v0[mask] = v_norm_table[t0[mask]]
            n_v1[mask] = v_norm_table[t1[mask]]
            n_v2[mask] = v_norm_table[t2[mask]]

    # Compute vertex colors for all vertices per material class, then gather per triangle corner
    def _shade_vertices(n_v: np.ndarray, face_type: int) -> np.ndarray:
        ndv = np.sum(n_v * view_v, axis=1)
        n_cam = np.where((ndv < 0.0)[:, None], -n_v, n_v)
        ndv_abs = np.clip(np.abs(ndv), 0.0, 1.0)
        fres = (1.0 - ndv_abs) ** 2.4

        if face_type == FACE_FRONT:
            # Translucent dark obsidian-ruby glass gradient + subsurface core transmission + Blinn-Phong N·H^32
            diff = np.maximum(0.0, np.sum(n_cam * l_dir[None, :], axis=1))
            spec_32 = (np.maximum(0.0, np.sum(n_cam * h_dir, axis=1)) ** 32) * float(spec_gain)
            spec_core = (np.maximum(0.0, np.sum(n_cam * h_core_v, axis=1)) ** 24) * float(spec_gain)
            inner_t = np.clip(1.0 - all_radial, 0.0, 1.0)
            subsurface_amt = np.clip(0.18 + 0.27 * (0.55 * core_weight + 0.45 * inner_t) + 0.12 * fres, 0.18, 0.52)
            tip_fade = 1.0 - 0.55 * all_radial
            obsidian_grad = obs[None, :] * (0.55 + 0.65 * tip_fade[:, None] + 0.35 * diff[:, None])
            ruby_trans = wall_c[None, :] * (
                subsurface_amt * float(front_subsurface) * (0.35 + 0.65 * float(wall_gain))
            )[:, None]
            specular = (
                fres[:, None] * sheen_c[None, :] * float(spec_gain)
                + spec_32[:, None] * glint_c[None, :]
                + spec_core[:, None] * core_glint_c[None, :]
            ) * float(front_spec_scale)
            return obsidian_grad + ruby_trans + specular

        if face_type == FACE_BEVEL:
            # Razor-thin incandescent specular rim: hot rose-white near core, tapering to deep crimson at outer edge
            lit_d = np.maximum(0.0, np.sum(n_cam * l_dir[None, :], axis=1))
            lit_c = np.maximum(0.0, np.sum(n_v * l_core_v, axis=1))
            sp_d = np.maximum(0.0, np.sum(n_cam * h_dir, axis=1)) ** 22
            sp_c = np.maximum(0.0, np.sum(n_cam * h_core_v, axis=1)) ** 14
            rim_taper = np.clip(1.0 - 0.72 * all_radial, 0.22, 1.0)
            hot = np.clip(
                (0.24 * lit_d + 0.38 * lit_c + (0.95 * sp_d + 0.65 * sp_c) * float(spec_gain))
                * (0.45 + 0.55 * core_weight)
                * rim_taper,
                0.0,
                1.6,
            )
            deep_crimson = wall_c[None, :] * (0.14 + 0.22 * rim_taper[:, None]) + obs[None, :] * 0.65
            return (deep_crimson + hot[:, None] * bevel_c[None, :]) * float(bevel_gain)

        # FACE_WALL: depth-graded HDR blood-crimson internal refraction from front rim to back rim
        n_dot_core = np.sum(n_v * l_core_v, axis=1)
        depth_falloff = np.clip(1.0 - 0.68 * all_depth_t, 0.28, 1.0)
        core_mod = np.maximum(0.20, 0.35 + 0.65 * n_dot_core)
        out_shadow = np.clip(0.58 + 0.42 * n_dot_core, 0.28, 1.0)
        wall_glint = (np.maximum(0.0, np.sum(n_cam * h_core_v, axis=1)) ** 16) * 0.35 * depth_falloff
        front_rose_boost = (1.0 - all_depth_t) * (0.22 + 0.25 * core_weight)
        return (
            wall_c[None, :] * (core_mod * out_shadow * depth_falloff * float(wall_gain))[:, None]
            + bevel_c[None, :] * (front_rose_boost * 0.18 * float(wall_gain))[:, None]
            + obs[None, :] * ((1.0 - out_shadow * depth_falloff) * 1.45)[:, None]
            + bevel_c[None, :] * (wall_glint * float(wall_gain) * 0.25)[:, None]
        )

    vcol_front = _shade_vertices(v_norm_front, FACE_FRONT)
    vcol_bevel = _shade_vertices(v_norm_bevel, FACE_BEVEL)
    vcol_wall = _shade_vertices(v_norm_wall, FACE_WALL)

    c0 = np.empty((all_tris.shape[0], 3), dtype=np.float32)
    c1 = np.empty((all_tris.shape[0], 3), dtype=np.float32)
    c2 = np.empty((all_tris.shape[0], 3), dtype=np.float32)

    for mask, vcol_table in (
        (all_ftypes == FACE_FRONT, vcol_front),
        (all_ftypes == FACE_BEVEL, vcol_bevel),
        (all_ftypes == FACE_WALL, vcol_wall),
    ):
        if np.any(mask):
            c0[mask] = vcol_table[t0[mask]]
            c1[mask] = vcol_table[t1[mask]]
            c2[mask] = vcol_table[t2[mask]]

    # 4. Perspective projection + vectorized culling
    z0, z1, z2 = v0[:, 2], v1[:, 2], v2[:, 2]
    in_front = (z0 > 0.5) & (z1 > 0.5) & (z2 > 0.5)

    cx = width * 0.5
    cy = height * 0.5
    focal_s = FOCAL * (height / float(cfg.H))

    inv_z = 1.0 / np.maximum(all_verts[:, 2], 1e-4)
    sx = all_verts[:, 0] * focal_s * inv_z + cx
    sy = all_verts[:, 1] * focal_s * inv_z + cy

    x0, y0, iz0 = sx[t0], sy[t0], inv_z[t0]
    x1, y1, iz1 = sx[t1], sy[t1], inv_z[t1]
    x2, y2, iz2 = sx[t2], sy[t2], inv_z[t2]

    area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)

    bx0 = np.maximum(0, np.floor(np.minimum(np.minimum(x0, x1), x2)).astype(np.int32))
    bx1 = np.minimum(width, np.ceil(np.maximum(np.maximum(x0, x1), x2)).astype(np.int32))
    by0 = np.maximum(0, np.floor(np.minimum(np.minimum(y0, y1), y2)).astype(np.int32))
    by1 = np.minimum(height, np.ceil(np.maximum(np.maximum(y0, y1), y2)).astype(np.int32))

    keep = in_front & (np.abs(area) > 1e-3) & (bx1 > bx0) & (by1 > by0)
    if not np.any(keep):
        depth_buf = np.full((height, width), np.inf, dtype=np.float32)
        return rgb_hdr, alpha_mask, depth_buf

    x0, y0, iz0 = x0[keep], y0[keep], iz0[keep]
    x1, y1, iz1 = x1[keep], y1[keep], iz1[keep]
    x2, y2, iz2 = x2[keep], y2[keep], iz2[keep]
    area = area[keep]
    bx0, bx1, by0, by1 = bx0[keep], bx1[keep], by0[keep], by1[keep]
    c0, c1, c2 = c0[keep], c1[keep], c2[keep]
    ft_keep = all_ftypes[keep]

    # Flip negative-area 2D triangles so all rasterized triangles have positive area
    neg = area < 0.0
    if np.any(neg):
        x1_n, y1_n, iz1_n = x1[neg].copy(), y1[neg].copy(), iz1[neg].copy()
        x1[neg], y1[neg], iz1[neg] = x2[neg], y2[neg], iz2[neg]
        x2[neg], y2[neg], iz2[neg] = x1_n, y1_n, iz1_n
        c1_n = c1[neg].copy()
        c1[neg] = c2[neg]
        c2[neg] = c1_n
        area[neg] = -area[neg]

    inv_area = 1.0 / area
    px_coords = np.arange(width, dtype=np.float32) + 0.5
    py_coords = np.arange(height, dtype=np.float32) + 0.5

    # 5. Tight bounding-box separable barycentric Z-buffer rasterization with smooth vertex color interpolation
    x0_l, y0_l, iz0_l = x0.tolist(), y0.tolist(), iz0.tolist()
    x1_l, y1_l, iz1_l = x1.tolist(), y1.tolist(), iz1.tolist()
    x2_l, y2_l, iz2_l = x2.tolist(), y2.tolist(), iz2.tolist()
    area_l, inv_a_l = area.tolist(), inv_area.tolist()
    bx0_l, bx1_l, by0_l, by1_l = bx0.tolist(), bx1.tolist(), by0.tolist(), by1.tolist()
    c0_l, c1_l, c2_l = c0.tolist(), c1.tolist(), c2.tolist()
    ft_l = ft_keep.tolist()

    softness = max(0.0, float(edge_softness))

    for k in range(len(x0_l)):
        xa, ya, za = x0_l[k], y0_l[k], iz0_l[k]
        xb, yb, zb = x1_l[k], y1_l[k], iz1_l[k]
        xc, yc, zc = x2_l[k], y2_l[k], iz2_l[k]
        x_lo, x_hi, y_lo, y_hi = bx0_l[k], bx1_l[k], by0_l[k], by1_l[k]

        xs = px_coords[x_lo:x_hi]
        ys = py_coords[y_lo:y_hi]

        w0 = ((xc - xb) * (ys - yb))[:, None] - ((yc - yb) * (xs - xb))[None, :]
        w1 = ((xa - xc) * (ys - yc))[:, None] - ((ya - yc) * (xs - xc))[None, :]
        w2 = area_l[k] - w0 - w1

        inside = (w0 >= 0.0) & (w1 >= 0.0) & (w2 >= 0.0)
        if not np.any(inside):
            continue

        inv_a = inv_a_l[k]
        b0 = w0 * inv_a
        b1 = w1 * inv_a
        b2 = w2 * inv_a

        iz_px = zc + (w0 * (za - zc) + w1 * (zb - zc)) * inv_a
        z_slice = inv_zbuf[y_lo:y_hi, x_lo:x_hi]
        closer = inside & (iz_px > z_slice)
        if not np.any(closer):
            continue

        z_slice[closer] = iz_px[closer]

        ca = c0_l[k]
        cb = c1_l[k]
        cc = c2_l[k]

        b0_c = b0[closer][:, None]
        b1_c = b1[closer][:, None]
        b2_c = b2[closer][:, None]

        interp_rgb = (
            b0_c * np.asarray(ca, dtype=np.float32)
            + b1_c * np.asarray(cb, dtype=np.float32)
            + b2_c * np.asarray(cc, dtype=np.float32)
        )
        rgb_hdr[y_lo:y_hi, x_lo:x_hi][closer] = interp_rgb

        if softness > 0.0 and ft_l[k] == FACE_FRONT:
            edge_dist = np.minimum(np.minimum(b0[closer], b1[closer]), b2[closer])
            alpha_val = np.clip(0.72 + 0.28 * np.minimum(1.0, edge_dist / max(1e-4, softness * 0.25)), 0.0, 1.0)
        else:
            alpha_val = 1.0
        alpha_mask[y_lo:y_hi, x_lo:x_hi][closer] = alpha_val

    depth_buf = np.where(inv_zbuf > 0.0, 1.0 / np.maximum(inv_zbuf, 1e-12), np.inf).astype(np.float32)
    return rgb_hdr, alpha_mask, depth_buf

