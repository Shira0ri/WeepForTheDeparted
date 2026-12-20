"""Asset contracts for the deterministic original Rainblade flower art."""
import unittest
import numpy as np
from PIL import Image
import generate_rainblade_petal as petal


class RainbladePetalTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.images = petal.render()

    def test_shipped_assets_match_generator(self):
        for name, image in self.images.items():
            with self.subTest(name=name):
                expected = (256, 384) if 'Petal' in name else (128, 128)
                self.assertEqual(image.size, expected)
                np.testing.assert_array_equal(np.asarray(image), np.asarray(Image.open(petal.TEXTURES / name)))

    def test_atlas_has_distinct_symmetrical_gossamer_petals_and_emissive_rims(self):
        bodies = np.asarray(self.images['RainbladePetal.png'])
        glows = np.asarray(self.images['RainbladePetalGlow.png'])
        for row in range(3):
            body = bodies[row * 128:(row + 1) * 128]
            glow = glows[row * 128:(row + 1) * 128]
            self.assertGreater(np.count_nonzero(body[:, :, 3] > 60), 6500)
            self.assertLess(body[64, 150, 3], 210)
            self.assertGreater(body[64, 150, 0], 150)
            self.assertLess(body[64, 150, 1], 70)
            self.assertGreater(glow[64, 12, 0], 180)
            self.assertGreater(glow[:, :, 0].max(), 240)
            self.assertGreater(glow[:, :, 1].max(), 180)
            self.assertTrue(np.all(glow[glow[:, :, 3] == 0] == 0))
            # Verify top/bottom symmetry around the horizontal midline.
            top_alpha = body[:64, :, 3]
            bot_alpha = body[127:63:-1, :, 3]
            self.assertLess(np.abs(top_alpha.astype(int) - bot_alpha.astype(int)).mean(), 2.0)
        self.assertFalse(np.array_equal(bodies[:128], bodies[128:256]))
        self.assertFalse(np.array_equal(bodies[128:256], bodies[256:]))

    def test_diamond_void_and_passes(self):
        core = np.asarray(self.images['RainbladeCore.png'])
        self.assertLess(core[64, 64, 0], 15)
        self.assertGreater(core[64, 75, 0], 200)
        self.assertLess(core[0, 0, 3], 1)
        self.assertEqual(np.asarray(self.images['RainbladeCoreGlow.png'])[64, 64, 3], 0)
        draw = (petal.ROOT / 'Common/Visuals/RainbladeFlowerSystem.Draw.cs').read_text()
        for name in self.images:
            self.assertIn(name.removesuffix('.png'), draw)
        self.assertIn('BlendState.AlphaBlend', draw)
        self.assertIn('BlendState.Additive', draw)


if __name__ == '__main__':
    unittest.main()
