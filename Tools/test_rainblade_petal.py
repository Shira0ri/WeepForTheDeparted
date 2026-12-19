"""Tests for the actual original asset consumed by Rainblade's SpriteBatch draw."""
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

import generate_rainblade_petal as petal


class RainbladePetalTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.image = Image.open(petal.OUTPUT).convert("RGBA")
        cls.pixels = np.asarray(cls.image)
        cls.solid = cls.pixels[:, :, 3] >= 128

    def test_shipped_asset_is_deterministic_and_used_by_runtime(self):
        self.assertEqual(self.image.size, petal.SIZE)
        np.testing.assert_array_equal(self.pixels, np.asarray(petal.render()))
        draw = (petal.ROOT / "Common/Visuals/RainbladeFlowerSystem.Draw.cs").read_text()
        self.assertIn('WeepForTheDeparted/Assets/Textures/RainbladePetal', draw)
        self.assertNotIn('DrawPetalSegment', draw)

    def test_solid_broad_shoulder_and_hook(self):
        widths = self.solid.sum(axis=0)
        shoulder = int(widths.argmax())
        self.assertGreaterEqual(shoulder, 8 + 240 * .55)
        self.assertLessEqual(shoulder, 8 + 240 * .65)
        self.assertGreaterEqual(widths.max() / 240, .45)
        self.assertLessEqual(widths.max() / 240, .55)
        self.assertGreater(widths[150], widths[80])
        self.assertLess(widths[230], widths[210])
        self.assertLess(np.where(self.solid[:, 240])[0].mean(), 60)
        self.assertGreater(self.solid[64, 20:230].mean(), .95)

    def test_alpha_shading_and_rim_distribution(self):
        alpha = self.pixels[:, :, 3]
        self.assertEqual(alpha[0, 0], 0)
        self.assertEqual(alpha[64, 150], 255)
        self.assertGreater(self.pixels[35, 140, 0], self.pixels[64, 30, 0] + 50)
        self.assertGreater(self.pixels[10, 150, 1], self.pixels[120, 150, 1] + 50)
        self.assertLess(self.pixels[64, 30, 1], 30)
        for length in (24, 80):
            scaled = self.image.resize((length, max(1, round(length / 2))), Image.Resampling.LANCZOS)
            self.assertGreater(np.count_nonzero(np.asarray(scaled)[:, :, 3] > 200), length * 2)


if __name__ == '__main__':
    unittest.main()
