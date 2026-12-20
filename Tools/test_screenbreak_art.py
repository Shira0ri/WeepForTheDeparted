import hashlib
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

import generate_screenbreak_art as art


class ScreenBreakArtTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        cls.generated = Path(cls.temp.name)
        art.generate(cls.generated)

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    def image(self, name):
        return Image.open(self.generated / name)

    def test_deterministic_and_shapes(self):
        specs = {
            'ScreenBreakSeamColor.png': ((1600, 900), 'RGBA'),
            'ScreenBreakCraterColor.png': ((1600, 900), 'RGBA'),
            'ScreenBreakMasks.png': ((1280, 720), 'RGBA'),
            'ScreenBreakImpactAtlas.png': ((1536, 1024), 'RGB'),
            'ScreenBreakVortex.png': ((1024, 576), 'RGB'),
        }
        for name, (size, mode) in specs.items():
            with self.subTest(name=name):
                with self.image(name) as image:
                    self.assertEqual((image.size, image.mode), (size, mode))
                digest = lambda p: hashlib.sha256(p.read_bytes()).digest()
                self.assertEqual(digest(self.generated / name), digest(art.OUTPUT_DIR / name))

    def test_clean_transparent_color(self):
        for name in ('ScreenBreakSeamColor.png', 'ScreenBreakCraterColor.png'):
            with self.subTest(name=name), self.image(name) as image:
                pixels = np.asarray(image)
                self.assertGreater(np.count_nonzero(pixels[:, :, 3] == 0), pixels.shape[0] * pixels.shape[1] // 10)
                self.assertGreater(np.count_nonzero(pixels[:, :, 3]), 1000)
                rgb = pixels[:, :, :3].astype(np.int16)
                green = (rgb[:, :, 1] > 150) & (rgb[:, :, 1] > rgb[:, :, 0] * 1.5) & (rgb[:, :, 1] > rgb[:, :, 2] * 1.5)
                self.assertFalse(np.any(green & (pixels[:, :, 3] > 0)))
                self.assertFalse(np.any(rgb[pixels[:, :, 3] == 0]))

    def test_reveal_and_refraction(self):
        with self.image('ScreenBreakMasks.png') as image:
            data = np.asarray(image)
            for i in (0, 1):
                self.assertGreater(np.count_nonzero(data[:, :, i] > 128), 1000)
            for i in (2, 3):
                self.assertGreater(np.std(data[:, :, i]), 5)
                self.assertGreater(len(np.unique(data[:, :, i])), 20)
            self.assertGreater(data[360, 640, 0], 128)

    def test_atlas_signatures(self):
        with self.image('ScreenBreakImpactAtlas.png') as image:
            frames = [np.asarray(image.crop(((i % 3)*512, (i // 3)*512, (i % 3+1)*512, (i // 3+1)*512))) for i in range(6)]
            signatures = {hashlib.sha256(frame.tobytes()).digest() for frame in frames}
            self.assertEqual(len(signatures), 6)
            for frame in frames[:3]:
                self.assertGreater(np.mean(frame[:, :, 0]) - np.mean(frame[:, :, 1]), 25)
            for frame in frames[3:]:
                self.assertLess(abs(np.mean(frame[:, :, 0]) - np.mean(frame[:, :, 1])), 2)
                self.assertGreater(frame.std(), 40)


if __name__ == '__main__':
    unittest.main()
