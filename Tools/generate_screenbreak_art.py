import math
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 1600, 900
CX, CY = W * 0.5, H * 0.5
R_BH = H * 0.435
HORIZON_Y = H * 0.560
SEAM_Y0 = H * 0.5
SEAM_Y1 = H * 0.5
CLEAVE_ANG = math.atan2(SEAM_Y1 - SEAM_Y0, float(W))
FOCAL = 880.0


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def clampf(x, lo, hi):
    return lo if x < lo else (hi if x > hi else x)


def rot_matrix_xyz(rx, ry, rz):
    cx, sx = math.cos(rx), math.sin(rx)
    cy, sy = math.cos(ry), math.sin(ry)
    cz, sz = math.cos(rz), math.sin(rz)
    Rx = np.array([[1.0, 0.0, 0.0], [0.0, cx, -sx], [0.0, sx, cx]], dtype=np.float32)
    Ry = np.array([[cy, 0.0, sy], [0.0, 1.0, 0.0], [-sy, 0.0, cy]], dtype=np.float32)
    Rz = np.array([[cz, -sz, 0.0], [sz, cz, 0.0], [0.0, 0.0, 1.0]], dtype=np.float32)
    return Rz @ Ry @ Rx


def normalize3(v):
    n = math.sqrt(float(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])) + 1e-8
    return np.array([v[0] / n, v[1] / n, v[2] / n], dtype=np.float32)


def poly_area_signed(pts):
    a = 0.0
    n = len(pts)
    for i in range(n):
        x0, y0 = pts[i]
        x1, y1 = pts[(i + 1) % n]
        a += x0 * y1 - x1 * y0
    return 0.5 * a


def ensure_ccw(pts):
    return pts if poly_area_signed(pts) >= 0 else list(reversed(pts))


def shrink_polygon_clean(poly, gap):
    pts = ensure_ccw(poly)
    n = len(pts)
    lines = []
    for i in range(n):
        p0, p1 = pts[i], pts[(i + 1) % n]
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy)
        if L < 1e-4:
            continue
        nx, ny = -dy / L, dx / L
        g = gap[i] if isinstance(gap, (list, tuple)) else gap
        lines.append((p0[0] + nx * g, p0[1] + ny * g, dx / L, dy / L))
    if len(lines) < 3:
        return None
    out = []
    m = len(lines)
    for i in range(m):
        x1, y1, ux1, uy1 = lines[(i - 1) % m]
        x2, y2, ux2, uy2 = lines[i]
        det = ux1 * uy2 - uy1 * ux2
        if abs(det) < 1e-4:
            out.append((x2, y2))
        else:
            t = ((x2 - x1) * uy2 - (y2 - y1) * ux2) / det
            out.append((x1 + ux1 * t, y1 + uy1 * t))
    if poly_area_signed(out) <= 14.0:
        return None
    oxs = [p[0] for p in pts]
    oys = [p[1] for p in pts]
    pad = 120.0
    for px, py in out:
        if px < min(oxs) - pad or px > max(oxs) + pad or py < min(oys) - pad or py > max(oys) + pad:
            return None
    return out


def clip_polygon_halfplane(poly, px, py, nx, ny):
    if not poly:
        return []
    out = []
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        da = (a[0] - px) * nx + (a[1] - py) * ny
        db = (b[0] - px) * nx + (b[1] - py) * ny
        if da >= 0.0:
            out.append(a)
            if db < 0.0:
                t = da / (da - db + 1e-9)
                out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        elif db >= 0.0:
            t = da / (da - db + 1e-9)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out if len(out) >= 3 else []


def bsp_shatter_polygon(poly, target_count, rng, min_area=420.0, gap_range=(2.2, 6.2), preferred_angles=None):
    pieces = [ensure_ccw(poly)]
    attempts = 0
    while len(pieces) < target_count and attempts < target_count * 12:
        attempts += 1
        areas = [max(0.0, poly_area_signed(p)) for p in pieces]
        idx = max(range(len(pieces)), key=lambda i: areas[i] * rng.uniform(0.55, 1.35))
        if areas[idx] < min_area * 2.1:
            break
        target = pieces[idx]
        xs = [p[0] for p in target]
        ys = [p[1] for p in target]
        cx_p = sum(xs) / len(target)
        cy_p = sum(ys) / len(target)
        span_x = max(xs) - min(xs)
        span_y = max(ys) - min(ys)

        if preferred_angles is not None and rng.random() < 0.60:
            cut_a = rng.choice(preferred_angles) + rng.uniform(-0.32, 0.32)
        else:
            long_a = math.atan2(span_y, span_x) if span_x > 1e-3 else 0.0
            cut_a = long_a + math.pi * 0.5 + rng.uniform(-0.75, 0.75)

        nx, ny = math.cos(cut_a), math.sin(cut_a)
        jitter = rng.uniform(-0.18, 0.18) * math.hypot(span_x, span_y)
        px = cx_p + nx * jitter
        py = cy_p + ny * jitter

        gap = rng.uniform(gap_range[0], gap_range[1]) * 0.5
        p_pos = clip_polygon_halfplane(target, px + nx * gap, py + ny * gap, nx, ny)
        p_neg = clip_polygon_halfplane(target, px - nx * gap, py - ny * gap, -nx, -ny)

        if p_pos and p_neg and poly_area_signed(p_pos) >= min_area and poly_area_signed(p_neg) >= min_area:
            pieces.pop(idx)
            pieces.append(ensure_ccw(p_pos))
            pieces.append(ensure_ccw(p_neg))

    return pieces


def sample_bilinear(img, u, v):
    h, w, _ = img.shape
    u = np.clip(u, 0.0, float(w - 1) - 1e-3)
    v = np.clip(v, 0.0, float(h - 1) - 1e-3)
    x0 = np.floor(u).astype(np.int32)
    y0 = np.floor(v).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    fx = (u - x0)[:, :, None]
    fy = (v - y0)[:, :, None]
    return (
        (img[y0, x0] * (1.0 - fx) + img[y0, x1] * fx) * (1.0 - fy)
        + (img[y1, x0] * (1.0 - fx) + img[y1, x1] * fx) * fy
    )


def eval_cubic_bezier(p0, p1, p2, p3, n_samples=12):
    pts = []
    for i in range(n_samples):
        t = i / float(n_samples - 1)
        mt = 1.0 - t
        x = mt * mt * mt * p0[0] + 3.0 * mt * mt * t * p1[0] + 3.0 * mt * t * t * p2[0] + t * t * t * p3[0]
        y = mt * mt * mt * p0[1] + 3.0 * mt * mt * t * p1[1] + 3.0 * mt * t * t * p2[1] + t * t * t * p3[1]
        pts.append((x, y))
    return pts


def rasterize_poly_mask(poly, w, h, ss=2):
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    minx = max(0, int(math.floor(min(xs))) - 1)
    maxx = min(w - 1, int(math.ceil(max(xs))) + 1)
    miny = max(0, int(math.floor(min(ys))) - 1)
    maxy = min(h - 1, int(math.ceil(max(ys))) + 1)
    if minx >= maxx or miny >= maxy:
        return None
    bw = maxx - minx + 1
    bh = maxy - miny + 1
    im = Image.new("L", (bw * ss, bh * ss), 0)
    pts_local = [((p[0] - minx) * ss, (p[1] - miny) * ss) for p in poly]
    ImageDraw.Draw(im).polygon(pts_local, fill=255)
    if ss > 1:
        im = im.resize((bw, bh), Image.Resampling.BILINEAR)
    mask = np.array(im, dtype=np.float32) / 255.0
    return minx, miny, maxx, maxy, mask


