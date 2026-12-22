import math
import random
import struct
import zlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

W, H = 960, 540
OUTPUT_DIR = Path(__file__).resolve().parents[1] / 'Assets' / 'Textures'
PACKED_TEXTURE_NAMES = (
    'ScreenBreakMasks',
    'ScreenBreakSnap1Emit',
    'ScreenBreakCavity',
    'ScreenBreakCracks',
    'ScreenBreakInnerPanes',
    'ScreenBreakOuterWarp',
    'ScreenBreakOuterShade',
    'ScreenBreakOuterTrench',
)


def _rgba8_bytes(channels):
    values = np.stack(channels, axis=-1)
    if not np.all(np.isfinite(values)):
        raise ValueError('Cannot quantize nonfinite texture channels')
    return np.rint(np.clip(values, 0.0, 1.0) * 255.0).astype(np.uint8)


def _write_packed_textures(path, arrays):
    if len(arrays) != len(PACKED_TEXTURE_NAMES):
        raise ValueError('Expected 8 packed RGBA8 textures for CSBT')
    raw = bytearray()
    for arr in arrays:
        if arr.shape != (H, W, 4) or arr.dtype != np.uint8:
            raise ValueError(f'Invalid CSBT texture shape/dtype: {arr.shape} {arr.dtype}')
        raw.extend(arr.tobytes())
    compressed = zlib.compress(bytes(raw), level=6)
    with path.open('wb') as stream:
        stream.write(struct.pack('<4sIIII', b'CSBT', 1, len(arrays), W, H))
        stream.write(compressed)


def _encode_signed(values, extent):
    return np.clip(0.5 + np.asarray(values, dtype=np.float32) / (2.0 * extent), 0.0, 1.0)


def _write_shards(path, shards, anim_meta):
    if len(shards) != len(anim_meta):
        raise ValueError('Every CS3D shard must have animation metadata')
    with path.open('wb') as stream:
        stream.write(struct.pack('<4sIIf', b'CS3D', 2, len(shards), 820.0))
        for shard, metadata in zip(shards, anim_meta):
            vertices = shard['verts_local']
            tris = shard['tris']
            if len(vertices) > 65535 or len(tris) > 65535:
                raise ValueError('Shard exceeds CS3D v2 uint16 limits')
            stream.write(struct.pack('<i3f3f16fHH', shard['shard_id'], *shard['pivot'], *shard['base_rot'], *metadata, len(vertices), len(tris)))
            for vertex, radial, depth, uv, world_mask in zip(
                vertices,
                shard['vert_radial'],
                shard['vert_depth_t'],
                shard['vert_uv'],
                shard['vert_world_mask'],
            ):
                stream.write(struct.pack('<8f', *vertex, float(radial), float(depth), float(uv[0]), float(uv[1]), float(world_mask)))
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

    mirror_codes = np.zeros((cfg.H, cfg.W), dtype=np.float32)
    for code, pane in enumerate(slabs['mirror_ids'], start=4):
        mirror_codes[slabs['cell_id'] == pane] = code
    tier_codes = np.rint(np.clip(slabs['_meta_pack'][:, :, 1] + 1, 0, 3))
    categorical = np.where(mirror_codes > 0, mirror_codes, tier_codes)
    angles = np.arctan2(slabs['slab_tilt_ny'], slabs['slab_tilt_nx'])
    packed_textures = (
        _rgba8_bytes((snap1['body'], snap1['facet_glint'], np.clip((snap1['arrival'] + .25) / 1.75, 0, 1), snap1['stress_core'])),
        _rgba8_bytes((_encode_signed(snap1['pane_du'], 28), _encode_signed(snap1['pane_dv'], 28), snap1['rim_emit'] / 3.0, crater['fault_occ'])),
        _rgba8_bytes((cavity_dark, underglow / 2, rim_red / 2, rim_spec)),
        _rgba8_bytes((crater['tear_occ'], crater['tear_wall_hdr'][:, :, 0] / 2.5, crater['tear_crest_mask'], crater['tear_glint_hdr'][:, :, 0])),
        _rgba8_bytes((_encode_signed(crater['pane_du'], 24), _encode_signed(crater['pane_dv'], 24), crater['pane_sheen'] / .30, crater['pane_dark'] / .35)),
        _rgba8_bytes((_encode_signed(slabs['slab_du'], 48), _encode_signed(slabs['slab_dv'], 48), slabs['slab_pop_delay'] / .50, categorical / 6)),
        _rgba8_bytes((_encode_signed(slabs['slab_grad'], 1), _encode_signed(angles, math.pi), slabs['slab_red_catch'], slabs['outer_plate_mask'])),
        _rgba8_bytes((slabs['trench_dark_rgba'][:, :, 3], slabs['trench_crimson_rgb'][:, :, 0] / 1.65, slabs['silver_edge_glint'], slabs['_meta_pack'][:, :, 3] / 3.2)),
    )
    _write_packed_textures(data_dir / 'ScreenBreakTextures.bin', packed_textures)
    _write_shards(data_dir / 'ScreenBreakShards.bin', crater['shards'], crater['anim_meta'])
    _make_atlas().save(output_dir / 'ScreenBreakImpactAtlas.png')
    _make_vortex().save(output_dir / 'ScreenBreakVortex.png')
    for obsolete in ('ScreenBreakSeamColor.png', 'ScreenBreakCraterColor.png', *(f'{name}.png' for name in PACKED_TEXTURE_NAMES)):
        (output_dir / obsolete).unlink(missing_ok=True)


if __name__ == '__main__':
    generate()
