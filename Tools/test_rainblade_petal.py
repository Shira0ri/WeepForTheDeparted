"""Asset contracts for the deterministic Crimson Knot Rainblade flower art."""
import unittest
import numpy as np
from PIL import Image
import generate_rainblade_petal as petal


class RainbladePetalTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.images = petal.render()

    def test_shipped_assets_match_generator(self):
        pw, ph = petal.PETAL_OUT_SIZE
        expected_sizes = {
            'RainbladePetal.png': (pw, ph * petal.PETAL_ROWS),
            'RainbladePetalGlow.png': (pw, ph * petal.PETAL_ROWS),
            'RainbladeCore.png': (petal.CORE_SIZE, petal.CORE_SIZE),
            'RainbladeCoreGlow.png': (petal.CORE_SIZE, petal.CORE_SIZE),
            'RainbladeCoreFlash.png': (petal.CORE_SIZE, petal.CORE_SIZE),
            'RainbladeVoidHalo.png': (petal.HALO_SIZE, petal.HALO_SIZE),
        }
        for name, image in self.images.items():
            with self.subTest(name=name):
                self.assertEqual(image.size, expected_sizes[name])
                np.testing.assert_array_equal(
                    np.asarray(image),
                    np.asarray(Image.open(petal.TEXTURES / name)),
                )

    def test_petal_sector_and_rim_accents(self):
        # Exact cubic Bezier polygon stays strictly inside +-36 deg sector beyond r=0.28L.
        all_pts = np.vstack([
            petal.cubic(
                [(petal.PETAL_ROOT_X_HI + x * petal.PETAL_LENGTH_HI, petal.PETAL_HI_SIZE[1] * 0.5 + y * petal.PETAL_LENGTH_HI) for x, y in petal.UPPER_REL],
                samples=90,
            ),
            petal.cubic(
                [(petal.PETAL_ROOT_X_HI + x * petal.PETAL_LENGTH_HI, petal.PETAL_HI_SIZE[1] * 0.5 + y * petal.PETAL_LENGTH_HI) for x, y in petal.LOWER_REL],
                samples=90,
            )[1:],
        ])
        pdx = (all_pts[:, 0] - petal.PETAL_ROOT_X_HI) / petal.PETAL_LENGTH_HI
        pdy = (all_pts[:, 1] - petal.PETAL_HI_SIZE[1] * 0.5) / petal.PETAL_LENGTH_HI
        pr = np.hypot(pdx, pdy)
        pang = np.degrees(np.abs(np.arctan2(pdy, np.maximum(pdx, 1e-6))))
        self.assertLessEqual(float(pang[pr > 0.28].max()), 36.2)

        mask, _, _, rx, cy_p, L = petal.build_petal_mask()
        ys, xs = np.nonzero(mask > 0.5)
        dx = (xs - rx) / L
        dy = (ys - cy_p) / L
        r = np.hypot(dx, dy)
        ang = np.degrees(np.abs(np.arctan2(dy, np.maximum(dx, 1e-6))))
        self.assertLessEqual(float(ang[r > 0.28].max()), 36.2)
        # Clockwise-hooked flame tip sits below centerline (+Y in screen space).
        tip_mask = dx > 0.96
        self.assertGreater(float(dy[tip_mask].mean()), 0.10)

        bodies = np.asarray(self.images['RainbladePetal.png'])
        glows = np.asarray(self.images['RainbladePetalGlow.png'])
        ph = petal.PETAL_OUT_SIZE[1]
        for row in range(petal.PETAL_ROWS):
            body = bodies[row * ph : (row + 1) * ph]
            glow = glows[row * ph : (row + 1) * ph]
            self.assertGreater(np.count_nonzero(body[:, :, 3] > 60), 12000)
            self.assertGreater(np.count_nonzero((body[:, :, 3] == 0) & (glow[:, :, 3] > 2)), 200)
            self.assertEqual(glow[0, :, 3].max(), 0)
            self.assertEqual(glow[-1, :, 3].max(), 0)
            self.assertEqual(glow[:, -1, 3].max(), 0)
            self.assertTrue(np.all(glow[glow[:, :, 3] == 0] == 0))
            self.assertGreater(body[:, :, 1].max(), 35)
        np.testing.assert_array_equal(bodies[:ph, :, 3], bodies[ph : ph * 2, :, 3])
        np.testing.assert_array_equal(bodies[:ph, :, 3], bodies[ph * 2 :, :, 3])
        self.assertFalse(np.array_equal(bodies[:ph], bodies[ph : ph * 2]))

    def test_bold_diamond_flash_and_draw_passes(self):
        core = np.asarray(self.images['RainbladeCore.png'])
        core_glow = np.asarray(self.images['RainbladeCoreGlow.png'])
        core_flash = np.asarray(self.images['RainbladeCoreFlash.png'])
        mid = petal.CORE_SIZE // 2
        self.assertEqual(core[mid, mid, 3], 255)
        self.assertLess(int(core[mid, mid, :3].max()), 8)
        self.assertEqual(core[0, 0, 3], 0)
        # Vertically taller 4-point diamond: top vertex reaches further than right vertex.
        top_ys = np.nonzero(core[:, mid, 3] > 128)[0]
        right_xs = np.nonzero(core[mid, :, 3] > 128)[0]
        self.assertGreater(mid - top_ys.min(), right_xs.max() - mid)
        self.assertEqual(core_glow[mid, mid, 3], 0)
        self.assertGreater(core_glow[:, mid, 3].max(), 180)
        self.assertGreater(core_flash[mid, mid, 3], 180)
        self.assertGreater(core_flash[mid, mid, 1], 190)

        draw = (petal.ROOT / 'Common/Visuals/RainbladeFlowerSystem.Draw.cs').read_text()
        for name in self.images:
            self.assertIn(name.removesuffix('.png'), draw)
        self.assertIn('BlendState.AlphaBlend', draw)
        self.assertIn('BlendState.Additive', draw)


if __name__ == '__main__':
    unittest.main()
