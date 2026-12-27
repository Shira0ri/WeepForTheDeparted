import hashlib
import struct
import tempfile
import unittest
import warnings
import zlib
from pathlib import Path

import numpy as np
from PIL import Image

import generate_screenbreak_art as art


TEXTURES = art.PACKED_TEXTURE_NAMES


class ScreenBreakArtTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        cls.generated = Path(cls.temp.name) / 'Textures'
        art.generate(cls.generated)
        cls.packed = cls._load_packed(cls.generated.parent / 'Data' / 'ScreenBreakTextures.bin')

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    @staticmethod
    def _load_packed(path):
        payload = path.read_bytes()
        magic, version, count, width, height = struct.unpack_from('<4sIIII', payload, 0)
        if (magic, version, count, width, height) != (b'CSBT', 1, len(TEXTURES), 960, 540):
            raise AssertionError(f'Unexpected CSBT header: {(magic, version, count, width, height)}')
        raw = zlib.decompress(payload[20:])
        stride = width * height * 4
        if len(raw) != count * stride:
            raise AssertionError(f'Unexpected CSBT payload size: {len(raw)}')
        result = {}
        for index, name in enumerate(TEXTURES):
            chunk = raw[index * stride:(index + 1) * stride]
            result[name] = np.frombuffer(chunk, dtype=np.uint8).reshape((height, width, 4)).copy()
        return result

    def image_data(self, name):
        return self.packed[name]

    def test_default_snap1_prebake_has_only_finite_channels_and_no_runtime_warnings(self):
        from screenbreak_v70.snap1_spokes import prebake_snap1_spokes

        with warnings.catch_warnings(record=True) as caught:
            warnings.simplefilter('always', RuntimeWarning)
            snap = prebake_snap1_spokes()
        self.assertFalse([warning for warning in caught if issubclass(warning.category, RuntimeWarning)])
        for name, channel in snap.items():
            if isinstance(channel, np.ndarray):
                with self.subTest(channel=name):
                    self.assertTrue(np.all(np.isfinite(channel)))

    def test_quantization_rejects_nonfinite_channels(self):
        for value in (np.nan, np.inf, -np.inf):
            with self.subTest(value=value), self.assertRaisesRegex(ValueError, 'nonfinite'):
                art._rgba8_bytes((np.array([[value]]),))

    def test_all_packed_texture_shapes_and_ranges(self):
        for name in TEXTURES:
            with self.subTest(name=name):
                pixels = self.image_data(name)
                self.assertEqual((pixels.shape, pixels.dtype), ((540, 960, 4), np.uint8))
                self.assertGreater(np.unique(pixels).size, 16)
                self.assertGreater(np.count_nonzero(pixels), 100)
                # Verify lossless packing preserves RGB channels even when A == 0
                zero_a = pixels[:, :, 3] == 0
                if name in ('ScreenBreakCavity', 'ScreenBreakCracks', 'ScreenBreakMasks', 'ScreenBreakInnerPanes'):
                    self.assertGreater(np.count_nonzero(pixels[:, :, :3][zero_a]), 1000)

    def test_offcenter_v70_cavity_slope_and_aperture_clip(self):
        import math
        cracks = self.image_data('ScreenBreakCracks')
        cavity = self.image_data('ScreenBreakCavity')
        from screenbreak_v70 import config as cfg
        from screenbreak_v70.crater_atlas import _polygon_sdf, _REF_CAVITY_POLY, _SLASH_SLOPE

        self.assertEqual((cfg.CX, cfg.CY), (340.0, 228.0))
        self.assertAlmostEqual(_SLASH_SLOPE, math.tan(cfg.SEAM_ANG), places=6)
        ys, xs = np.where(cavity[:, :, 0] > 128)
        self.assertAlmostEqual(float(xs.mean()), 340.0, delta=40.0)
        self.assertAlmostEqual(float(ys.mean()), 228.0, delta=35.0)
        sdf = _polygon_sdf(_REF_CAVITY_POLY, cfg.XX_GRID, cfg.YY_GRID)
        self.assertFalse(np.any(cracks[:, :, 0][sdf < -6.0]))
        self.assertGreater(np.max(cracks[:, :, 1]), 0)
        warp = self.image_data('ScreenBreakOuterWarp')
        valid_ids = {int(v) for v in np.unique(warp[:, :, 3])}
        expected_ids = {int(round(i * 255 / 6)) for i in range(7)}
        self.assertTrue(valid_ids.issubset(expected_ids), valid_ids - expected_ids)
        for mirror_code in (4, 5, 6):
            self.assertIn(int(round(mirror_code * 255 / 6)), valid_ids)

    def test_binary_schema_and_face_classes(self):
        payload = (self.generated.parent / 'Data' / 'ScreenBreakShards.bin').read_bytes()
        magic, version, count, focal = struct.unpack_from('<4sIIf', payload)
        self.assertEqual((magic, version, count, focal), (b'CS3D', 2, 33, 820.0))
        offset = 16
        faces = set()
        reflective_vertices = 0
        for shard_id in range(count):
            record = struct.unpack_from('<i3f3f16fHH', payload, offset)
            offset += struct.calcsize('<i3f3f16fHH')
            self.assertEqual(record[0], shard_id)
            pull_snap, pull_suck, z_snap, z_suck = record[12:16]
            self.assertGreater(pull_snap, 0.0)
            self.assertGreater(pull_suck, 0.0)
            self.assertGreater(z_snap, 0.0)
            self.assertGreater(z_suck, 0.0)
            vertex_count, triangle_count = record[-2:]
            self.assertGreaterEqual(vertex_count, 10)
            self.assertGreaterEqual(triangle_count, 15)
            for _ in range(vertex_count):
                _, _, _, _, _, u, v, world_mask = struct.unpack_from('<8f', payload, offset)
                offset += struct.calcsize('<8f')
                self.assertGreaterEqual(u, 0.0)
                self.assertLessEqual(u, 1.0)
                self.assertGreaterEqual(v, 0.0)
                self.assertLessEqual(v, 1.0)
                self.assertGreaterEqual(world_mask, 0.0)
                self.assertLessEqual(world_mask, 0.50)
                if world_mask > 0.10:
                    reflective_vertices += 1
            for _ in range(triangle_count):
                i0, i1, i2, face = struct.unpack_from('<3HB', payload, offset)
                offset += struct.calcsize('<3HB')
                self.assertLess(max(i0, i1, i2), vertex_count)
                faces.add(face)
        self.assertEqual(offset, len(payload))
        self.assertEqual(faces, {0, 1, 2})
        self.assertGreater(reflective_vertices, 100)

    def test_deterministic_regeneration(self):
        second = Path(self.temp.name) / 'Second'
        art.generate(second)
        for name in ('ScreenBreakTextures.bin', 'ScreenBreakShards.bin'):
            first = (self.generated.parent / 'Data' / name).read_bytes()
            again = (second.parent / 'Data' / name).read_bytes()
            self.assertEqual(hashlib.sha256(first).digest(), hashlib.sha256(again).digest(), name)

    def test_legacy_textures_removed_and_kept_assets_untouched(self):
        for name in ('ScreenBreakSeamColor.png', 'ScreenBreakCraterColor.png', *(f'{n}.png' for n in TEXTURES)):
            self.assertFalse((self.generated / name).exists())
        for name, size, mode in (
            ('ScreenBreakImpactAtlas.png', (1536, 1024), 'RGB'),
            ('ScreenBreakVortex.png', (1024, 576), 'RGB'),
        ):
            with Image.open(self.generated / name) as image:
                self.assertEqual((image.size, image.mode), (size, mode))


if __name__ == '__main__':
    unittest.main()
