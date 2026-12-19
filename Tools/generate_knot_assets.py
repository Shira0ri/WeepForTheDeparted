"""Create source-assisted, mathematically reconstructed knot preview candidates."""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SIZE = 256
SCALE = 3
WORK = SIZE * SCALE
CENTER = WORK / 2

PALETTES = {
    "purple": ((99, 44, 208), (188, 116, 255), (255, 249, 255)),
    "ult-red": ((176, 29, 51), (255, 83, 94), (255, 201, 188)),
    "primary-slash": ((143, 24, 52), (255, 69, 105), (255, 238, 242)),
}

CANDIDATES = {
    "A-source-sweep": {"twist": 0.035, "radial": 0.012, "phase": 0.0},
    "B-gentle-curl": {"twist": 0.075, "radial": 0.018, "phase": 0.4},
    "C-open-flare": {"twist": 0.015, "radial": 0.026, "phase": 0.8},
}


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def union_source_bounds(base_alpha: Image.Image, slash_alpha: Image.Image) -> tuple[int, int, int, int] | None:
    bounds = []
    for alpha in (base_alpha, slash_alpha):
        visible = alpha.point(lambda value: 255 if value > 8 else 0).getbbox()
        if visible is not None:
            bounds.append(visible)
    if not bounds:
        return None
    return min(item[0] for item in bounds), min(item[1] for item in bounds), max(item[2] for item in bounds), max(item[3] for item in bounds)