class HardFaceted3DCrystalRenderer:
    """
    v27 WARM SCARLET-RUBY INTERLOCKING 3D CRYSTAL RENDERER:
    - Warmer incandescent scarlet-crimson palette (zero cool magenta-purple cast) + lifted internal ruby glow
    - BSP-interlocking 3D obsidian-ruby monoliths & crisp planar bevels
    - Tight anisotropic ring-intersection streaks preserving every 3D crystal facet
    - Dual-source grounded crimson ambient water bounce (overhead mirror reflection + local lower-web scarlet bounce!)
    """

    def __init__(self, base_rgb, bg_lum_map, cx, cy, r_bh, focal=FOCAL):
        self.h, self.w, _ = base_rgb.shape
        self.cx = cx
        self.cy = cy
        self.r_bh = r_bh
        self.focal = focal
        self.color = base_rgb.astype(np.float32).copy()
        self.bg_lum = bg_lum_map.astype(np.float32)
        self.fire = np.zeros((self.h, self.w, 3), dtype=np.float32)
        self.halation = np.zeros((self.h, self.w, 3), dtype=np.float32)
        self.light_dir = normalize3((-0.38, -0.74, -0.55))
        self.light_dir2 = normalize3((0.68, -0.22, -0.70))
        self.prisms = []
        self.coverage = np.zeros((self.h, self.w), dtype=np.float32)

    def project(self, p3):
        dz = max(60.0, self.focal + float(p3[2]))
        s = self.focal / dz
        return (self.cx + (float(p3[0]) - self.cx) * s, self.cy + (float(p3[1]) - self.cy) * s, dz)

    def _draw_hard_facet_quad(
        self,
        poly_2d,
        wn,
        crimson_t,
        opacity,
        backlit_gain,
        lip_edge_idx=None,
        lip_fire=0.0,
        halation_w=0.22,
        is_obsidian_face=False,
        z_depth_grad=None,
        highlight_all_catching=False,
    ):
        res = rasterize_poly_mask(poly_2d, self.w, self.h, ss=2)
        if res is None:
            return
        minx, miny, maxx, maxy, cov = res
        if not np.any(cov > 0.01):
            return

        yy, xx = np.mgrid[miny:maxy + 1, minx:maxx + 1].astype(np.float32)
        coverage = self.coverage[miny:maxy + 1, minx:maxx + 1]
        self.coverage[miny:maxy + 1, minx:maxx + 1] = np.maximum(coverage, cov * opacity)
        dst = self.color[miny:maxy + 1, minx:maxx + 1]
        lum = self.bg_lum[miny:maxy + 1, minx:maxx + 1]

        l1 = max(0.0, float(np.dot(wn, self.light_dir)))
        l2 = max(0.0, float(np.dot(wn, self.light_dir2)))
        ndotv = abs(float(wn[2]))
        fresnel = (1.0 - ndotv) ** 1.35

        plane_lit = clampf(0.24 + 0.94 * l1 + 0.62 * l2 + 0.34 * fresnel, 0.16, 1.62)
        cx_p = sum(p[0] for p in poly_2d) / len(poly_2d)
        cy_p = sum(p[1] for p in poly_2d) / len(poly_2d)
        rad_p = max(10.0, max(math.hypot(p[0] - cx_p, p[1] - cy_p) for p in poly_2d))
        g_lin = np.clip(0.82 + 0.36 * (((xx - cx_p) * float(wn[0]) + (yy - cy_p) * float(wn[1])) / rad_p), 0.58, 1.28)
        if z_depth_grad is not None and len(poly_2d) >= 4:
            p0, p1, p2, p3 = poly_2d[0], poly_2d[1], poly_2d[2], poly_2d[3]
            fx, fy = 0.5 * (p0[0] + p1[0]), 0.5 * (p0[1] + p1[1])
            bx, by = 0.5 * (p2[0] + p3[0]), 0.5 * (p2[1] + p3[1])
            vx, vy = bx - fx, by - fy
            v2 = vx * vx + vy * vy + 1e-5
            uz = np.clip(((xx - fx) * vx + (yy - fy) * vy) / v2, 0.0, 1.0)
        else:
            uz = np.full_like(cov, 0.5)

        ct = clampf(crimson_t, 0.0, 1.0)
        if is_obsidian_face:
            # Warmer smoked obsidian-garnet with lifted internal ruby subsurface energy!
            obs_col = np.array([22.0 + 54.0 * plane_lit * ct, 3.5 + 7.5 * plane_lit, 4.5 + 8.0 * plane_lit], dtype=np.float32)
            spec_warm = max(0.0, plane_lit - 0.94) * 58.0
            facet_rgb = np.clip(obs_col[None, None, :] * g_lin[:, :, None] + spec_warm, 0.0, 255.0)
            backlit = np.clip((lum - 0.42) * 1.55, 0.0, 1.15) * backlit_gain * 0.58 * ct
            trans_tint = np.array([0.66, 0.14, 0.14], dtype=np.float32)
            a_eff = cov * clampf(opacity, 0.72, 0.94)
        else:
            # Warmer incandescent scarlet-ruby crystal bevels (shifted away from cool magenta-pink!)
            c_front = np.array([255.0, 92.0, 74.0], dtype=np.float32) * ct + np.array([226.0, 24.0, 24.0], dtype=np.float32) * (1.0 - ct)
            c_mid = np.array([242.0, 20.0, 22.0], dtype=np.float32) * ct + np.array([15.0, 3.0, 4.5], dtype=np.float32) * (1.0 - ct)
            c_back = np.array([86.0, 5.5, 8.0], dtype=np.float32) * ct + np.array([7.0, 2.5, 3.5], dtype=np.float32) * (1.0 - ct)
            uz3 = uz[:, :, None]
            base_c = np.where(
                uz3 < 0.28,
                c_front[None, None, :] * (1.0 - uz3 / 0.28) + c_mid[None, None, :] * (uz3 / 0.28),
                c_mid[None, None, :] * (1.0 - (uz3 - 0.28) / 0.72) + c_back[None, None, :] * ((uz3 - 0.28) / 0.72),
            )
            facet_rgb = np.clip(base_c * (plane_lit * g_lin)[:, :, None], 0.0, 255.0)
            backlit = np.clip((lum - 0.30) * 1.72, 0.0, 1.32) * backlit_gain * (0.48 + 0.52 * (1.0 - uz)) * ct
            trans_tint = np.array([0.98, 0.22 + 0.26 * ct, 0.20 + 0.24 * ct], dtype=np.float32)
            a_eff = cov * np.clip(opacity * (0.76 + 0.24 * (1.0 - uz)) * (1.0 - 0.22 * np.clip(backlit, 0.0, 1.0)), 0.36, 0.94)

        transmitted = dst * trans_tint[None, None, :]
        backlit_rgb = np.stack(
            [
                backlit * 255.0,
                backlit * (56.0 + 148.0 * np.clip(backlit - 0.32, 0.0, 1.0)),
                backlit * (52.0 + 145.0 * np.clip(backlit - 0.32, 0.0, 1.0)),
            ],
            axis=-1,
        )

        a3 = a_eff[:, :, None]
        composed = np.clip(
            dst * (1.0 - cov[:, :, None])
            + (transmitted * (1.0 - a3 * 0.78) + facet_rgb * a3 + backlit_rgb * (0.52 * cov[:, :, None])) * cov[:, :, None],
            0.0,
            255.0,
        )
        self.color[miny:maxy + 1, minx:maxx + 1] = composed

        edges_to_fire = []
        if lip_edge_idx is not None and lip_fire > 0.05 and (plane_lit > 0.56 or lip_fire > 0.85):
            edges_to_fire.append((lip_edge_idx, lip_fire))
        if highlight_all_catching and lip_fire > 0.05:
            n_e = len(poly_2d)
            for ei in range(n_e):
                if ei == lip_edge_idx:
                    continue
                p0, p1 = poly_2d[ei], poly_2d[(ei + 1) % n_e]
                ex, ey = p1[0] - p0[0], p1[1] - p0[1]
                eL = math.hypot(ex, ey) + 1e-6
                d = (-ey / eL) * float(self.light_dir[0]) + (ex / eL) * float(self.light_dir[1])
                if d > 0.35:
                    edges_to_fire.append((ei, lip_fire * d * 0.84))

        for (ei, lf) in edges_to_fire:
            p0 = poly_2d[ei % len(poly_2d)]
            p1 = poly_2d[(ei + 1) % len(poly_2d)]
            ex, ey = p1[0] - p0[0], p1[1] - p0[1]
            eL = math.hypot(ex, ey) + 1e-6
            t_p = np.clip(((xx - p0[0]) * ex + (yy - p0[1]) * ey) / (eL * eL), 0.0, 1.0)
            d_e = np.sqrt((xx - (p0[0] + ex * t_p)) ** 2 + (yy - (p0[1] + ey * t_p)) ** 2)
            catch_scale = lf * clampf((plane_lit - 0.38) * 1.25, 0.30, 1.30) * clampf(ct * 1.15 + 0.14, 0.0, 1.0)
            rim = np.exp(-((d_e / 2.2) ** 1.55)) * cov * catch_scale
            hot = np.exp(-((d_e / 1.05) ** 1.65)) * cov * catch_scale
            # Warmer incandescent scarlet-to-white bevel rim (less cool pink!)
            fire_add = np.stack(
                [
                    rim * 255.0,
                    rim * 58.0 + hot * 195.0,
                    rim * 52.0 + hot * 190.0,
                ],
                axis=-1,
            )
            self.fire[miny:maxy + 1, minx:maxx + 1] = np.maximum(self.fire[miny:maxy + 1, minx:maxx + 1], fire_add)
            self.color[miny:maxy + 1, minx:maxx + 1] = np.clip(
                self.color[miny:maxy + 1, minx:maxx + 1] + fire_add * 0.80, 0.0, 255.0
            )

        if np.any(backlit > 0.08):
            self.fire[miny:maxy + 1, minx:maxx + 1] = np.maximum(
                self.fire[miny:maxy + 1, minx:maxx + 1], backlit_rgb * (0.48 * cov[:, :, None])
            )
        if halation_w > 0.01 and ct > 0.25:
            h_w = (cov * halation_w * ct * (0.45 + 0.72 * lum))[:, :, None]
            self.halation[miny:maxy + 1, minx:maxx + 1] += np.array([255.0, 22.0, 24.0], dtype=np.float32)[None, None, :] * h_w

    def add_3d_faceted_shard(
        self,
        front_poly_2d,
        thickness,
        rot_xyz,
        trans_xyz,
        bevel_flare=-4.0,
        crimson_t=1.0,
        front_obsidian=True,
        front_opacity=0.86,
        wall_opacity=0.76,
        backlit_gain=1.34,
        lip_fire=0.98,
        halation_w=0.22,
    ):
        pts_f = ensure_ccw(front_poly_2d)
        n = len(pts_f)
        if n < 3:
            return
        pts_b = shrink_polygon_clean(pts_f, bevel_flare)
        if pts_b is None or len(pts_b) != n:
            pts_b = pts_f

        cx_p = sum(p[0] for p in pts_f) / n
        cy_p = sum(p[1] for p in pts_f) / n
        R = rot_matrix_xyz(*rot_xyz)
        tx, ty, tz = trans_xyz

        front_3d, back_3d, front_2d, back_2d = [], [], [], []
        z_sum = 0.0
        for i in range(n):
            vf = R @ np.array([pts_f[i][0] - cx_p, pts_f[i][1] - cy_p, 0.0], dtype=np.float32)
            vb = R @ np.array([pts_b[i][0] - cx_p, pts_b[i][1] - cy_p, thickness], dtype=np.float32)
            wf = np.array([cx_p + vf[0] + tx, cy_p + vf[1] + ty, vf[2] + tz], dtype=np.float32)
            wb = np.array([cx_p + vb[0] + tx, cy_p + vb[1] + ty, vb[2] + tz], dtype=np.float32)
            front_3d.append(wf)
            back_3d.append(wb)
            pf = self.project(wf)
            pb = self.project(wb)
            front_2d.append((pf[0], pf[1]))
            back_2d.append((pb[0], pb[1]))
            z_sum += pf[2]

        n_front = normalize3(R @ np.array([0.0, 0.0, -1.0], dtype=np.float32))
        self.prisms.append(
            (
                z_sum / float(n),
                front_3d, back_3d, front_2d, back_2d, n_front,
                cx_p + tx, cy_p + ty, tz,
                crimson_t, front_obsidian, front_opacity, wall_opacity, backlit_gain, lip_fire, halation_w,
            )
        )

    def render_all_prisms(self):
        self.prisms.sort(key=lambda p: p[0], reverse=True)
        for (
            _z_avg,
            front_3d, back_3d, front_2d, back_2d, n_front,
            cx_w, cy_w, cz_w,
            crimson_t, front_obsidian, front_opacity, wall_opacity, backlit_gain, lip_fire, halation_w,
        ) in self.prisms:
            n = len(front_3d)
            wall_items = []
            for i in range(n):
                j = (i + 1) % n
                f0, f1 = front_3d[i], front_3d[j]
                b0, b1 = back_3d[i], back_3d[j]
                wn = normalize3(np.cross(f1 - f0, b0 - f0))
                mid = 0.5 * (f0 + f1) - np.array([cx_w, cy_w, cz_w], dtype=np.float32)
                if float(np.dot(wn, mid)) < 0.0:
                    wn = -wn
                z_w = 0.25 * (float(f0[2]) + float(f1[2]) + float(b0[2]) + float(b1[2]))
                wall_items.append((z_w, [front_2d[i], front_2d[j], back_2d[j], back_2d[i]], wn))
            wall_items.sort(key=lambda x: x[0], reverse=True)
            for (_zw, quad, wn) in wall_items:
                self._draw_hard_facet_quad(
                    quad, wn,
                    crimson_t=crimson_t, opacity=wall_opacity, backlit_gain=backlit_gain,
                    lip_edge_idx=0, lip_fire=lip_fire, halation_w=halation_w,
                    is_obsidian_face=False, z_depth_grad=True,
                )

            best_edge = 0
            best_dot = -1e9
            for i in range(n):
                j = (i + 1) % n
                ex, ey = front_2d[j][0] - front_2d[i][0], front_2d[j][1] - front_2d[i][1]
                eL = math.hypot(ex, ey) + 1e-6
                d = (-ey / eL) * float(self.light_dir[0]) + (ex / eL) * float(self.light_dir[1])
                if d > best_dot:
                    best_dot = d
                    best_edge = i
            self._draw_hard_facet_quad(
                front_2d, n_front,
                crimson_t=crimson_t, opacity=front_opacity, backlit_gain=backlit_gain,
                lip_edge_idx=best_edge if best_dot > 0.18 else None,
                lip_fire=lip_fire * 0.80, halation_w=halation_w * 0.55,
                is_obsidian_face=front_obsidian, z_depth_grad=None,
                highlight_all_catching=True,
            )

    def add_kinked_faceted_river(self, pts_2d, half_widths, crimson_profile, lit_side=1.0, fire_boost=1.0, halation_w=0.20):
        n = len(pts_2d)
        if n < 2:
            return
        seg_normals = []
        for i in range(n - 1):
            dx, dy = pts_2d[i + 1][0] - pts_2d[i][0], pts_2d[i + 1][1] - pts_2d[i][1]
            L = math.hypot(dx, dy) + 1e-6
            seg_normals.append((-dy / L, dx / L))
        v_normals = []
        for i in range(n):
            if i == 0:
                v_normals.append(seg_normals[0])
            elif i == n - 1:
                v_normals.append(seg_normals[-1])
            else:
                nx, ny = seg_normals[i - 1][0] + seg_normals[i][0], seg_normals[i - 1][1] + seg_normals[i][1]
                L = math.hypot(nx, ny) + 1e-6
                v_normals.append((nx / L, ny / L))

        for i in range(n - 1):
            p0, p1 = pts_2d[i], pts_2d[i + 1]
            n0, n1 = v_normals[i], v_normals[i + 1]
            hw0, hw1 = half_widths[i], half_widths[i + 1]
            if hw0 < 0.45 and hw1 < 0.45:
                continue
            ct = 0.5 * (crimson_profile[i] + crimson_profile[i + 1])
            lit_ratio = 0.36 + 0.38 * ct
            obs_ratio = 1.0 - lit_ratio * 0.44
            snx, sny = seg_normals[i]
            wn_lit = normalize3((snx * lit_side * 0.80, sny * lit_side * 0.80, -0.60))
            wn_obs = normalize3((-snx * lit_side * 0.72, -sny * lit_side * 0.72, -0.68))

            q_obs = [
                p0, p1,
                (p1[0] - n1[0] * lit_side * hw1 * obs_ratio, p1[1] - n1[1] * lit_side * hw1 * obs_ratio),
                (p0[0] - n0[0] * lit_side * hw0 * obs_ratio, p0[1] - n0[1] * lit_side * hw0 * obs_ratio),
            ]
            self._draw_hard_facet_quad(
                q_obs, wn_obs,
                crimson_t=ct * 0.45, opacity=0.92 if ct < 0.55 else 0.78,
                backlit_gain=0.98, lip_edge_idx=None, lip_fire=0.0,
                halation_w=halation_w * 0.26, is_obsidian_face=(ct < 0.65), z_depth_grad=True,
            )
            q_lit = [
                p0, p1,
                (p1[0] + n1[0] * lit_side * hw1 * lit_ratio * 1.40, p1[1] + n1[1] * lit_side * hw1 * lit_ratio * 1.40),
                (p0[0] + n0[0] * lit_side * hw0 * lit_ratio * 1.40, p0[1] + n0[1] * lit_side * hw0 * lit_ratio * 1.40),
            ]
            self._draw_hard_facet_quad(
                q_lit, wn_lit,
                crimson_t=clampf(ct * 1.18 + 0.22, 0.26, 1.0),
                opacity=0.66 if ct > 0.45 else 0.88, backlit_gain=1.42,
                lip_edge_idx=0, lip_fire=(0.62 + 0.60 * ct) * fire_boost,
                halation_w=halation_w, is_obsidian_face=False, z_depth_grad=True,
            )

    def add_anisotropic_streak(self, x0, y0, angle_rad, rx, ry, intensity=1.0):
        ca, sa = math.cos(angle_rad), math.sin(angle_rad)
        rad = int(math.ceil(max(rx, ry) * 2.4))
        minx, maxx = max(0, int(x0) - rad), min(self.w - 1, int(x0) + rad)
        miny, maxy = max(0, int(y0) - rad), min(self.h - 1, int(y0) + rad)
        if minx >= maxx or miny >= maxy:
            return
        yy, xx = np.mgrid[miny:maxy + 1, minx:maxx + 1].astype(np.float32)
        dx, dy = xx - x0, yy - y0
        al = (dx * ca + dy * sa) / max(1.0, rx)
        pe = (-dx * sa + dy * ca) / max(1.0, ry)
        core = np.exp(-(al * al * 1.4 + pe * pe * 4.5)) * intensity
        sheen = np.exp(-(al * al * 0.45 + pe * pe * 1.1)) * intensity
        # Warmer incandescent scarlet-to-white anisotropic streak
        add_c = np.stack(
            [
                core * 215.0 + sheen * 128.0,
                core * 150.0 + sheen * 24.0,
                core * 142.0 + sheen * 22.0,
            ],
            axis=-1,
        )
        self.fire[miny:maxy + 1, minx:maxx + 1] += add_c * 0.72
        self.color[miny:maxy + 1, minx:maxx + 1] = np.clip(
            self.color[miny:maxy + 1, minx:maxx + 1] + add_c * 0.42, 0.0, 255.0
        )

    def add_ember_spark(self, x, y, radius, stretch_ang=None, stretch=1.0, strength=1.0):
        """Visible full-frame glowing scarlet-white ember sparks & water-skimming bright flecks."""
        r_max = radius * max(1.0, stretch)
        r_i = max(3, int(math.ceil(r_max * 2.8)))
        minx, maxx = max(0, int(x) - r_i), min(self.w - 1, int(x) + r_i)
        miny, maxy = max(0, int(y) - r_i), min(self.h - 1, int(y) + r_i)
        if minx >= maxx or miny >= maxy:
            return
        yy, xx = np.mgrid[miny:maxy + 1, minx:maxx + 1].astype(np.float32)
        dx, dy = xx - x, yy - y
        if stretch_ang is not None and stretch > 1.05:
            ca, sa = math.cos(stretch_ang), math.sin(stretch_ang)
            al = (dx * ca + dy * sa) / max(1.0, radius * stretch)
            pe = (-dx * sa + dy * ca) / max(0.8, radius)
            d2 = al * al + pe * pe
        else:
            d2 = (dx * dx + dy * dy) / max(0.9, radius * radius)
        g = np.exp(-d2 * 1.35) * strength
        c = np.exp(-d2 * 4.2) * strength
        add = np.stack([g * 255.0, g * 46.0 + c * 210.0, g * 38.0 + c * 195.0], axis=-1)
        self.color[miny:maxy + 1, minx:maxx + 1] = np.clip(self.color[miny:maxy + 1, minx:maxx + 1] + add, 0.0, 255.0)
        self.fire[miny:maxy + 1, minx:maxx + 1] += add * 0.90

    def finalize(self, tight_w=0.48, mid_w=0.28, halation_w=0.28, wide_halation_radius=62.0):
        fire_u8 = np.clip(self.fire, 0.0, 255.0).astype(np.uint8)
        fire_im = Image.fromarray(fire_u8)
        b_tight = np.array(fire_im.filter(ImageFilter.GaussianBlur(radius=2.6)), dtype=np.float32)
        b_mid = np.array(fire_im.filter(ImageFilter.GaussianBlur(radius=10.5)), dtype=np.float32)

        hal_u8 = np.clip(self.halation, 0.0, 255.0).astype(np.uint8)
        hal_small = Image.fromarray(hal_u8).resize((self.w // 4, self.h // 4), Image.Resampling.BILINEAR)
        hal_blur = hal_small.filter(ImageFilter.GaussianBlur(radius=wide_halation_radius * 0.25))
        b_hal = np.array(hal_blur.resize((self.w, self.h), Image.Resampling.BILINEAR), dtype=np.float32)

        out = np.clip(self.color + b_tight * tight_w + b_mid * mid_w + b_hal * halation_w, 0.0, 255.0)
        alpha = np.maximum(self.coverage, np.max(out, axis=2) / 255.0)
        alpha = np.clip(alpha, 0, 1)
        rgb = np.divide(out, alpha[:, :, None], out=np.zeros_like(out), where=alpha[:, :, None] > 0)
        rgba = np.dstack((np.clip(rgb, 0, 255), alpha * 255)).astype(np.uint8)
        rgba[rgba[:, :, 3] == 0, :3] = 0
        return Image.fromarray(rgba, mode="RGBA")


# =============================================================================
# 1) SPLIT SEAM (12.30s) — v27 LOCKED TAUT SLASH + WARM SCARLET BOUNCE ON OUTER-RIGHT WATER
# =============================================================================
def build_split_seam_v27(seed=42):
    rng = random.Random(seed)
    bg = np.zeros((H, W, 3), dtype=np.float32)

    ca, sa = math.cos(CLEAVE_ANG), math.sin(CLEAVE_ANG)
    nx, ny = -sa, ca

    def seam_center_y(x_val):
        return SEAM_Y0 + (SEAM_Y1 - SEAM_Y0) * (x_val / float(W))

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    seam_y_row = SEAM_Y0 + (SEAM_Y1 - SEAM_Y0) * (np.arange(W, dtype=np.float32) / float(W))
    above = yy < seam_y_row[None, :]

    bg_top = sample_bilinear(bg, xx - 50.0, yy + 24.0)
    bg_bot = sample_bilinear(bg, xx + 18.0, yy - 12.0)
    sheared_bg = np.where(above[:, :, None], bg_top, bg_bot)
    bg_lum = (0.30 * sheared_bg[:, :, 0] + 0.59 * sheared_bg[:, :, 1] + 0.11 * sheared_bg[:, :, 2]) / 255.0

    n_knots = 36
    upper_lip, lower_lip = [], []
    for i in range(n_knots):
        t = -0.02 + 1.04 * (i / float(n_knots - 1))
        x_k = W * t
        y_k = seam_center_y(x_k) + rng.uniform(-1.8, 1.8)
        rt = clampf(t, 0.0, 1.0)
        hw = (6.6 + 5.2 * (rt ** 1.05)) * rng.uniform(0.84, 1.16)
        ux, uy = x_k - nx * hw, y_k - ny * hw
        lx, ly = x_k + nx * hw, y_k + ny * hw

        if i in (4, 9, 14, 19, 24, 29):
            notch = rng.uniform(5.0, 11.5) * (0.65 + 0.55 * rt)
            upper_lip.append((ux - ca * 3.5, uy - sa * 3.5))
            upper_lip.append((ux - nx * notch, uy - ny * notch))
        else:
            upper_lip.append((ux, uy))

        if i in (6, 11, 16, 21, 26, 31):
            notch = rng.uniform(4.5, 10.5) * (0.65 + 0.55 * rt)
            lower_lip.append((lx - ca * 3.5, ly - sa * 3.5))
            lower_lip.append((lx + nx * notch, ly + ny * notch))
        else:
            lower_lip.append((lx, ly))

    cleft_poly = upper_lip + list(reversed(lower_lip))
    ss = 2
    rev_im = Image.new("L", (W * ss, H * ss), 0)
    ImageDraw.Draw(rev_im).polygon([(p[0] * ss, p[1] * ss) for p in cleft_poly], fill=255)
    rev_mask = np.array(rev_im.resize((W, H), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0

    global seam_reveal
    seam_reveal = rev_im.resize((W, H), Image.Resampling.BILINEAR)
    canvas = np.zeros_like(bg)
    r3d = HardFaceted3DCrystalRenderer(canvas, bg_lum, CX, CY, R_BH)

    for lip, sign in ((upper_lip, -1.0), (lower_lip, 1.0)):
        for i in range(len(lip) - 1):
            p0, p1 = lip[i], lip[i + 1]
            rt = clampf(0.5 * (p0[0] + p1[0]) / float(W), 0.0, 1.0)
            bw0 = (8.5 + 16.5 * (rt ** 1.15)) * (1.14 if sign < 0 else 0.90) * rng.uniform(0.80, 1.25)
            bw1 = (8.5 + 16.5 * (rt ** 1.15)) * (1.14 if sign < 0 else 0.90) * rng.uniform(0.80, 1.25)
            skew = rng.uniform(-7.0, 10.0)
            o0 = (p0[0] + nx * sign * bw0 + ca * skew * 0.4, p0[1] + ny * sign * bw0 + sa * skew * 0.4)
            o1 = (p1[0] + nx * sign * bw1 + ca * skew, p1[1] + ny * sign * bw1 + sa * skew)
            wn = normalize3((nx * sign * 0.72, ny * sign * 0.72, -0.68))
            r3d._draw_hard_facet_quad(
                [p0, p1, o1, o0], wn,
                crimson_t=1.0, opacity=0.68 + 0.14 * rt,
                backlit_gain=1.44, lip_edge_idx=0, lip_fire=1.28,
                halation_w=0.38, is_obsidian_face=False, z_depth_grad=True,
            )

    for side_s in (-1.0, 1.0):
        crackle_pts, crackle_ws, crackle_cs = [], [], []
        for k in range(34):
            t = 0.02 + 0.96 * (k / 33.0)
            xk = W * t
            yk = seam_center_y(xk) + side_s * (7.0 + 5.0 * t + rng.uniform(-3.0, 4.0))
            crackle_pts.append((xk, yk))
            crackle_ws.append(rng.uniform(1.8, 4.2) * (0.8 + 0.4 * t))
            crackle_cs.append(1.0)
        r3d.add_kinked_faceted_river(crackle_pts, crackle_ws, crackle_cs, lit_side=side_s, fire_boost=1.35, halation_w=0.22)

    for side_s, y_band_lo, y_band_hi, n_slabs in [(-1.0, 12.0, 62.0, 9), (1.0, 12.0, 52.0, 8)]:
        top_edge, bot_edge = [], []
        for k in range(7):
            tx = 0.44 + 0.60 * (k / 6.0)
            sx = W * tx
            sy0 = seam_center_y(sx)
            h_in = y_band_lo * (0.65 + 0.55 * (k / 6.0))
            h_out = y_band_hi * (0.38 + 0.85 * (k / 6.0)) * rng.uniform(0.76, 1.25)
            top_edge.append((sx + nx * side_s * h_in, sy0 + ny * side_s * h_in))
            bot_edge.append((sx + nx * side_s * h_out, sy0 + ny * side_s * h_out))
        band_poly = top_edge + list(reversed(bot_edge))
        slabs = bsp_shatter_polygon(
            band_poly, target_count=n_slabs, rng=rng, min_area=380.0,
            gap_range=(3.2, 7.5), preferred_angles=[CLEAVE_ANG + 0.55, CLEAVE_ANG - 0.65, CLEAVE_ANG + 1.25],
        )
        for s_i, slab in enumerate(slabs):
            if rng.random() < 0.14:
                continue
            r3d.add_3d_faceted_shard(
                slab, thickness=rng.uniform(26.0, 52.0),
                rot_xyz=(math.radians(rng.uniform(-18, 18)), math.radians(rng.uniform(-16, 16)), 0.0),
                trans_xyz=(nx * side_s * rng.uniform(1.0, 7.0), ny * side_s * rng.uniform(1.0, 7.0), rng.uniform(-44.0, -12.0)),
                bevel_flare=-3.5, crimson_t=0.96,
                front_obsidian=(s_i % 3 != 0),
                front_opacity=0.88 if (s_i % 3 != 0) else 0.56,
                wall_opacity=0.76, backlit_gain=1.36, lip_fire=1.08, halation_w=0.24,
            )

    for (ts, perp, L_s, W_s, rot_d) in [
        (0.16, -24.0, 22.0,  9.0, -18.0),
        (0.32,  26.0, 20.0,  8.0,  22.0),
        (0.58, -58.0, 52.0, 32.0, -24.0),
        (0.68,  46.0, 36.0, 18.0,  16.0),
        (0.79, -56.0, 44.0, 22.0, -20.0),
        (0.88,  48.0, 40.0, 20.0,  24.0),
        (0.95, -46.0, 48.0, 24.0, -14.0),
        (0.48, -38.0, 16.0,  5.5, -30.0),
        (0.64, -76.0, 18.0,  6.5,  14.0),
        (0.75,  62.0, 16.0,  6.0, -26.0),
        (0.84, -74.0, 20.0,  7.0,  22.0),
        (0.92,  60.0, 18.0,  6.5, -18.0),
    ]:
        xc = W * ts + nx * perp
        yc = seam_center_y(W * ts) + ny * perp
        a = CLEAVE_ANG + math.radians(rot_d)
        cs, ss_a = math.cos(a), math.sin(a)
        pts = [
            (xc - cs * L_s * 0.58 - ss_a * W_s * 0.20, yc - ss_a * L_s * 0.58 + cs * W_s * 0.20),
            (xc + cs * L_s * 0.54 - ss_a * W_s * 0.30, yc + ss_a * L_s * 0.54 + cs * W_s * 0.30),
            (xc + cs * L_s * 0.20 + ss_a * W_s * 0.58, yc + ss_a * L_s * 0.20 - cs * W_s * 0.58),
            (xc - cs * L_s * 0.34 + ss_a * W_s * 0.44, yc - ss_a * L_s * 0.34 - cs * W_s * 0.44),
        ]
        r3d.add_3d_faceted_shard(
            pts, thickness=32.0,
            rot_xyz=(math.radians(20), math.radians(-22), 0.0),
            trans_xyz=(0.0, 0.0, -56.0),
            bevel_flare=-3.2, crimson_t=0.95, front_obsidian=True,
            front_opacity=0.90, wall_opacity=0.76, backlit_gain=1.24, lip_fire=0.98, halation_w=0.18,
        )

    r3d.render_all_prisms()

    for ring_x in (CX - R_BH * 0.96, CX + R_BH * 0.98):
        ring_y = seam_center_y(ring_x)
        r3d.add_anisotropic_streak(ring_x, ring_y, CLEAVE_ANG, rx=165.0, ry=16.0, intensity=1.18)
        r3d.add_anisotropic_streak(ring_x, ring_y, CLEAVE_ANG + 0.14, rx=85.0, ry=28.0, intensity=0.58)

    # Strong warm scarlet bounce onto the wet outer-right & full mirror water beneath the glowing seam!


    return r3d.finalize(tight_w=0.50, mid_w=0.30, halation_w=0.28, wide_halation_radius=62.0)


# =============================================================================
# 2) UNIFIED SHATTERED CRATER (13.50s) — v27 SHEARED RIGHT HORIZON + TORN CHASM + SCARLET WATER BOUNCE
# =============================================================================
def _build_asymmetric_rivers_and_horizon_shears(rng):
    """
    21 Primary Sweeping Kinked Rivers + 3 Dedicated Right-Horizon Shatter Cracks branching directly
    downward from the Right Split Seam Corridor across the silvery horizon (y = HORIZON_Y)!
    """
    specs = [
        (-12.2,   0.4,  -0.8,   0.6, 0.24, ( 24,  -6), 3.35, 22.0, 5.0, 2.05, -1.0,  4.0),  # 0: Right Split Seam axis
        (  3.5,  13.5,   2.0,   9.5, 0.34, ( 32,   0), 3.45, 17.5, 1.5, 0.96, -1.0, 10.0),  # 1: Sweeps across right horizon
        ( 16.5,  10.5,  -4.0,   6.0, 0.28, ( 22,   8), 3.45, 20.5, 1.6, 0.96,  1.0, 11.0),  # 2: Bold lower-right S-curve #1
        ( 31.5,   8.5,  -4.5,   4.0, 0.30, ( 16,  14), 3.35, 21.5, 1.6, 0.96, -1.0, 11.5),  # 3: Bold lower-right S-curve #2
        ( 48.0,   6.5,   5.5,  -2.0, 0.36, (  8,  18), 3.00, 19.5, 1.5, 0.98,  1.0, 11.0),  # 4: Lower-right sweeping river #3
        ( 65.0,  -6.5,  -4.0,  -5.0, 0.32, (  2,  16), 2.45, 18.0, 1.4, 1.00, -1.0, 10.0),  # 5: Bottom-right blade

        # Dense bottom-left blades over water reflection
        ( 81.0,   7.5,  -2.5,   4.5, 0.28, ( -4,  18), 2.25, 20.5, 1.6, 1.12,  1.0,  9.5),  # 6
        ( 96.0,   8.5,   3.5,   6.0, 0.38, (-12,  16), 2.30, 17.5, 1.4, 1.16, -1.0,  9.5),  # 7
        (110.0,   9.5,   4.5,   7.0, 0.26, (-14,  14), 2.40, 23.0, 1.7, 1.22,  1.0, 10.5),  # 8
        (124.0,   7.0,  -4.0,   4.5, 0.34, (-22,  12), 2.45, 18.5, 1.5, 1.28, -1.0, 10.0),  # 9
        (137.0,   6.5,  -4.5,   4.0, 0.24, (-26,   8), 2.50, 25.0, 1.8, 1.34,  1.0, 10.0),  # 10
        (150.0,   5.5,   3.5,   2.5, 0.36, (-30,   4), 2.45, 20.0, 1.6, 1.40, -1.0,  9.0),  # 11
        (164.0,   4.0,   3.0,   1.5, 0.22, (-34,   0), 2.45, 26.0, 2.0, 1.48,  1.0,  8.0),  # 12: Left Slash main flare!

        # Explosive dense upper-left & top crown spikes
        (180.0,   9.5,  -4.0,   5.5, 0.30, (-32,  -6), 2.40, 25.0, 1.8, 1.46, -1.0, 10.0),  # 13
        (195.0,  12.0,  -5.5,   7.5, 0.40, (-28, -12), 2.35, 19.0, 1.5, 1.42,  1.0, 11.5),  # 14
        (211.0,  11.0,  -5.0,   6.5, 0.25, (-24, -16), 2.40, 28.0, 1.7, 1.42, -1.0, 11.0),  # 15
        (229.0,   9.5,  -4.5,   5.5, 0.35, (-16, -22), 2.35, 22.0, 1.6, 1.38,  1.0, 10.5),  # 16
        (247.0,  -8.0,   4.0,  -5.0, 0.26, ( -8, -24), 2.30, 25.0, 1.5, 1.34, -1.0,  9.5),  # 17
        (265.0,   8.5,  -3.5,   5.0, 0.38, (  2, -22), 2.25, 18.5, 1.4, 1.30,  1.0, 10.5),  # 18
        (295.0,  13.0,  -5.5,   7.5, 0.28, ( 14, -18), 2.55, 25.5, 1.6, 1.28, -1.0, 11.0),  # 19
        (325.0,   7.0,  -3.0,   4.0, 0.36, ( 22, -12), 2.65, 18.5, 1.5, 1.25,  1.0,  9.5),  # 20
    ]

    rivers = []
    for idx, spec in enumerate(specs):
        base_d, tip_d, m1_d, m2_d, start_rn, (ox, oy), reach, root_hw, tip_hw, c_reach, lit_side, kink_deg = spec
        r0 = R_BH * start_rn
        r1 = R_BH * (start_rn + reach * 0.28)
        r2 = R_BH * (start_rn + reach * 0.64)
        r3 = R_BH * (start_rn + reach)
        a0, a1, a2, a3 = math.radians(base_d), math.radians(base_d + m1_d), math.radians(base_d + m2_d), math.radians(base_d + tip_d)

        ax0, ay0 = CX + ox, CY + oy
        p0 = (ax0 + math.cos(a0) * r0, ay0 + math.sin(a0) * r0)
        p1 = (ax0 + math.cos(a1) * r1, ay0 + math.sin(a1) * r1)
        p2 = (ax0 + math.cos(a2) * r2, ay0 + math.sin(a2) * r2)
        p3 = (ax0 + math.cos(a3) * r3, ay0 + math.sin(a3) * r3)

        base_pts = eval_cubic_bezier(p0, p1, p2, p3, n_samples=12)
        pts = [base_pts[0]]
        for k in range(1, len(base_pts)):
            px, py = base_pts[k]
            if k < len(base_pts) - 1:
                dx_k = base_pts[k + 1][0] - base_pts[k - 1][0]
                dy_k = base_pts[k + 1][1] - base_pts[k - 1][1]
                L_k = math.hypot(dx_k, dy_k) + 1e-6
                nx_k, ny_k = -dy_k / L_k, dx_k / L_k
                alt = 1.0 if (k % 2 == 0) else -1.0
                k_mag = math.tan(math.radians(kink_deg)) * min(140.0, L_k * 0.36) * rng.uniform(0.60, 1.22) * alt
                px += nx_k * k_mag
                py += ny_k * k_mag
            pts.append((px, py))

        hws, crims, rads, angs = [], [], [], []
        n_p = len(pts)
        for i, (px, py) in enumerate(pts):
            t = i / float(n_p - 1)
            rn = math.hypot(px - CX, py - CY) / float(R_BH)
            rads.append(rn)
            angs.append(math.atan2(py - CY, px - CX))
            step_jit = rng.uniform(0.84, 1.22) if 1 <= i <= n_p - 3 else 1.0
            w = (tip_hw + (root_hw - tip_hw) * ((1.0 - t) ** 1.48)) * step_jit
            hws.append(w)
            crims.append(clampf(1.42 * c_reach - rn * 0.76, 0.0, 1.0))

        rivers.append(
            {
                "idx": idx, "pts": pts, "hws": hws, "crims": crims,
                "rads": np.array(rads, dtype=np.float32),
                "angs": np.array(angs, dtype=np.float32),
                "lit_side": lit_side,
            }
        )

    # 3 DEDICATED HORIZON-SHEARING CRACK POLYLINES diving straight from the Right Split Seam Corridor
    # diagonally through HORIZON_Y (x ~ 920, x ~ 1160, x ~ 1400) -> visibly shatters the right horizon AND
    # bridges the dark empty wedge between the upper-right slab chain and lower-right crack web!
    def seam_y_at(x_v):
        return CY + (x_v - CX) * math.tan(CLEAVE_ANG)

    horizon_shears = [
        # Shear A: x ~ 910 at horizon -> dives down-right into lower-right water!
        [
            (W * 0.56, seam_y_at(W * 0.56) + 12.0),
            (W * 0.585, HORIZON_Y - 58.0),
            (W * 0.575, HORIZON_Y + 4.0),
            (W * 0.625, HORIZON_Y + 76.0),
            (W * 0.675, HORIZON_Y + 158.0),
            (W * 0.745, HORIZON_Y + 250.0),
        ],
        # Shear B: x ~ 1170 at horizon -> bold kinked crack shattering the mid-right horizon!
        [
            (W * 0.71, seam_y_at(W * 0.71) + 14.0),
            (W * 0.745, HORIZON_Y - 72.0),
            (W * 0.728, HORIZON_Y + 6.0),
            (W * 0.785, HORIZON_Y + 88.0),
            (W * 0.855, HORIZON_Y + 175.0),
            (W * 0.945, HORIZON_Y + 285.0),
        ],
        # Shear C: x ~ 1420 at horizon -> shatters the far-right horizon right up to the border!
        [
            (W * 0.87, seam_y_at(W * 0.87) + 18.0),
            (W * 0.905, HORIZON_Y - 82.0),
            (W * 0.885, HORIZON_Y + 8.0),
            (W * 0.935, HORIZON_Y + 92.0),
            (W * 0.995, HORIZON_Y + 185.0),
            (W * 1.04, HORIZON_Y + 260.0),
        ],
    ]
    return rivers, horizon_shears


def _refract_outer_plates_true_horizon_shatter(bg, rivers, horizon_shears, rng):
    """
    TRUE PER-PLATE STAIR-STEPPING ON BOTH RIGHT HORIZON AND LOWER REFLECTED RING:
    - ZERO upper-right sky artifacts (all horizon shear plates stay strictly BELOW River 0 / Right Split Seam!).
    - Slices the right horizon band into 4 discrete tilted mirror plates bounded by the EXACT 3 `horizon_shears`
      polylines, applying dramatic alternating vertical stair-steps (+34px / -38px / +44px / -32px) + ±3.6° tilt
      so the bright silvery horizon line visibly SNAPS AND STAIR-STEPS across EVERY single crack!
    - Also boosts alternating plate offsets along the lower reflected white photon ring (Rivers 5..12) so the
      reflected white ring shatters into chunky, unmistakable staggered mirror tiles!
    """
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = xx - CX
    dy = yy - CY
    r_map = np.sqrt(dx * dx + dy * dy) / float(R_BH)
    theta_map = np.arctan2(dy, dx)

    zero_ang = math.radians(-22.0)

    def to_pos_ang(a):
        return (a - zero_ang) % math.tau

    n_riv = len(rivers)
    river_theta_maps = []
    for riv in rivers:
        a_pos = np.array([to_pos_ang(a) for a in riv["angs"]], dtype=np.float32)
        th_grid = np.interp(r_map, riv["rads"], a_pos).astype(np.float32)
        river_theta_maps.append(th_grid)

    theta_pos = to_pos_ang(theta_map)
    sector_id = np.full((H, W), n_riv - 1, dtype=np.int32)
    for k in range(n_riv - 1):
        in_sec = (theta_pos >= river_theta_maps[k]) & (theta_pos < river_theta_maps[k + 1])
        sector_id[in_sec] = k

    # Sub-partition ONLY the right horizon & upper-right water zone (below River 0, i.e., sectors 0, 1, 2)
    # using the EXACT y->x kinked polylines of our 3 `horizon_shears`! (NEVER touches upper-right sky!)
    in_right_below_seam = (sector_id >= 0) & (sector_id <= 2) & (xx > CX + R_BH * 0.45)
    shear_bin = np.zeros((H, W), dtype=np.int32)
    for sh_pts in horizon_shears:
        sy_arr = np.array([p[1] for p in sh_pts], dtype=np.float32)
        sx_arr = np.array([p[0] for p in sh_pts], dtype=np.float32)
        order = np.argsort(sy_arr)
        x_bound = np.interp(yy, sy_arr[order], sx_arr[order])
        shear_bin += (xx > x_bound).astype(np.int32)

    plate_id = np.where(in_right_below_seam, 100 + sector_id * 10 + shear_bin, sector_id)

    u_map = xx.copy()
    v_map = yy.copy()
    gain_map = np.ones((H, W), dtype=np.float32)

    # Explicit bold alternating stair-step offsets for every right-horizon plate (guarantees dramatic broken horizon!)
    horizon_plate_presets = {
        0: ( 28.0,  34.0,  2.8,  1.10),
        1: (-38.0, -36.0, -3.4,  0.90),
        2: ( 44.0,  40.0,  3.8,  1.14),
        3: (-34.0, -32.0, -3.0,  0.88),
    }

    unique_ids = sorted(set(int(v) for v in np.unique(plate_id)))
    for u_i, pid in enumerate(unique_ids):
        mask = plate_id == pid
        if pid >= 100:
            s_bin = pid % 10
            sec_sub = (pid - 100) // 10
            du_b, dv_b, rot_d, g_b = horizon_plate_presets.get(s_bin, (30.0, 30.0, 2.5, 1.0))
            # Flip vertically across River 1/2 as well so water plates below horizon also snap!
            if sec_sub == 1:
                du_b, dv_b, rot_d = -du_b * 0.9, -dv_b * 0.85, -rot_d
            elif sec_sub == 2:
                du_b, dv_b, rot_d = du_b * 1.1, dv_b * 0.75, rot_d * 0.85
            du, dv = du_b, dv_b
            rot = math.radians(rot_d)
            gain_val = g_b
        else:
            sign = 1.0 if (u_i % 2 == 0) else -1.0
            # Extra chunky high-contrast stair-stepping on lower reflected white ring sectors (5..12)!
            is_lower_ring = (5 <= pid <= 12)
            du = sign * (rng.uniform(44.0, 82.0) if is_lower_ring else rng.uniform(32.0, 64.0))
            dv = -sign * (rng.uniform(32.0, 62.0) if is_lower_ring else rng.uniform(24.0, 48.0))
            rot = math.radians(sign * (rng.uniform(3.0, 5.4) if is_lower_ring else rng.uniform(2.0, 4.2)))
            gain_val = 1.0 + sign * rng.uniform(0.08, 0.16)

        cr, sr = math.cos(rot), math.sin(rot)
        rx_p = dx[mask]
        ry_p = dy[mask]
        u_map[mask] = CX + (rx_p * cr - ry_p * sr) + du
        v_map[mask] = CY + (rx_p * sr + ry_p * cr) + dv
        gain_map[mask] = gain_val

    global plate_offsets
    plate_offsets = (u_map - xx, v_map - yy)
    return bg


def build_shattered_crater_v27(seed=108):
    rng = random.Random(seed)
    bg = np.zeros((H, W, 3), dtype=np.float32)

    rivers, horizon_shears = _build_asymmetric_rivers_and_horizon_shears(rng)

    # 1. TRUE HIGH-CONTRAST HORIZON & RING STAIR-STEPPING (ZERO upper-right sky boundary artifacts!)
    refracted_bg = _refract_outer_plates_true_horizon_shatter(bg, rivers, horizon_shears, rng)
    bg_lum = (0.30 * refracted_bg[:, :, 0] + 0.59 * refracted_bg[:, :, 1] + 0.11 * refracted_bg[:, :, 2]) / 255.0

    # 2. VIOLENTLY ELONGATED HORIZONTAL-DIAGONAL TORN CHASM (Normal Terraria GREEN — ZERO circular blob!)
    # Stretched wildly along the -12° slash axis with deep asymmetric angular lightning jaws!
    ca_s, sa_s = math.cos(CLEAVE_ANG), math.sin(CLEAVE_ANG)
    nx_s, ny_s = -sa_s, ca_s

    def chasm_pt(along_r, perp_r):
        return (
            CX + (ca_s * along_r + nx_s * perp_r) * R_BH,
            CY + (sa_s * along_r + ny_s * perp_r) * R_BH,
        )

    # Wide asymmetric horizontal-diagonal shattered chasm (length ~ 1.85*R_BH, jagged height 0.12..0.52*R_BH!)
    jagged_chasm = [
        chasm_pt(-0.88,  0.02),   # Far-left razor chasm tip
        chasm_pt(-0.56, -0.14),
        chasm_pt(-0.62, -0.34),   # Sharp upper-left lightning wing
        chasm_pt(-0.28, -0.18),
        chasm_pt(-0.14, -0.44),   # Jagged upper-center rent spike
        chasm_pt( 0.08, -0.16),
        chasm_pt( 0.36, -0.32),
        chasm_pt( 0.44, -0.12),
        chasm_pt( 0.96, -0.04),   # Far-right slash chasm tip
        chasm_pt( 0.48,  0.10),
        chasm_pt( 0.56,  0.26),   # Lower-right jagged bite
        chasm_pt( 0.22,  0.14),
        chasm_pt( 0.06,  0.38),   # Lower-center jagged spike
        chasm_pt(-0.18,  0.16),
        chasm_pt(-0.52,  0.34),   # Sharp lower-left jagged wing
        chasm_pt(-0.42,  0.10),
    ]
    ss = 2
    rev_im = Image.new("L", (W * ss, H * ss), 0)
    ImageDraw.Draw(rev_im).polygon([(p[0] * ss, p[1] * ss) for p in jagged_chasm], fill=255)
    rev_mask = np.array(rev_im.resize((W, H), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0

    global crater_reveal
    crater_reveal = rev_im.resize((W, H), Image.Resampling.BILINEAR)
    canvas = np.zeros_like(bg)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    r_norm = np.sqrt((xx - CX) ** 2 + (yy - CY) ** 2) / float(R_BH)
    eff_lum = np.clip(np.maximum(bg_lum, np.exp(-((r_norm / 1.20) ** 2)) * 0.50), 0.0, 1.35)

    r3d = HardFaceted3DCrystalRenderer(canvas, eff_lum, CX, CY, R_BH)

    # 3. ALL 21 ASYMMETRICAL KINKED OBSIDIAN-AND-SCARLET RIVERS!
    for idx, riv in enumerate(rivers):
        r3d.add_kinked_faceted_river(
            riv["pts"], riv["hws"], riv["crims"],
            lit_side=riv["lit_side"],
            fire_boost=1.22 if idx in (0, 8, 10, 12, 13, 15, 17, 19) else 1.00,
            halation_w=0.25 if idx in (0, 10, 12, 13, 15, 19) else 0.16,
        )

    # 4. DRAW THE 3 DEDICATED HORIZON-SHEARING CRACK VEINS RIGHT ON TOP OF THE HORIZON STAIR-STEP BOUNDARIES!
    # Visually bridges the upper-right corridor to the lower-right web AND frames every broken horizon step!
    for sh_i, sh_pts in enumerate(horizon_shears):
        sh_ws = [9.5, 12.0, 11.2, 8.8, 5.6, 2.0]
        sh_cs = [0.92, 0.72, 0.56, 0.42, 0.28, 0.16]
        r3d.add_kinked_faceted_river(
            sh_pts, sh_ws, sh_cs,
            lit_side=(1.0 if sh_i % 2 == 0 else -1.0),
            fire_boost=1.08, halation_w=0.18,
        )

    # 5. CRISP ACUTE Y-FORKS ACROSS LOWER-RIGHT & DENSE OUTER-LEFT!
    fork_specs = [
        ( 1, 4,  22.0, 1.25,  8.8, -1.0),
        ( 2, 4, -20.0, 1.35, 10.0,  1.0),
        ( 2, 7,  24.0, 1.05,  7.0, -1.0),
        ( 3, 4, -24.0, 1.30,  9.5,  1.0),
        ( 3, 6,  20.0, 0.95,  6.8, -1.0),
        ( 4, 4, -22.0, 1.00,  7.8, -1.0),
        ( 6, 3,  20.0, 1.00,  8.8,  1.0),
        ( 8, 3, -22.0, 1.12,  9.8, -1.0),
        ( 8, 5,  24.0, 0.88,  7.0,  1.0),
        (10, 3, -20.0, 1.18, 10.5, -1.0),
        (10, 5,  22.0, 0.92,  7.5,  1.0),
        (11, 4, -24.0, 0.98,  8.5, -1.0),
        (12, 3,  22.0, 1.12, 10.8,  1.0),
        (13, 3, -22.0, 1.18, 10.8, -1.0),
        (13, 5,  24.0, 0.92,  7.8,  1.0),
        (15, 3, -24.0, 1.18, 10.5, -1.0),
        (15, 5,  20.0, 0.95,  8.0,  1.0),
        (16, 4, -22.0, 0.98,  8.5,  1.0),
        (17, 3,  24.0, 1.02,  9.0, -1.0),
        (19, 3,  22.0, 1.22,  9.4,  1.0),
        (20, 4, -18.0, 1.18,  8.4, -1.0),
    ]
    for (r_idx, sv, d_deg, len_r, hw0, l_side) in fork_specs:
        riv = rivers[r_idx]
        p_cur = riv["pts"][sv]
        p_nxt = riv["pts"][min(len(riv["pts"]) - 1, sv + 1)]
        ang = math.atan2(p_nxt[1] - p_cur[1], p_nxt[0] - p_cur[0]) + math.radians(d_deg)
        f_pts = [p_cur]
        f_hws = [hw0]
        f_crims = [clampf(1.30 - math.hypot(p_cur[0] - CX, p_cur[1] - CY) / R_BH * 0.70, 0.0, 1.0)]
        n_seg = 6
        step = (len_r * R_BH) / n_seg
        for k in range(n_seg):
            ang += math.radians(rng.uniform(-13.0, 13.0))
            p_cur = (p_cur[0] + math.cos(ang) * step, p_cur[1] + math.sin(ang) * step)
            f_pts.append(p_cur)
            f_hws.append(max(1.0, hw0 * ((1.0 - (k + 1) / (n_seg + 0.3)) ** 1.48)))
            rn_f = math.hypot(p_cur[0] - CX, p_cur[1] - CY) / float(R_BH)
            f_crims.append(clampf(1.30 - rn_f * 0.70, 0.0, 1.0))
        r3d.add_kinked_faceted_river(f_pts, f_hws, f_crims, lit_side=l_side, fire_boost=0.96, halation_w=0.16)

    # 6. INTERLOCKING BSP-SLICED 3D SHATTERED MONOLITH WALLS (Lifted scarlet-ruby subsurface warmth!)
    crown_sectors = [
        (142.0, 214.0, 0.34, 1.28, 11, (-48.0, -8.0)),   # Massive fiery left & upper-left shattering wall!
        (212.0, 284.0, 0.34, 1.20, 10, (-46.0, -6.0)),   # Chaotic top crown interlocking slabs!
        (282.0, 346.0, 0.36, 1.10,  8, (-44.0, -8.0)),   # Upper-right interlocking slabs!
        ( 76.0, 144.0, 0.34, 1.02,  8, (-42.0, -8.0)),   # Dense lower-left overlapping water slabs!
        (  6.0,  76.0, 0.34, 0.78,  6, (-38.0, -6.0)),   # Lower-right crater rim slabs!
    ]
    for (a_st, a_en, r_in, r_out, n_slabs, z_rng) in crown_sectors:
        outer_arc, inner_arc = [], []
        steps = 7
        for k in range(steps):
            u = k / float(steps - 1)
            a = math.radians(a_st + (a_en - a_st) * u)
            ri = R_BH * r_in * rng.uniform(0.74, 1.24)
            ro = R_BH * r_out * rng.uniform(0.76, 1.26)
            inner_arc.append((CX + math.cos(a) * ri, CY + math.sin(a) * ri))
            outer_arc.append((CX + math.cos(a) * ro, CY + math.sin(a) * ro))
        sector_poly = inner_arc + list(reversed(outer_arc))
        slabs = bsp_shatter_polygon(sector_poly, target_count=n_slabs, rng=rng, min_area=520.0, gap_range=(3.0, 8.2))
        for s_i, slab in enumerate(slabs):
            if rng.random() < 0.16:
                continue
            scx = sum(p[0] for p in slab) / len(slab)
            scy = sum(p[1] for p in slab) / len(slab)
            rn_s = math.hypot(scx - CX, scy - CY) / float(R_BH)
            ux_r = (scx - CX) / (rn_s * R_BH + 1e-6)
            uy_r = (scy - CY) / (rn_s * R_BH + 1e-6)
            # More glowing translucent ruby slabs on the blazing left quadrant (s_i % 2 == 0) for fiery scarlet warmth!
            is_left = scx < CX
            is_obs = (s_i % 2 != 0) if is_left else (s_i % 3 != 0)
            r3d.add_3d_faceted_shard(
                slab,
                thickness=rng.uniform(28.0, 62.0),
                rot_xyz=(math.radians(rng.uniform(-22, 22)), math.radians(rng.uniform(-22, 22)), 0.0),
                trans_xyz=(ux_r * rng.uniform(2.0, 12.0), uy_r * rng.uniform(2.0, 12.0), rng.uniform(z_rng[0], z_rng[1])),
                bevel_flare=rng.uniform(-5.0, -3.0),
                crimson_t=clampf(1.48 - rn_s * 0.40, 0.65, 1.0),
                front_obsidian=is_obs,
                front_opacity=0.84 if is_obs else 0.56,
                wall_opacity=0.76,
                backlit_gain=1.44,
                lip_fire=1.02,
                halation_w=0.26,
            )

    # Group B: COHESIVE BSP-INTERLOCKING RIGHT SPLIT SEAM MONOLITH CORRIDOR (x = 42%..105%, ZERO detached far-right block!)
    corr_top, corr_bot = [], []
    for k in range(9):
        tx = 0.42 + 0.64 * (k / 8.0)
        sx = W * tx
        sy0 = CY + (sx - CX) * math.tan(CLEAVE_ANG)
        h_up = (32.0 + 48.0 * (k / 8.0)) * rng.uniform(0.76, 1.24)
        h_dn = (28.0 + 44.0 * (k / 8.0)) * rng.uniform(0.74, 1.24)
        corr_top.append((sx - nx_s * h_up, sy0 - ny_s * h_up))
        corr_bot.append((sx + nx_s * h_dn, sy0 + ny_s * h_dn))
    corr_poly = corr_top + list(reversed(corr_bot))
    corr_slabs = bsp_shatter_polygon(
        corr_poly, target_count=16, rng=rng, min_area=580.0,
        gap_range=(3.0, 7.5), preferred_angles=[CLEAVE_ANG + 0.48, CLEAVE_ANG - 0.52, CLEAVE_ANG + 1.15],
    )
    for s_i, slab in enumerate(corr_slabs):
        # Keep far-right cohesive (only drop <=10% mid slabs, never isolate far-right edge!)
        scx = sum(p[0] for p in slab) / len(slab)
        if scx < W * 0.88 and rng.random() < 0.10:
            continue
        is_obs = (s_i % 3 != 0)
        r3d.add_3d_faceted_shard(
            slab,
            thickness=rng.uniform(32.0, 56.0),
            rot_xyz=(math.radians(rng.uniform(-18, 18)), math.radians(rng.uniform(-18, 18)), 0.0),
            trans_xyz=(ca_s * rng.uniform(-5, 8), sa_s * rng.uniform(-5, 8) + rng.uniform(-5, 5), rng.uniform(-52.0, -14.0)),
            bevel_flare=-3.8,
            crimson_t=0.98,
            front_obsidian=is_obs,
            front_opacity=0.88 if is_obs else 0.56,
            wall_opacity=0.76,
            backlit_gain=1.38,
            lip_fire=1.06,
            halation_w=0.26,
        )

    # Group C: 3 HEAVY FOREGROUND OVERLAPPING OBSIDIAN-RUBY MONOLITH SHARDS BRIDGING DIRECTLY ACROSS THE GREEN CHASM!
    # Plus 5 perimeter jagged jaw shards — turns the green reveal into an unmistakable violent torn chasm!
    chasm_bridges = [
        # Heavy cross-chasm bridges cutting boldly through the center of the elongated green chasm!
        (-0.24, -0.06, 134.0, 42.0, -42.0, -82.0),  # Heavy angled left-center monolith bridge!
        ( 0.14,  0.04, 128.0, 38.0,  34.0, -80.0),  # Heavy angled right-center monolith bridge!
        (-0.02, -0.22, 108.0, 34.0, -14.0, -78.0),  # Upper chasm-spanning beveled obsidian bridge!
        # Sharp jagged jaw overhangs framing the elongated chasm arms
        (-0.56, -0.14,  88.0, 30.0, -28.0, -72.0),
        ( 0.46, -0.16,  92.0, 32.0,  22.0, -74.0),
        ( 0.34,  0.22,  82.0, 28.0, -20.0, -70.0),
        (-0.38,  0.22,  84.0, 28.0,  36.0, -72.0),
        ( 0.06,  0.28,  78.0, 26.0,  14.0, -68.0),
    ]
    for (al_r, pe_r, L_s, W_s, rot_d, z_off) in chasm_bridges:
        scx, scy = chasm_pt(al_r, pe_r)
        a = CLEAVE_ANG + math.radians(rot_d)
        cs, ss_a = math.cos(a), math.sin(a)
        pts = [
            (scx - cs * L_s * 0.62 - ss_a * W_s * 0.16, scy - ss_a * L_s * 0.62 + cs * W_s * 0.16),
            (scx + cs * L_s * 0.58 - ss_a * W_s * 0.30, scy + ss_a * L_s * 0.58 + cs * W_s * 0.30),
            (scx + cs * L_s * 0.20 + ss_a * W_s * 0.58, scy + ss_a * L_s * 0.20 - cs * W_s * 0.58),
            (scx - cs * L_s * 0.36 + ss_a * W_s * 0.42, scy - ss_a * L_s * 0.36 - cs * W_s * 0.42),
        ]
        r3d.add_3d_faceted_shard(
            pts, thickness=46.0,
            rot_xyz=(math.radians(rng.uniform(-22, 22)), math.radians(rng.uniform(-22, 22)), 0.0),
            trans_xyz=(0.0, 0.0, z_off),
            bevel_flare=-4.0, crimson_t=1.0, front_obsidian=True,
            front_opacity=0.88, wall_opacity=0.78, backlit_gain=1.40, lip_fire=1.08, halation_w=0.24,
        )

    # Group D: Sharp Outer Floating Crystal Splinters
    outer_splinters = [
        (-1.12, -0.52, 56.0, 16.0, -32.0),
        (-1.26, -0.12, 50.0, 15.0, -14.0),
        (-1.08,  0.34, 54.0, 16.0,  26.0),
        (-0.88,  0.72, 48.0, 14.0,  42.0),
        (-0.56,  0.96, 44.0, 13.0,  56.0),
        (-0.62, -0.96, 50.0, 15.0, -54.0),
        (-0.14, -1.10, 46.0, 13.0, -78.0),
        ( 0.42, -1.04, 48.0, 14.0,  62.0),
        ( 0.92,  0.54, 44.0, 13.0,  22.0),
        ( 1.54,  0.32, 42.0, 13.0,  16.0),
        ( 1.82, -0.66, 42.0, 15.0, -18.0),
        ( 2.26, -0.14, 40.0, 14.0,  14.0),
    ]
    for (dx_r, dy_r, L_s, W_s, rot_d) in outer_splinters:
        scx, scy = CX + dx_r * R_BH, CY + dy_r * R_BH
        a = math.radians(rot_d)
        cs, ss_a = math.cos(a), math.sin(a)
        pts = [
            (scx - cs * L_s * 0.62, scy - ss_a * L_s * 0.62),
            (scx + cs * L_s * 0.56 - ss_a * W_s * 0.24, scy + ss_a * L_s * 0.56 + cs * W_s * 0.24),
            (scx + cs * L_s * 0.04 + ss_a * W_s * 0.72, scy + ss_a * L_s * 0.04 - cs * W_s * 0.72),
        ]
        r3d.add_3d_faceted_shard(
            pts, thickness=26.0,
            rot_xyz=(math.radians(22), math.radians(-20), 0.0),
            trans_xyz=(0.0, 0.0, -52.0),
            bevel_flare=-3.0, crimson_t=0.92, front_obsidian=True,
            front_opacity=0.88, wall_opacity=0.76, backlit_gain=1.22, lip_fire=0.96, halation_w=0.16,
        )

    r3d.render_all_prisms()
    crater_reveal = Image.fromarray((np.asarray(crater_reveal, dtype=np.float32) * (1.0 - np.clip(r3d.coverage, 0, 1))).astype(np.uint8))

    # 7. LOCKED TIGHT ANISOTROPIC RING-INTERSECTION STREAKS (facet-preserving!)
    r3d.add_anisotropic_streak(CX - R_BH * 0.94, CY + R_BH * 0.12, CLEAVE_ANG, rx=185.0, ry=16.0, intensity=1.15)
    r3d.add_anisotropic_streak(CX + R_BH * 0.92, CY - R_BH * 0.18, CLEAVE_ANG, rx=210.0, ry=15.0, intensity=1.18)
    r3d.add_anisotropic_streak(CX - R_BH * 0.22, CY - R_BH * 0.94, math.radians(-68), rx=125.0, ry=14.0, intensity=0.90)
    r3d.add_anisotropic_streak(CX - R_BH * 0.62, CY + R_BH * 0.68, math.radians(136), rx=130.0, ry=14.0, intensity=0.86)

    # 8. UPSCALED VISIBLE FULL-FRAME EMBER SPARKS & WATER-SKIMMING FLECKS (especially left & bottom-left!)
    for _ in range(44):
        if rng.random() < 0.70:
            ex = rng.uniform(W * 0.02, W * 0.50)
            ey = rng.uniform(H * 0.06, H * 0.94)
        else:
            ex = rng.uniform(W * 0.50, W * 0.96)
            ey = rng.uniform(H * 0.16, H * 0.92)
        is_water_skim = ey > HORIZON_Y + 20.0 and rng.random() < 0.45
        if is_water_skim:
            r3d.add_ember_spark(ex, ey, rng.uniform(2.4, 4.4), stretch_ang=rng.uniform(-0.15, 0.15), stretch=rng.uniform(2.4, 4.2), strength=rng.uniform(0.85, 1.30))
        else:
            r3d.add_ember_spark(ex, ey, rng.uniform(2.4, 6.2), stretch_ang=math.atan2(ey - CY, ex - CX), stretch=rng.uniform(1.1, 2.2), strength=rng.uniform(0.80, 1.35))

    # 9. FLOOD WET RIPPLES WITH REAL DUAL-SOURCE WARM SCARLET-CRIMSON AMBIENT BOUNCE!


    return r3d.finalize(tight_w=0.48, mid_w=0.28, halation_w=0.28, wide_halation_radius=62.0)


# Offsets are in pixels at the 1600 x 900 authoring resolution. Encoded neutral
# is 128/255; decode with (sample - 0.5) * MAX_REFRACT_PX.
MAX_REFRACT_PX = 256.0
OUTPUT_DIR = __import__('pathlib').Path(__file__).resolve().parents[1] / 'Assets' / 'Textures'


def make_masks():
    channels = [seam_reveal.resize((1280, 720), Image.Resampling.BILINEAR),
                crater_reveal.resize((1280, 720), Image.Resampling.BILINEAR)]
    for offset in plate_offsets:
        encoded = np.clip(0.5 + np.clip(offset / MAX_REFRACT_PX, -0.5, 0.5), 0, 1)
        channels.append(Image.fromarray(np.rint(encoded * 255).astype(np.uint8)).resize((1280, 720), Image.Resampling.BILINEAR))
    return Image.merge('RGBA', channels)


def woodcut_frame(index):
    rng = random.Random(5721 + index * 271)
    w, h = 512, 512
    bg = (222, 8, 12) if index < 3 else (250, 250, 247)
    ink = (7, 5, 7)
    im = Image.new('RGB', (w, h), bg)
    draw = ImageDraw.Draw(im)
    cx, cy = 256, 256
    base = [58, 83, 112, 97, 122, 53][index]
    points = []
    for i in range(180):
        a = math.tau * i / 180
        radius = base * rng.uniform(0.66, 1.37)
        points.append((cx + math.cos(a) * radius, cy + math.sin(a) * radius * .72))
    draw.polygon(points, fill=ink)
    for _ in range(85 + index * 8):
        a = rng.random() * math.tau
        start = rng.uniform(base * .45, base * 1.05)
        length = rng.uniform(45, 420)
        width = rng.uniform(1, 13)
        x, y = cx + math.cos(a)*start, cy + math.sin(a)*start*.72
        tip = (cx + math.cos(a)*(start+length), cy + math.sin(a)*(start+length)*.72)
        draw.polygon([(x-math.sin(a)*width, y+math.cos(a)*width), tip,
                      (x+math.sin(a)*width*.5, y-math.cos(a)*width*.5)], fill=ink)
    for _ in range(240):
        a = rng.random()*math.tau
        d = rng.uniform(base*.75, base*2.3)
        x, y = cx+math.cos(a)*d, cy+math.sin(a)*d*.72
        r = rng.uniform(.5, 3.5)
        draw.ellipse((x-r,y-r,x+r,y+r), fill=ink)
    if index == 4:
        points = []
        for i in range(120):
            a = math.tau*i/120
            r = 62*rng.uniform(.75, 1.2)
            points.append((cx+math.cos(a)*r, cy+math.sin(a)*r*.72))
        draw.polygon(points, fill=bg)
    return im


def make_atlas():
    atlas = Image.new('RGB', (1536, 1024))
    for i in range(6):
        atlas.paste(woodcut_frame(i), ((i % 3)*512, (i // 3)*512))
    return atlas


def make_vortex():
    rng = np.random.default_rng(719)
    h, w = 576, 1024
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x, y = (xx-w*.5)/w, (yy-h*.5)/h
    radius = np.sqrt(x*x+y*y) + 1e-5
    angle = np.arctan2(y, x)
    rays = np.zeros_like(radius)
    for k in range(1, 23):
        rays += np.cos(angle*k + rng.uniform(0, math.tau)) * (1/k**.65)
    rays = (rays - rays.min()) / (rays.max()-rays.min())
    core = np.exp(-radius*7)
    red = np.clip(80 + 110*rays + 105*core, 0, 255)
    green = np.clip(4 + 26*rays + 157*core, 0, 255)
    blue = np.clip(10 + 30*rays + 159*core, 0, 255)
    return Image.fromarray(np.stack([red, green, blue], axis=-1).astype(np.uint8), 'RGB')


def generate(output_dir=OUTPUT_DIR):
    output_dir.mkdir(parents=True, exist_ok=True)
    build_split_seam_v27().save(output_dir / 'ScreenBreakSeamColor.png')
    build_shattered_crater_v27().save(output_dir / 'ScreenBreakCraterColor.png')
    make_masks().save(output_dir / 'ScreenBreakMasks.png')
    make_atlas().save(output_dir / 'ScreenBreakImpactAtlas.png')
    make_vortex().save(output_dir / 'ScreenBreakVortex.png')


if __name__ == '__main__':
    generate()
