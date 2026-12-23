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

    def test_atlas_has_luminous_petals_and_outside_bloom(self):
        bodies = np.asarray(self.images['RainbladePetal.png'])
        glows = np.asarray(self.images['RainbladePetalGlow.png'])
        for row in range(3):
            body = bodies[row * 128:(row + 1) * 128]
            glow = glows[row * 128:(row + 1) * 128]
            self.assertGreater(np.count_nonzero(body[:, :, 3] > 60), 6500)
            self.assertGreater(body[64, 25, 0], 215)
            self.assertGreater(body[64, 140, 0], body[64, 220, 0])
            self.assertLess(body[:, :, 1].max(), 40)
            self.assertGreater(np.count_nonzero((body[:, :, 3] == 0) & (glow[:, :, 3] > 2)), 100)
            self.assertGreater(glow[:, 220:, 3].max(), 30)
            self.assertEqual(glow[0, :, 3].max(), 0)
            self.assertEqual(glow[-1, :, 3].max(), 0)
            self.assertEqual(glow[:, -1, 3].max(), 0)
            self.assertTrue(np.all(glow[glow[:, :, 3] == 0] == 0))
        np.testing.assert_array_equal(bodies[:128, :, 3], bodies[128:256, :, 3])
        np.testing.assert_array_equal(bodies[:128, :, 3], bodies[256:, :, 3])
        self.assertFalse(np.array_equal(bodies[:128], bodies[128:256]))

    def test_hollow_diamond_and_passes(self):
        core = np.asarray(self.images['RainbladeCore.png'])
        self.assertEqual(core[64, 64, 3], 255)
        self.assertLess(core[64, 78, 0], 100)
        np.testing.assert_array_equal(core[64, 64, :3], [0, 0, 0])
        self.assertLess(core[0, 0, 3], 1)
        core_glow = np.asarray(self.images['RainbladeCoreGlow.png'])
        self.assertGreater(core_glow[64, 64, 3], 0)
        self.assertEqual(core[64, 85, 3], 0)
        self.assertGreater(core_glow[64, 85, 3], 0)
        draw = (petal.ROOT / 'Common/Visuals/RainbladeFlowerSystem.Draw.cs').read_text()
        for name in self.images:
            self.assertIn(name.removesuffix('.png'), draw)
        self.assertIn('BlendState.AlphaBlend', draw)
        self.assertIn('BlendState.Additive', draw)


if __name__ == '__main__':
    unittest.main()