def component_points(mask: np.ndarray, minimum_area: int = 1) -> list[list[tuple[int, int]]]:
    visited = np.zeros(mask.shape, dtype=bool)
    height, width = mask.shape
    components = []
    for y, x in zip(*np.nonzero(mask)):
        if visited[y, x]:
            continue
        component = [(int(y), int(x))]
        visited[y, x] = True
        for cy, cx in component:
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < height and 0 <= nx < width and mask[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        component.append((ny, nx))
        if len(component) >= minimum_area:
            components.append(component)
    return components


def remove_small_components(mask: np.ndarray, minimum_area: int = 16) -> np.ndarray:
    kept = np.zeros(mask.shape, dtype=bool)
    for component in component_points(mask, minimum_area):
        for y, x in component:
            kept[y, x] = True
    return kept


def connect_blade_gap(mask: Image.Image) -> Image.Image:
    pixels = np.asarray(mask) > 127
    components = sorted(component_points(pixels, 5), key=len, reverse=True)
    if len(components) == 1:
        return mask
    if len(components) != 2:
        raise ValueError(f"Expected two source slash fragments, found {len(components)}")
    first, second = components
    nearest = min(((a, b) for a in first for b in second), key=lambda pair: (pair[0][0] - pair[1][0]) ** 2 + (pair[0][1] - pair[1][1]) ** 2)
    (y0, x0), (y1, x1) = nearest
    dx, dy = x1 - x0, y1 - y0
    length = max(1.0, math.hypot(dx, dy))
    along = (dx / length, dy / length)
    normal = (-along[1], along[0])

    def half_width(component: list[tuple[int, int]], anchor: tuple[int, int]) -> float:
        transverse = []
        for y, x in component:
            offset_x, offset_y = x - anchor[1], y - anchor[0]
            if abs(offset_x * along[0] + offset_y * along[1]) <= 2.5:
                transverse.append(offset_x * normal[0] + offset_y * normal[1])
        return max(1.0, (max(transverse) - min(transverse)) / 2) if len(transverse) > 1 else 1.5

    start_width, end_width = half_width(first, (y0, x0)), half_width(second, (y1, x1))
    polygon = []
    for t, width in ((-0.08, start_width), (0.36, start_width * 0.75 + end_width * 0.25), (0.72, start_width * 0.25 + end_width * 0.75), (1.08, end_width)):
        cx, cy = x0 + dx * t, y0 + dy * t
        polygon.append((cx + normal[0] * width, cy + normal[1] * width))
    for t, width in ((1.08, end_width), (0.72, start_width * 0.25 + end_width * 0.75), (0.36, start_width * 0.75 + end_width * 0.25), (-0.08, start_width)):
        cx, cy = x0 + dx * t, y0 + dy * t
        polygon.append((cx - normal[0] * width, cy - normal[1] * width))
    bridge = Image.new("L", mask.size, 0)
    ImageDraw.Draw(bridge).polygon(polygon, fill=255)
    connected = Image.fromarray(np.maximum(np.asarray(mask), np.asarray(bridge)))
    if len(component_points(np.asarray(connected) > 127)) != 1:
        raise ValueError("Source slash fragments could not be joined into one blade")
    return connected


def fit_source_mask(mask: Image.Image, bounds: tuple[int, int, int, int], size: int) -> Image.Image:
    mask = mask.crop(bounds)
    extent = round(size * 0.80)
    scale = extent / max(mask.size)
    target = (max(1, round(mask.width * scale)), max(1, round(mask.height * scale)))
    mask = mask.resize(target, Image.Resampling.LANCZOS)
    canvas = Image.new("L", (size, size), 0)
    canvas.paste(mask, ((size - mask.width) // 2, (size - mask.height) // 2))
    return canvas


def source_features(base_path: Path, slash_path: Path, size: int = WORK) -> dict[str, Image.Image]:
    """Extract contour, central highlight, and slash from aligned source pixels."""
    with Image.open(base_path) as source:
        base = np.asarray(source.convert("RGBA"), dtype=np.uint8)
    with Image.open(slash_path) as source:
        slashed = np.asarray(source.convert("RGBA"), dtype=np.uint8)
    if base.shape != slashed.shape:
        raise ValueError("Base and slash sources must share dimensions for feature alignment")
    base_alpha_image = Image.fromarray(base[..., 3], "L")
    slash_alpha_image = Image.fromarray(slashed[..., 3], "L")
    base_bounds = base_alpha_image.point(lambda value: 255 if value > 8 else 0).getbbox()
    bounds = union_source_bounds(base_alpha_image, slash_alpha_image)
    if base_bounds is None or bounds is None:
        raise ValueError("Both source images must have visible alpha")
    x0, y0, x1, y1 = bounds
    base_rgb = base[y0:y1, x0:x1, :3].astype(np.int16)
    slash_rgb = slashed[y0:y1, x0:x1, :3].astype(np.int16)
    base_alpha = base[y0:y1, x0:x1, 3]
    slash_alpha = slashed[y0:y1, x0:x1, 3]
    yy, xx = np.mgrid[y0:y1, x0:x1]
    base_center_x, base_center_y = (base_bounds[0] + base_bounds[2] - 1) / 2, (base_bounds[1] + base_bounds[3] - 1) / 2
    radius = np.sqrt((xx - base_center_x) ** 2 + (yy - base_center_y) ** 2)
    core_region = radius <= max(base_bounds[2] - base_bounds[0], base_bounds[3] - base_bounds[1]) * 0.28
    core_mask = (base_rgb.min(axis=2) > 190) & (base_alpha > 64) & core_region
    changed = np.max(np.abs(slash_rgb - base_rgb), axis=2) > 30
    white_slash = (slash_rgb.min(axis=2) > 220) & (slash_alpha > 64) & changed
    white_slash = remove_small_components(white_slash)
    core_image = Image.fromarray(np.pad(core_mask.astype(np.uint8) * 255, ((y0, base.shape[0] - y1), (x0, base.shape[1] - x1))), "L")
    slash_image = Image.fromarray(np.pad(white_slash.astype(np.uint8) * 255, ((y0, base.shape[0] - y1), (x0, base.shape[1] - x1))), "L")
    blade_image = connect_blade_gap(slash_image)
    fitted = {
        "silhouette": fit_source_mask(base_alpha_image, bounds, size),
        "core": fit_source_mask(core_image, bounds, size),
        "blade": fit_source_mask(blade_image, bounds, size),
    }
    if fitted["core"].getbbox() is None or fitted["blade"].getbbox() is None:
        raise ValueError("Source pair did not yield detectable core and connected white blade features")
    return fitted


def polar_warp(mask: Image.Image, params: dict[str, float]) -> Image.Image:
    """Apply a bounded, five-fold polar contour warp using 2-D index arrays."""
    alpha = np.asarray(mask, dtype=np.float32)
    height, width = alpha.shape
    yy, xx = np.mgrid[0:height, 0:width].astype(np.float32)
    cx, cy = (width - 1) / 2, (height - 1) / 2
    dx, dy = xx - cx, yy - cy
    radius = np.sqrt(dx * dx + dy * dy)
    theta = np.arctan2(dy, dx)
    norm = np.clip(radius / (min(width, height) * 0.48), 0, 1)
    phase = params["phase"]
    src_radius = radius * (1 + params["radial"] * np.cos(5 * theta + phase) * norm)
    src_theta = theta + params["twist"] * norm
    sx = np.clip(cx + src_radius * np.cos(src_theta), 0, width - 1)
    sy = np.clip(cy + src_radius * np.sin(src_theta), 0, height - 1)
    x0, y0 = np.floor(sx).astype(np.int32), np.floor(sy).astype(np.int32)
    x1, y1 = np.minimum(x0 + 1, width - 1), np.minimum(y0 + 1, height - 1)
    fx, fy = sx - x0, sy - y0
    top = alpha[y0, x0] * (1 - fx) + alpha[y0, x1] * fx
    bottom = alpha[y1, x0] * (1 - fx) + alpha[y1, x1] * fx
    warped = top * (1 - fy) + bottom * fy
    return Image.fromarray(np.clip(warped, 0, 255).astype(np.uint8), "L")


def radial_rgb(colors: tuple[tuple[int, int, int], ...], size: int = WORK) -> np.ndarray:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    center = size / 2
    radius = np.sqrt((xx - center) ** 2 + (yy - center) ** 2) / (size * 0.42)
    t = np.clip(radius, 0, 1)
    stops = np.asarray(colors, dtype=np.float32)
    if len(colors) == 3:
        blend = np.clip(np.where(t < 0.62, t / 0.62, (t - 0.62) / 0.38), 0, 1)
        first = np.where(t < 0.62, 0, 1)
        rgb = stops[first] * (1 - blend[..., None]) + stops[first + 1] * blend[..., None]
    else:
        rgb = stops[0] * (1 - t[..., None]) + stops[-1] * t[..., None]
    return np.uint8(np.clip(rgb, 0, 255))


def radial_fill(mask: Image.Image, colors: tuple[tuple[int, int, int], ...]) -> Image.Image:
    rgba = np.concatenate((radial_rgb(colors, mask.width), np.asarray(mask, dtype=np.uint8)[..., None]), axis=2)
    return Image.fromarray(rgba, "RGBA")


def difference(left: Image.Image, right: Image.Image) -> Image.Image:
    return Image.fromarray(np.maximum(np.asarray(left, dtype=np.int16) - np.asarray(right, dtype=np.int16), 0).astype(np.uint8))


def core_layer(mask: Image.Image, state: str) -> Image.Image:
    colors = {"purple": (249, 245, 255), "ult-red": (255, 224, 228), "primary-slash": (202, 48, 62)}
    alpha = mask.filter(ImageFilter.GaussianBlur(0.45 * SCALE))
    if state == "ult-red":
        alpha = alpha.point(lambda value: value * 235 // 255)
    elif state == "primary-slash":
        alpha = alpha.point(lambda value: value * 150 // 255)
    return radial_fill(alpha, (colors[state], colors[state]))


def blade_axis(mask: Image.Image) -> tuple[np.ndarray, np.ndarray, float]:
    yy, xx = np.nonzero(np.asarray(mask) > 127)
    coords = np.column_stack((xx, yy)).astype(np.float32)
    center = coords.mean(axis=0)
    centered = coords - center
    _, vectors = np.linalg.eigh(centered.T @ centered)
    direction = vectors[:, -1]
    if direction[0] < 0:
        direction = -direction
    if direction[1] > 0:
        direction = -direction
    normal = np.array((direction[1], -direction[0]))
    projections = centered @ normal
    half_width = (float(projections.max()) - float(projections.min())) / 2 + 12
    return center, direction, half_width


def cut_corridor(blade: Image.Image) -> Image.Image:
    center, direction, half_width = blade_axis(blade)
    extent = math.hypot(*blade.size) * 1.5
    normal = np.array((direction[1], -direction[0]))
    start = center - direction * extent
    end = center + direction * extent
    points = [tuple(start + normal * half_width), tuple(end + normal * half_width), tuple(end - normal * half_width), tuple(start - normal * half_width)]
    corridor = Image.new("L", blade.size, 0)
    ImageDraw.Draw(corridor).polygon(points, fill=255)
    return corridor


def northwest_offset(mask: Image.Image, distance: float = 6.0) -> Image.Image:
    _, direction, _ = blade_axis(mask)
    normal = np.array((direction[1], -direction[0]))
    dx, dy = normal * distance
    return mask.transform(mask.size, Image.Transform.AFFINE, (1, 0, -dx, 0, 1, -dy), resample=Image.Resampling.BICUBIC)


def slash_layer(mask: Image.Image) -> Image.Image:
    layer = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    glow = mask.filter(ImageFilter.GaussianBlur(2 * SCALE)).point(lambda value: value * 190 // 255)
    layer.alpha_composite(radial_fill(glow, ((255, 102, 121), (255, 102, 121))))
    layer.alpha_composite(radial_fill(mask, ((255, 249, 251), (255, 249, 251))))
    return layer


def seam_layer(mask: Image.Image) -> Image.Image:
    seam = Image.new("RGBA", mask.size, (43, 8, 24, 0))
    seam.putalpha(mask.point(lambda value: value * 225 // 255))
    return seam


def topology_report(blade: np.ndarray, geometry: np.ndarray, material: np.ndarray, cut: np.ndarray, min_component_area: int = 6) -> dict[str, object]:
    blade_components = component_points(blade >= 128, min_component_area)
    geometry_components = component_points(geometry >= 1, min_component_area)
    blade_overlap = int(np.count_nonzero((geometry >= 1) & (blade >= 128)))
    corridor_at16 = int(np.count_nonzero((material >= 16) & (cut >= 128)))
    corridor_at32 = int(np.count_nonzero((material >= 32) & (cut >= 128)))
    corridor_at64 = (material >= 64) & (cut >= 128)
    material_cut_components = component_points(corridor_at64, min_component_area)
    centerline_overlap = int(np.count_nonzero((material >= 16) & (blade >= 128)))
    return {
        "blade_components": len(blade_components),
        "geometric_flower_halves": len(geometry_components),
        "material_components_at_64": len(component_points(material >= 64, min_component_area)),
        "flower_blade_overlap_pixels": blade_overlap,
        "material_centerline_overlap_pixels_at16": centerline_overlap,
        "corridor_antialias_pixels_at16": corridor_at16,
        "corridor_antialias_pixels_at32": corridor_at32,
        "corridor_antialias_pixels_at64": int(corridor_at64.sum()),
        "corridor_major_component_count_at64": len(material_cut_components),
        "cut_pixels": int(np.count_nonzero(cut >= 32)),
        "accepted": len(blade_components) == 1 and len(geometry_components) == 2 and blade_overlap == 0 and centerline_overlap == 0 and not material_cut_components,
    }


def verify_feature_topology(features: dict[str, Image.Image]) -> dict[str, dict[str, object]]:
    reports = {}
    for candidate in CANDIDATES:
        base_stages = topology_stages(features, candidate, 256)
        for size in (256, 128, 62):
            blade, geometry, material, cut = (
                stage.copy() if size == 256 else stage.resize((size, size), Image.Resampling.LANCZOS)
                for stage in base_stages
            )
            cut = cut.point(lambda value: 255 if value > 0 else 0)
            inverse = 255 - np.asarray(cut, dtype=np.uint16)
            geometry = Image.fromarray((np.asarray(geometry, dtype=np.uint16) * inverse // 255).astype(np.uint8), "L")
            material = Image.fromarray((np.asarray(material, dtype=np.uint16) * inverse // 255).astype(np.uint8), "L")
            report = topology_report(np.asarray(blade), np.asarray(geometry), np.asarray(material), np.asarray(cut))
            reports[f"{candidate}@{size}"] = report
            if not report["accepted"]:
                raise ValueError(f"Topology preflight rejected {candidate}@{size}: {report}")
    return reports


def topology_stages(features: dict[str, Image.Image], candidate: str, size: int) -> tuple[Image.Image, Image.Image, Image.Image, Image.Image]:
    masks = {name: polar_warp(mask, CANDIDATES[candidate]) for name, mask in features.items()}
    blade, silhouette, core = masks["blade"], masks["silhouette"], masks["core"]
    cut = cut_corridor(blade)
    inverse = 255 - np.asarray(cut, dtype=np.uint16)
    body = np.asarray(silhouette, dtype=np.uint16) * 24 // 255
    rim = np.asarray(difference(silhouette, silhouette.filter(ImageFilter.MinFilter(5))), dtype=np.uint16)
    core_alpha = np.asarray(core, dtype=np.uint16) * 150 // 255
    geometry = np.asarray(silhouette, dtype=np.uint16) * inverse // 255
    material = np.maximum.reduce((body, rim, core_alpha)) * inverse // 255
    return blade, Image.fromarray(geometry.astype(np.uint8), "L"), Image.fromarray(material.astype(np.uint8), "L"), cut


def build_knot_layers(features: dict[str, Image.Image], candidate: str, state: str) -> dict[str, Image.Image]:
    masks = {name: polar_warp(mask, CANDIDATES[candidate]) for name, mask in features.items()}
    silhouette, core, blade = masks["silhouette"], masks["core"], masks["blade"]
    cut = cut_corridor(blade) if state == "primary-slash" else Image.new("L", (WORK, WORK), 0)
    inverse = 255 - np.asarray(cut, dtype=np.uint16)
    rim = difference(silhouette, silhouette.filter(ImageFilter.MinFilter(5))).point(lambda value: min(255, round(value * 2.8)))
    body_alpha = np.asarray(silhouette, dtype=np.uint16) * 24 // 255 * inverse // 255
    core_alpha = np.asarray(core, dtype=np.uint16) * inverse // 255
    rim_alpha = np.asarray(rim, dtype=np.uint16) * inverse // 255
    flower = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    flower.alpha_composite(radial_fill(Image.fromarray(body_alpha.astype(np.uint8), "L"), PALETTES[state]))
    rim_layer = Image.new("RGBA", (WORK, WORK), (*PALETTES[state][1], 0))
    rim_layer.putalpha(Image.fromarray(rim_alpha.astype(np.uint8), "L"))
    flower.alpha_composite(rim_layer)
    flower.alpha_composite(core_layer(Image.fromarray(core_alpha.astype(np.uint8), "L"), state))
    geometry = Image.fromarray((np.asarray(silhouette, dtype=np.uint16) * inverse // 255).astype(np.uint8), "L")
    blade_layer = radial_fill(blade, ((255, 255, 255), (255, 255, 255))) if state == "primary-slash" else Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    seam = seam_layer(northwest_offset(blade)) if state == "primary-slash" else Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    return {"flower": flower, "geometry": geometry, "blade": blade_layer, "seam": seam, "cut": cut}


def apply_destination_cut(flower: Image.Image, geometry: Image.Image, cut: Image.Image) -> tuple[Image.Image, Image.Image, Image.Image]:
    cut = cut.point(lambda value: 255 if value > 0 else 0)
    inverse = 255 - np.asarray(cut, dtype=np.uint16)
    flower = flower.copy()
    alpha = np.asarray(flower.getchannel("A"), dtype=np.uint16) * inverse // 255
    flower.putalpha(Image.fromarray(alpha.astype(np.uint8), "L"))
    geometry_alpha = np.asarray(geometry, dtype=np.uint16) * inverse // 255
    return flower, Image.fromarray(geometry_alpha.astype(np.uint8), "L"), cut


def render_knot_layers(layers: dict[str, Image.Image], size: int, preserve_cut: bool = True) -> tuple[Image.Image, dict[str, Image.Image]]:
    resized = {name: layer.resize((size, size), Image.Resampling.LANCZOS) for name, layer in layers.items()}
    flower, geometry, cut = resized["flower"], resized["geometry"], resized["cut"]
    if preserve_cut:
        flower, geometry, cut = apply_destination_cut(flower, geometry, cut)
    canvas = flower.copy()
    canvas.alpha_composite(resized["seam"])
    canvas.alpha_composite(resized["blade"])
    diagnostics = {
        "blade": resized["blade"],
        "cut": cut,
        "cutflower-geometry": geometry,
        "cutflower": flower,
    }
    return canvas, diagnostics


def sw_cut_closeup(cutflower: Image.Image, final: Image.Image, blade: Image.Image) -> Image.Image:
    bounds = blade.getchannel("A").getbbox()
    if bounds is None:
        raise ValueError("Cannot make SW close-up without a blade")
    x0, _, _, y1 = bounds
    crop_size = 96
    left = max(0, min(SIZE - crop_size, x0 - 16))
    top = max(0, min(SIZE - crop_size, y1 - crop_size + 16))
    crop_box = (left, top, left + crop_size, top + crop_size)
    sheet = Image.new("RGB", (560, 330), (18, 15, 24))
    draw = ImageDraw.Draw(sheet)
    draw.text((18, 12), "SW CUT EDGE — compare with supplied user reference", font=font(16), fill=(237, 226, 248))
    for x, label, image in ((18, "cut flower / no blade", cutflower), (292, "final continuous blade", final)):
        draw.text((x, 42), label, font=font(13), fill=(190, 178, 205))
        crop = image.crop(crop_box).resize((250, 250), Image.Resampling.NEAREST)
        sheet.paste(crop, (x, 66), crop)
    return sheet


def font(size: int) -> ImageFont.ImageFont:
    try:
        return ImageFont.truetype("segoeui.ttf", size)
    except OSError:
        return ImageFont.load_default()


def comparison_sheet(assets: dict[tuple[str, str], Image.Image], previews: dict[tuple[str, str], Image.Image]) -> Image.Image:
    sheet = Image.new("RGB", (1560, 1310), (22, 19, 31))
    draw = ImageDraw.Draw(sheet)
    draw.text((42, 24), "SOURCE-ASSISTED CRIMSON KNOT — MATH RECONSTRUCTIONS", font=font(26), fill=(242, 232, 252))
    draw.text((42, 62), "Source alpha contours · controlled polar warps · procedural materials · no generative AI", font=font(14), fill=(177, 164, 193))
    states = [("purple", "PURPLE"), ("ult-red", "ULT RED"), ("primary-slash", "PRIMARY / SLASH")]
    cell_y = 108
    for candidate in CANDIDATES:
        draw.rounded_rectangle((32, cell_y, 1528, cell_y + 376), radius=16, fill=(34, 29, 46), outline=(70, 58, 88), width=2)
        draw.text((52, cell_y + 14), candidate, font=font(20), fill=(231, 217, 250))
        for index, (state, label) in enumerate(states):
            x = 52 + index * 490
            draw.text((x, cell_y + 49), label, font=font(13), fill=(184, 170, 202))
            hero = assets[(candidate, state)].resize((238, 238), Image.Resampling.LANCZOS)
            sheet.paste(hero, (x, cell_y + 72), hero)
            draw.text((x + 5, cell_y + 316), "62px · light", font=font(11), fill=(199, 190, 207))
            draw.text((x + 112, cell_y + 316), "62px · dark", font=font(11), fill=(199, 190, 207))
            mini = previews[(candidate, state)]
            light = Image.new("RGBA", (62, 62), (242, 239, 233, 255))
            dark = Image.new("RGBA", (62, 62), (13, 12, 20, 255))
            light.alpha_composite(mini)
            dark.alpha_composite(mini)
            sheet.paste(light.convert("RGB"), (x + 5, cell_y + 333))
            sheet.paste(dark.convert("RGB"), (x + 112, cell_y + 333))
        cell_y += 395
    draw.text((42, 1290), "Transparent RGBA exports · static source-faithful contours · red reserved for ult states", font=font(12), fill=(163, 152, 177))
    return sheet


def verify_saved_diagnostics(diagnostic_dir: Path) -> dict[str, dict[str, object]]:
    reports = {}
    for candidate in CANDIDATES:
        for size, suffix in ((SIZE, ""), (128, "__128px"), (62, "__62px")):
            blade_path = diagnostic_dir / f"{candidate}__blade{suffix}.png"
            flower_path = diagnostic_dir / f"{candidate}__cutflower{suffix}.png"
            cut_path = diagnostic_dir / f"{candidate}__cut{suffix}.png"
            with Image.open(blade_path) as image:
                blade = np.asarray(image.convert("RGBA").getchannel("A"))
            geometry_path = diagnostic_dir / f"{candidate}__cutflower-geometry{suffix}.png"
            with Image.open(geometry_path) as image:
                geometry = np.asarray(image.convert("L"))
            with Image.open(flower_path) as image:
                material = np.asarray(image.convert("RGBA").getchannel("A"))
            with Image.open(cut_path) as image:
                cut = np.asarray(image.convert("L"))
            if blade.shape != (size, size) or geometry.shape != (size, size) or material.shape != (size, size) or cut.shape != (size, size):
                raise ValueError(f"Diagnostic dimensions mismatch for {candidate}@{size}")
            report = topology_report(blade, geometry, material, cut)
            reports[f"{candidate}@{size}"] = report
            if not report["accepted"]:
                raise ValueError(f"Saved PNG topology rejected {candidate}@{size}: {report}")
    return reports


def generate(source_path: Path, slash_path: Path, out_dir: Path) -> dict[str, object]:
    out_dir.mkdir(parents=True, exist_ok=True)
    features = source_features(source_path, slash_path, size=SIZE)
    preflight = verify_feature_topology(features)
    features = source_features(source_path, slash_path)
    assets: dict[tuple[str, str], Image.Image] = {}
    previews: dict[tuple[str, str], Image.Image] = {}
    runtime: dict[tuple[str, str], Image.Image] = {}
    diagnostics: dict[str, Image.Image] = {}
    for candidate in CANDIDATES:
        for state in PALETTES:
            layers = build_knot_layers(features, candidate, state)
            image, stages = render_knot_layers(layers, SIZE)
            preview, preview_stages = render_knot_layers(layers, 62)
            runtime_image, runtime_stages = render_knot_layers(layers, 128)
            assets[(candidate, state)] = image
            previews[(candidate, state)] = preview
            runtime[(candidate, state)] = runtime_image
            if state == "primary-slash":
                for stage_name, stage_image in stages.items():
                    diagnostics[f"{candidate}__{stage_name}"] = stage_image
                for stage_name, stage_image in preview_stages.items():
                    diagnostics[f"{candidate}__{stage_name}__62px"] = stage_image
                for stage_name, stage_image in runtime_stages.items():
                    diagnostics[f"{candidate}__{stage_name}__128px"] = stage_image
                diagnostics[f"{candidate}__sw-cut-closeup"] = sw_cut_closeup(stages["cutflower"], image, stages["blade"])
                for size, stage_map in ((SIZE, stages), (128, runtime_stages), (62, preview_stages)):
                    report = topology_report(
                        np.asarray(stage_map["blade"].getchannel("A")),
                        np.asarray(stage_map["cutflower-geometry"]),
                        np.asarray(stage_map["cutflower"].getchannel("A")),
                        np.asarray(stage_map["cut"]),
                    )
                    if not report["accepted"]:
                        raise ValueError(f"Rendered topology rejected {candidate}@{size}: {report}")
    for (candidate, state), image in assets.items():
        image.save(out_dir / f"{candidate}__{state}.png", format="PNG", optimize=True)
    preview_dir = out_dir / "previews-62"
    preview_dir.mkdir(exist_ok=True)
    for (candidate, state), image in previews.items():
        image.save(preview_dir / f"{candidate}__{state}.png", format="PNG", optimize=True)
    runtime_preview_dir = out_dir / "previews-128"
    runtime_preview_dir.mkdir(exist_ok=True)
    for (candidate, state), image in runtime.items():
        image.save(runtime_preview_dir / f"{candidate}__{state}.png", format="PNG", optimize=True)
    diagnostic_dir = out_dir / "diagnostics"
    diagnostic_dir.mkdir(exist_ok=True)
    for name, image in diagnostics.items():
        image.save(diagnostic_dir / f"{name}.png", format="PNG", optimize=True)
    exported_topology = verify_saved_diagnostics(diagnostic_dir)
    comparison_sheet(assets, previews).save(out_dir / "comparison-sheet.png", format="PNG", optimize=True)
    png_paths = sorted(out_dir.rglob("*.png"))
    script_path = Path(__file__).resolve()
    manifest = {
        "purpose": "Preview-only, source-assisted mathematical reconstruction; not game-ready content.",
        "geometry": "Aligned source alpha contour, central brightness feature mask, and a continuous white blade assembled from two source-derived bright slash fragments; deterministic subtle polar warps apply identically to each mask.",
        "topology_acceptance": {
            "source_mask_preflight": preflight,
            "saved_stage_pngs": exported_topology,
            "stage_sizes_pixels": [256, 128, 62],
            "native_previews": "High-resolution flower/blade/cut layers are resampled independently to each destination grid; the independent cut mask is reapplied there. Runtime exports are 128px (2x supersampled for 62px / 74px boss display).",
            "blade_alpha_threshold": 128,
            "geometric_flower_support_threshold": 1,
            "visible_material_component_report_threshold": 64,
            "visible_material_centerline_threshold": 16,
            "cut_corridor_verification_threshold": 128,
            "antialias_corridor_reporting_thresholds": [16, 32, 64],
            "minimum_component_area_pixels": 6,
            "required_blade_components": 1,
            "required_geometric_flower_halves": 2,
            "required_flower_blade_overlap_pixels": 0,
            "destination_grid_cut_reapplied": True,
            "required_material_centerline_overlap_pixels_at16": 0,
            "required_corridor_major_components_at64": 0,
            "antialias_speck_component_area_exclusive_minimum": 6,
        },
        "source_extraction": {
            "shared_alpha_crop_threshold_exclusive": 8,
            "fit_long_axis_fraction": 0.80,
            "core_min_rgb_channel_exclusive": 190,
            "core_alpha_exclusive": 64,
            "core_region_radius_fraction_of_base_long_axis": 0.28,
            "shared_crop": "union of base and slash alpha bounds above threshold",
            "slash_min_rgb_channel_exclusive": 220,
            "slash_alpha_exclusive": 64,
            "slash_vs_base_max_channel_delta_exclusive": 30,
            "slash_min_connected_component_area_source_pixels": 16,
            "cut_corridor": "source-axis-aligned strip extended across the full canvas",
            "cut_halfwidth_extra_work_pixels": 12,
            "northwest_seam_offset_work_pixels": 6,
        },
        "inputs": [
            {"role": "purple-base-alpha-and-core-mask", "filename": source_path.name, "sha256": sha256(source_path)},
            {"role": "purple-slash-feature-mask", "filename": slash_path.name, "sha256": sha256(slash_path)},
        ],
        "method": "Source RGB is used only to extract alpha/brightness/difference masks; a tapered geometric bridge reconnects the two bright slash fragments across the core. The full flower and glow are cut by a separate corridor, with a northwest-offset seam; no source texture or generative-AI image production.",
        "reproducibility": {
            "deterministic": True,
            "command": "python Tools/generate_knot_assets.py --source <base.png> --slash-source <slashed.png> --out-dir <output-directory>",
            "rasterization": "Pillow/NumPy; 3x supersampling to 256x256 RGBA; bounded 768x768 float32 warp grids.",
            "generator": "Tools/generate_knot_assets.py",
            "generator_sha256": sha256(script_path),
            "candidate_parameters": CANDIDATES,
        },
        "clearance": "Source-derived preview; this manifest is not legal clearance or provenance certification.",
        "outputs": {path.relative_to(out_dir).as_posix(): sha256(path) for path in png_paths},
    }
    (out_dir / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    return manifest


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True, help="Unslashed RGBA PNG supplying alpha contour and core mask")
    parser.add_argument("--slash-source", type=Path, required=True, help="Aligned slashed PNG supplying the white slash feature mask")
    parser.add_argument("--out-dir", type=Path, required=True)
    args = parser.parse_args()
    generate(args.source, args.slash_source, args.out_dir)


if __name__ == "__main__":
    main()
