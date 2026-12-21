import hashlib
import struct
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

import generate_screenbreak_art as art


TEXTURES = (
    'ScreenBreakMasks.png',
    'ScreenBreakSnap1Emit.png',
    'ScreenBreakCavity.png',
    'ScreenBreakCracks.png',
    'ScreenBreakInnerPanes.png',
    'ScreenBreakOuterWarp.png',
    'ScreenBreakOuterShade.png',
    'ScreenBreakOuterTrench.png',
)


class ScreenBreakArtTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        cls.generated = Path(cls.temp.name) / 'Textures'
        art.generate(cls.generated)

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    def image_data(self, name):
        with Image.open(self.generated / name) as image:
            self.assertEqual((image.size, image.mode), ((960, 540), 'RGBA'))
            return np.asarray(image).copy()

    def test_all_packed_texture_shapes_and_ranges(self):
        for name in TEXTURES:
            with self.subTest(name=name):
                pixels = self.image_data(name)
                self.assertEqual(pixels.dtype, np.uint8)
                self.assertGreater(np.unique(pixels).size, 16)
                self.assertGreater(np.count_nonzero(pixels), 100)

    def test_aperture_clip_and_encoded_domains(self):
        cracks = self.image_data('ScreenBreakCracks.png')
        from screenbreak_v70 import config as cfg
        from screenbreak_v70.crater_atlas import _polygon_sdf, _REF_CAVITY_POLY

        sdf = _polygon_sdf(_REF_CAVITY_POLY, cfg.XX_GRID, cfg.YY_GRID)
        self.assertFalse(np.any(cracks[:, :, 0][sdf < -6.0]))
        self.assertGreater(np.max(cracks[:, :, 1]), 0)
        warp = self.image_data('ScreenBreakOuterWarp.png')
        valid_ids = {int(v) for v in np.unique(warp[:, :, 3])}
        expected_ids = {int(round(i * 255 / 6)) for i in range(7)}
        self.assertTrue(valid_ids.issubset(expected_ids), valid_ids - expected_ids)

    def test_binary_schema_and_face_classes(self):
        payload = (self.generated.parent / 'Data' / 'ScreenBreakShards.bin').read_bytes()
        magic, version, count, focal = struct.unpack_from('<4sIIf', payload)
        self.assertEqual((magic, version, count, focal), (b'CS3D', 1, 33, 820.0))
        offset = 16
        faces = set()
        for shard_id in range(count):
            record = struct.unpack_from('<i3f3f16fHH', payload, offset)
            offset += struct.calcsize('<i3f3f16fHH')
            self.assertEqual(record[0], shard_id)
            vertex_count, triangle_count = record[-2:]
            self.assertGreaterEqual(vertex_count, 10)
            self.assertGreaterEqual(triangle_count, 15)
            offset += vertex_count * struct.calcsize('<5f')
            for _ in range(triangle_count):
                i0, i1, i2, face = struct.unpack_from('<3HB', payload, offset)
                offset += struct.calcsize('<3HB')
                self.assertLess(max(i0, i1, i2), vertex_count)
                faces.add(face)
        self.assertEqual(offset, len(payload))
        self.assertEqual(faces, {0, 1, 2})

    def test_deterministic_regeneration(self):
        second = Path(self.temp.name) / 'Second'
        art.generate(second)
        for name in TEXTURES:
            first_hash = hashlib.sha256((self.generated / name).read_bytes()).digest()
            second_hash = hashlib.sha256((second / name).read_bytes()).digest()
            self.assertEqual(first_hash, second_hash, name)
        first = (self.generated.parent / 'Data' / 'ScreenBreakShards.bin').read_bytes()
        again = (second.parent / 'Data' / 'ScreenBreakShards.bin').read_bytes()
        self.assertEqual(hashlib.sha256(first).digest(), hashlib.sha256(again).digest())

    def test_legacy_textures_removed_and_kept_assets_untouched(self):
        for name in ('ScreenBreakSeamColor.png', 'ScreenBreakCraterColor.png'):
            self.assertFalse((self.generated / name).exists())
        for name, size, mode in (
            ('ScreenBreakImpactAtlas.png', (1536, 1024), 'RGB'),
            ('ScreenBreakVortex.png', (1024, 576), 'RGB'),
        ):
            with Image.open(self.generated / name) as image:
                self.assertEqual((image.size, image.mode), (size, mode))


if __name__ == '__main__':
    unittest.main()
