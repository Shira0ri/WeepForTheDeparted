"""Asset contracts for the deterministic Crimson Knot Rainblade flower art."""
import re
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
        iw, ih = petal.INK_SPLASH_OUT_SIZE
        expected_sizes = {
            'RainbladePetal.png': (pw, ph * petal.PETAL_ROWS),
            'RainbladePetalGlow.png': (pw, ph * petal.PETAL_ROWS),
            'RainbladeCore.png': (petal.CORE_SIZE, petal.CORE_SIZE),
            'RainbladeCoreGlow.png': (petal.CORE_SIZE, petal.CORE_SIZE),
            'RainbladeCoreFlash.png': (petal.CORE_SIZE, petal.CORE_SIZE),
            'RainbladeVoidHalo.png': (petal.HALO_SIZE, petal.HALO_SIZE),
            'RainbladeInkSplash.png': (iw, ih * petal.INK_SPLASH_ROWS),
        }
        for name, image in self.images.items():
            with self.subTest(name=name):
                self.assertEqual(image.size, expected_sizes[name])
                np.testing.assert_array_equal(
                    np.asarray(image),
                    np.asarray(Image.open(petal.TEXTURES / name)),
                )

    def test_exact_edt_matches_brute_force(self):
        fg = np.array(
            [
                [0, 0, 1, 1, 1],
                [0, 1, 1, 1, 1],
                [1, 1, 1, 1, 0],
                [1, 1, 1, 0, 0],
            ],
            dtype=bool,
        )
        got = petal.exact_edt_2d(fg)
        bg_y, bg_x = np.nonzero(~fg)
        expected = np.zeros_like(got)
        for y in range(fg.shape[0]):
            for x in range(fg.shape[1]):
                if fg[y, x]:
                    expected[y, x] = np.sqrt(np.min((bg_y - y) ** 2 + (bg_x - x) ** 2))
        np.testing.assert_allclose(got, expected, atol=1e-5)

    def test_petal_sector_and_rim_accents(self):
        # Exact cubic Bezier polygon stays inside +-36.2 deg sector beyond r=0.28L.
        all_pts = petal.petal_outline_points()
        pdx = (all_pts[:, 0] - petal.PETAL_ROOT_X_HI) / petal.PETAL_LENGTH_HI
        pdy = (all_pts[:, 1] - petal.PETAL_HI_SIZE[1] * 0.5) / petal.PETAL_LENGTH_HI
        pr = np.hypot(pdx, pdy)
        pang = np.degrees(np.abs(np.arctan2(pdy, np.maximum(pdx, 1e-6))))
        self.assertLessEqual(float(pang[pr > 0.28].max()), 36.2)

        mask, rx, cy_p, length = petal.build_petal_mask_only()
        ys, xs = np.nonzero(mask > 0.5)
        dx = (xs - rx) / length
        dy = (ys - cy_p) / length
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
            self._assert_zero_border(glow)
            self.assertTrue(np.all(glow[glow[:, :, 3] == 0] == 0))
            self.assertGreater(body[:, :, 1].max(), 35)
        np.testing.assert_array_equal(bodies[:ph, :, 3], bodies[ph : ph * 2, :, 3])
        np.testing.assert_array_equal(bodies[:ph, :, 3], bodies[ph * 2 :, :, 3])
        self.assertFalse(np.array_equal(bodies[:ph], bodies[ph : ph * 2]))

    def test_bold_diamond_flash_and_draw_passes(self):
        core = np.asarray(self.images['RainbladeCore.png'])
        core_glow = np.asarray(self.images['RainbladeCoreGlow.png'])
        core_flash = np.asarray(self.images['RainbladeCoreFlash.png'])
        for arr in (core, core_glow, core_flash):
            self._assert_zero_border(arr)
        mid = petal.CORE_SIZE // 2
        self.assertEqual(core[mid, mid, 3], 255)
        # Multi-layered diamond: crimson inner core, warm-white middle ring, crimson outer layer.
        self.assertGreater(int(core[mid, mid, 0]), 210)
        self.assertLess(int(core[mid, mid, 1]), 90)
        self.assertLess(int(core[mid, mid, 2]), 90)
        # Middle ring along vertical axis is warm white.
        mid_ring_y = mid - int(mid * petal.DIAMOND_RY * 0.50)
        self.assertGreater(int(core[mid_ring_y, mid, 0]), 240)
        self.assertGreater(int(core[mid_ring_y, mid, 1]), 230)
        self.assertGreater(int(core[mid_ring_y, mid, 2]), 205)
        # Outer layer near vertical tip is crimson.
        outer_y = mid - int(mid * petal.DIAMOND_RY * 0.85)
        self.assertGreater(int(core[outer_y, mid, 0]), 190)
        self.assertLess(int(core[outer_y, mid, 1]), 90)
        self.assertLess(int(core[outer_y, mid, 2]), 90)
        # Vertically taller 4-point diamond: top vertex reaches further than right vertex.
        top_ys = np.nonzero(core[:, mid, 3] > 128)[0]
        right_xs = np.nonzero(core[mid, :, 3] > 128)[0]
        self.assertGreater(mid - top_ys.min(), right_xs.max() - mid)
        self.assertEqual(core_glow[mid, mid, 3], 0)
        self.assertGreater(core_glow[:, mid, 3].max(), 180)
        self.assertGreater(core_flash[mid, mid, 3], 180)
        self.assertGreater(core_flash[mid, mid, 1], 190)

        draw = (petal.ROOT / 'Common/Visuals/Rainblade/RainbladeFlowerSystem.Draw.cs').read_text()
        for name in self.images:
            self.assertIn(name.removesuffix('.png'), draw)
        self.assertIn('BlendState.AlphaBlend', draw)
        self.assertIn('BlendState.Additive', draw)
        self.assertIn('ChrysosRenderState.AdditivePreserveAlpha', draw)
        self.assertNotIn('PremultipliedAdditive', draw)

        ink = np.asarray(self.images['RainbladeInkSplash.png'])
        iw, ih = petal.INK_SPLASH_OUT_SIZE
        origin_x = int(iw * petal.INK_SPLASH_ORIGIN_X_RATIO)
        for row in range(petal.INK_SPLASH_ROWS):
            splash = ink[row * ih : (row + 1) * ih]
            self._assert_zero_border(splash)
            self.assertTrue(np.all(splash[splash[:, :, 3] == 0] == 0))
            opaque = splash[:, :, 3] > 80
            self.assertGreater(np.count_nonzero(opaque), 6000)
            # Directional splash extends predominantly forward (+X past origin_x).
            self.assertGreater(
                np.count_nonzero(opaque[:, origin_x:]),
                np.count_nonzero(opaque[:, :origin_x]),
            )
        self.assertFalse(np.array_equal(ink[:ih], ink[ih : ih * 2]))
        ink_draw = (petal.ROOT / 'Common/Visuals/Rainblade/RainbladeFlowerInkSplash.cs').read_text()
        self.assertIn('ChrysosRenderState.NonPremultipliedToRT', ink_draw)

    def test_generator_tuning_and_shader_parity(self):
        pw, ph = petal.PETAL_OUT_SIZE
        scale = pw / petal.PETAL_HI_SIZE[0]
        root_x = petal.PETAL_ROOT_X_HI * scale
        length = petal.PETAL_LENGTH_HI * scale
        root_y = ph * 0.5

        iw, ih = petal.INK_SPLASH_OUT_SIZE
        tuning = (petal.ROOT / 'Common/Tuning/RainbladeFlowerTuning.cs').read_text()
        for name, expected in (
            ('CoreTextureSize', petal.CORE_SIZE),
            ('CoreDiamondHalfWidthRatio', petal.DIAMOND_RX),
            ('PetalVariantHeight', ph),
            ('PetalTextureLength', length),
            ('PetalTextureRootX', root_x),
            ('PetalTextureRootY', root_y),
            ('InkSplashTextureWidth', iw),
            ('InkSplashTextureHeight', ih),
            ('InkSplashOriginX', iw * petal.INK_SPLASH_ORIGIN_X_RATIO),
            ('InkSplashOriginY', ih * petal.INK_SPLASH_ORIGIN_Y_RATIO),
            ('InkSplashVariants', petal.INK_SPLASH_ROWS),
        ):
            match = re.search(rf'const\s+\w+\s+{name}\s*=\s*([0-9.]+)f?;', tuning)
            self.assertIsNotNone(match, f'Missing {name} in RainbladeFlowerTuning.cs')
            self.assertAlmostEqual(float(match.group(1)), float(expected), places=4)

        fx = (petal.ROOT / 'Content/Shaders/RainbladePetal.fx').read_text()
        self.assertIn(f'static const float kRootU = {root_x:.1f} / {pw:.1f};', fx)
        self.assertIn(f'static const float kSpanU = {length:.1f} / {pw:.1f};', fx)
        self.assertIn(f'static const float kAspectLOverH = {length:.1f} / {ph:.1f};', fx)
        self.assertIn(
            f'static const float kInvHalfWidthNorm = {ph:.1f} / ({length:.1f} * {petal.PETAL_WIDTH_SCALE:.2f});',
            fx,
        )
        self.assertIn(f'frac(uv.y * {petal.PETAL_ROWS:.1f})', fx)
        self.assertIn(f'{petal.PETAL_SPINE_HOOK:.3f}', fx)
        self.assertIn(f'{petal.PETAL_SPINE_POWER:.1f}', fx)
        self.assertIn('raw.rgb * color.rgb * raw.a', fx)
        self.assertNotIn('/ max(texel.a', fx)

    def _assert_zero_border(self, arr):
        self.assertEqual(arr[0, :, 3].max(), 0)
        self.assertEqual(arr[-1, :, 3].max(), 0)
        self.assertEqual(arr[:, 0, 3].max(), 0)
        self.assertEqual(arr[:, -1, 3].max(), 0)


if __name__ == '__main__':
    unittest.main()
