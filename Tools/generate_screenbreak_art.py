import math
import random
import struct
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

W, H = 960, 540
OUTPUT_DIR = Path(__file__).resolve().parents[1] / 'Assets' / 'Textures'


def _rgba8(channels):
    values = np.stack(channels, axis=-1)
    return Image.fromarray(np.rint(np.clip(values, 0.0, 1.0) * 255.0).astype(np.uint8), mode='RGBA')


def _encode_signed(values, extent):
    return np.clip(0.5 + np.asarray(values, dtype=np.float32) / (2.0 * extent), 0.0, 1.0)


def _write_shards(path, shards, anim_meta):
    if len(shards) != len(anim_meta):
        raise ValueError('Every CS3D shard must have animation metadata')
    with path.open('wb') as stream:
        stream.write(struct.pack('<4sIIf', b'CS3D', 1, len(shards), 820.0))
        for shard, metadata in zip(shards, anim_meta):
            vertices = shard['verts_local']
            tris = shard['tris']
            if len(vertices) > 65535 or len(tris) > 65535:
                raise ValueError('Shard exceeds CS3D v1 uint16 limits')
            stream.write(struct.pack('<i3f3f16fHH', shard['shard_id'], *shard['pivot'], *shard['base_rot'], *metadata, len(vertices), len(tris)))
            for vertex, radial, depth in zip(vertices, shard['vert_radial'], shard['vert_depth_t']):
                stream.write(struct.pack('<5f', *vertex, float(radial), float(depth)))
            for tri, face_type in zip(tris, shard['face_types']):
                stream.write(struct.pack('<3HB', *map(int, tri), int(face_type)))


def _woodcut_frame(index):
    rng = random.Random(5721 + index * 271)
    size = 512
    background = (222, 8, 12) if index < 3 else (250, 250, 247)
    ink = (7, 5, 7)
    image = Image.new('RGB', (size, size), background)
    draw = ImageDraw.Draw(image)
    cx = cy = size // 2
    base = [58, 83, 112, 97, 122, 53][index]
    points = []
    for i in range(180):
        angle = math.tau * i / 180
        radius = base * rng.uniform(0.66, 1.37)
        points.append((cx + math.cos(angle) * radius, cy + math.sin(angle) * radius * .72))
    draw.polygon(points, fill=ink)
    for _ in range(85 + index * 8):
        angle = rng.random() * math.tau
        start = rng.uniform(base * .45, base * 1.05)
        length = rng.uniform(45, 420)
        width = rng.uniform(1, 13)
        x, y = cx + math.cos(angle) * start, cy + math.sin(angle) * start * .72
        tip = (cx + math.cos(angle) * (start + length), cy + math.sin(angle) * (start + length) * .72)
        draw.polygon(((x - math.sin(angle) * width, y + math.cos(angle) * width), tip,
                      (x + math.sin(angle) * width * .5, y - math.cos(angle) * width * .5)), fill=ink)
    for _ in range(240):
        angle = rng.random() * math.tau
        distance = rng.uniform(base * .75, base * 2.3)
        x, y = cx + math.cos(angle) * distance, cy + math.sin(angle) * distance * .72
        radius = rng.uniform(.5, 3.5)
        draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=ink)
    if index == 4:
        points = []
        for i in range(120):
            angle = math.tau * i / 120
            radius = 62 * rng.uniform(.75, 1.2)
            points.append((cx + math.cos(angle) * radius, cy + math.sin(angle) * radius * .72))
        draw.polygon(points, fill=background)
    return image


def _make_atlas():
    atlas = Image.new('RGB', (1536, 1024))
    for index in range(6):
        atlas.paste(_woodcut_frame(index), ((index % 3) * 512, (index // 3) * 512))
    return atlas


def _make_vortex():
    rng = np.random.default_rng(719)
    h, w = 576, 1024
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x, y = (xx - w * .5) / w, (yy - h * .5) / h
    radius = np.sqrt(x * x + y * y) + 1e-5
    angle = np.arctan2(y, x)
    rays = np.zeros_like(radius)
    for k in range(1, 23):
        rays += np.cos(angle * k + rng.uniform(0, math.tau)) * (1 / k ** .65)
    rays = (rays - rays.min()) / (rays.max() - rays.min())
    core = np.exp(-radius * 7)
    red = np.clip(80 + 110 * rays + 105 * core, 0, 255)
    green = np.clip(4 + 26 * rays + 157 * core, 0, 255)
    blue = np.clip(10 + 30 * rays + 159 * core, 0, 255)
    return Image.fromarray(np.stack((red, green, blue), axis=-1).astype(np.uint8), 'RGB')


def generate(output_dir=OUTPUT_DIR):
    from screenbreak_v70 import config as cfg
    from screenbreak_v70.crater_atlas import prebake_crater_atlas, _prebake_cavity_and_underglow
    from screenbreak_v70.outer_slabs import prebake_outer_slabs
    from screenbreak_v70.snap1_spokes import prebake_snap1_spokes

    output_dir = Path(output_dir)
    output_dir.mkdir(parents=True, exist_ok=True)
    data_dir = output_dir.parent / 'Data'
    data_dir.mkdir(parents=True, exist_ok=True)
    crater = prebake_crater_atlas(seed=204)
    slabs = prebake_outer_slabs(seed=108)
    snap1 = prebake_snap1_spokes(seed=119)
    _, cavity_dark, underglow, rim_red, rim_spec = _prebake_cavity_and_underglow(cfg.CX, cfg.CY, cfg.R_BH)

    _rgba8((snap1['body'], crater['shatter_mask'], np.clip((snap1['arrival'] + .35) / 2.35, 0, 1), snap1['stress_core'])).save(output_dir / 'ScreenBreakMasks.png')
    _rgba8((snap1['emission'][:, :, 0] / 4, snap1['emission'][:, :, 1] / 4, snap1['stress'] / 2.5, crater['fault_occ'])).save(output_dir / 'ScreenBreakSnap1Emit.png')
    _rgba8((cavity_dark, underglow / 2, rim_red / 2, rim_spec)).save(output_dir / 'ScreenBreakCavity.png')
    _rgba8((crater['tear_occ'], crater['tear_wall_hdr'][:, :, 0] / 2.5, crater['tear_crest_mask'], crater['tear_glint_hdr'][:, :, 0])).save(output_dir / 'ScreenBreakCracks.png')
    _rgba8((_encode_signed(crater['pane_du'], 24), _encode_signed(crater['pane_dv'], 24), crater['pane_sheen'] / .30, crater['pane_dark'] / .35)).save(output_dir / 'ScreenBreakInnerPanes.png')
    mirror_codes = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    for code, pane in enumerate(slabs['mirror_ids'], start=4):
        mirror_codes[slabs['cell_id'] == pane] = code
    tier_codes = np.rint(np.clip(slabs['_meta_pack'][:, :, 1] + 1, 0, 3))
    categorical = np.where(mirror_codes > 0, mirror_codes, tier_codes)
    _rgba8((_encode_signed(slabs['slab_du'], 48), _encode_signed(slabs['slab_dv'], 48), slabs['slab_pop_delay'] / .50, categorical / 6)).save(output_dir / 'ScreenBreakOuterWarp.png')
    angles = np.arctan2(slabs['slab_tilt_ny'], slabs['slab_tilt_nx'])
    _rgba8((_encode_signed(slabs['slab_grad'], 1), _encode_signed(angles, math.pi), slabs['slab_red_catch'], slabs['outer_plate_mask'])).save(output_dir / 'ScreenBreakOuterShade.png')
    _rgba8((slabs['trench_dark_rgba'][:, :, 3], slabs['trench_crimson_rgb'][:, :, 0] / 1.65, slabs['silver_edge_glint'], slabs['_meta_pack'][:, :, 3] / 3.2)).save(output_dir / 'ScreenBreakOuterTrench.png')
    _write_shards(data_dir / 'ScreenBreakShards.bin', crater['shards'], crater['anim_meta'])
    _make_atlas().save(output_dir / 'ScreenBreakImpactAtlas.png')
    _make_vortex().save(output_dir / 'ScreenBreakVortex.png')
    for obsolete in ('ScreenBreakSeamColor.png', 'ScreenBreakCraterColor.png'):
        (output_dir / obsolete).unlink(missing_ok=True)


if __name__ == '__main__':
    generate()
