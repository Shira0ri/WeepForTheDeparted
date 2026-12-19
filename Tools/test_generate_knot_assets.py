"""Small-array acceptance tests for the source-assisted knot generator."""

from __future__ import annotations

import hashlib
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

import generate_knot_assets as knot_assets


class KnotGeneratorTests(unittest.TestCase):
    def test_shader_premultiplies_straight_texel_alpha(self) -> None:
        shader_path = Path(__file__).resolve().parents[1] / "Content" / "Shaders" / "CrimsonKnot.fx"
        shader = shader_path.read_text(encoding="utf-8")
        self.assertIn("float alpha = texel.a * input.Color.a;", shader)
        self.assertIn("float3 rgb = texel.rgb * input.Color.rgb * texel.a;", shader)
        self.assertIn("return float4(outRgb, outAlpha);", shader)
        self.assertIn("float3 outRgb = rgb + hazeRgb * (1.0 - alpha);", shader)
        self.assertIn("float outAlpha = alpha + hazeAlpha * (1.0 - alpha);", shader)
        straight_rgb = (0.8, 0.4, 0.2)
        texel_alpha = 0.5
        vertex_alpha = 0.5
        output_rgb = tuple(channel * vertex_alpha * texel_alpha for channel in straight_rgb)
        output_alpha = texel_alpha * vertex_alpha
        self.assertEqual(output_rgb, (0.2, 0.1, 0.05))
        self.assertEqual(output_alpha, 0.25)

    def test_runtime_textures_are_approved_native_128px_outputs(self) -> None:
        project_root = Path(__file__).resolve().parents[1]
        expected = {
            "CrimsonKnotPurple.png": "bb26ec244f836d8d2c8aec7664df26bbf4d8a52cdc2003c605fad77943c86625",
            "CrimsonKnotRed.png": "809e07f18b6fa80dbc4a420273d9a40e7487b3c5ee00553ffc876891b3e0e9df",
            "CrimsonKnotPrimarySlash.png": "f90e1f754264b4269a9b7c18d68b71d49fd7323daafa6a648f9d47f9ae838656",
        }
        for name, digest in expected.items():
            path = project_root / "Content" / "Projectiles" / name
            with self.subTest(asset=name):
                self.assertTrue(path.is_file())
                self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), digest)
                with Image.open(path) as texture:
                    self.assertEqual(texture.size, (128, 128))
                    self.assertEqual(texture.mode, "RGBA")

    def test_polar_warp_preserves_tiny_mask_shape_and_bounds(self) -> None:
        alpha = np.zeros((4, 4), dtype=np.uint8)
        alpha[1:3, 1:3] = 255
        source = Image.fromarray(alpha, "L")
        for params in knot_assets.CANDIDATES.values():
            result = np.asarray(knot_assets.polar_warp(source, params))
            self.assertEqual(result.shape, (4, 4))
            self.assertEqual(result.dtype, np.uint8)
            self.assertEqual(result.nbytes, 16)
            self.assertGreater(int(result.max()), 0)
            self.assertLessEqual(int(result.max()), 255)

    def test_radial_gradient_stays_two_dimensional_on_tiny_grid(self) -> None:
        for colors in (knot_assets.PALETTES["purple"], knot_assets.PALETTES["purple"][:2]):
            with self.subTest(colors=colors):
                rgb = knot_assets.radial_rgb(colors, size=4)
                self.assertEqual(rgb.shape, (4, 4, 3))
                self.assertEqual(rgb.dtype, np.uint8)
                self.assertEqual(rgb.nbytes, 48)
                self.assertEqual(tuple(rgb[2, 2]), colors[0])
                self.assertEqual(tuple(rgb[0, 0]), colors[-1])

    def test_aligned_source_features_preserve_small_core_and_slash_masks(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            base_path = Path(directory) / "base.png"
            slash_path = Path(directory) / "slash.png"
            base = np.zeros((8, 8, 4), dtype=np.uint8)
            base[1:7, 1:6, :3] = (100, 40, 180)
            base[1:7, 1:6, 3] = 255
            base[3:5, 3:5, :3] = (220, 200, 220)
            slashed = base.copy()
            slashed[1:7, 0:3, :3] = (255, 255, 255)
            slashed[1:7, 0:3, 3] = 255
            slashed[1:7, 5:8, :3] = (255, 255, 255)
            slashed[1:7, 5:8, 3] = 255
            Image.fromarray(base, "RGBA").save(base_path)
            Image.fromarray(slashed, "RGBA").save(slash_path)
            features = knot_assets.source_features(base_path, slash_path, size=16)
            self.assertEqual(set(features), {"silhouette", "core", "blade"})
            self.assertTrue(all(mask.size == (16, 16) and mask.mode == "L" for mask in features.values()))
            base_bounds = Image.fromarray(base[..., 3], "L").getbbox()
            union_bounds = knot_assets.union_source_bounds(
                Image.fromarray(base[..., 3], "L"), Image.fromarray(slashed[..., 3], "L")
            )
            self.assertIsNotNone(union_bounds)
            self.assertIsNotNone(base_bounds)
            self.assertGreater(union_bounds[2], base_bounds[2])
            self.assertTrue(all(features[name].getbbox() is not None for name in ("silhouette", "core", "blade")))
    def test_blade_bridge_joins_two_source_fragments(self) -> None:
        pixels = np.zeros((8, 8), dtype=np.uint8)
        pixels[2:4, 0:3] = 255
        pixels[2:4, 5:8] = 255
        joined = knot_assets.connect_blade_gap(Image.fromarray(pixels, "L"))
        self.assertEqual(len(knot_assets.component_points(np.asarray(joined) >= 128)), 1)

    def test_purple_core_highlight_is_brighter_than_red_core(self) -> None:
        mask = np.zeros((4, 4), dtype=np.uint8)
        mask[1:3, 1:3] = 255
        source = Image.fromarray(mask, "L")
        purple = np.asarray(knot_assets.core_layer(source, "purple"))[2, 2]
        red = np.asarray(knot_assets.core_layer(source, "ult-red"))[2, 2]
        self.assertGreater(int(purple[:3].min()), 240)
        self.assertGreater(int(purple[3]), int(red[3]))
        self.assertLess(int(red[:3].min()), int(purple[:3].min()))
        self.assertGreater(int(red[0]), 250)
        self.assertGreater(int(red[1]), 210)
        self.assertGreater(int(red[3]), 50)

    def test_destination_cut_zeros_resampled_flower_on_cut_pixels(self) -> None:
        rgba = np.zeros((4, 4, 4), dtype=np.uint8)
        rgba[..., :3] = (180, 40, 55)
        rgba[..., 3] = 255
        flower = Image.fromarray(rgba, "RGBA")
        geometry = Image.new("L", (4, 4), 255)
        cut = Image.new("L", (4, 4), 0)
        ImageDraw.Draw(cut).line((2, 0, 2, 3), fill=255, width=1)
        flower_after, geometry_after, cut_after = knot_assets.apply_destination_cut(flower, geometry, cut)
        self.assertTrue(np.all(np.asarray(flower_after.getchannel("A"))[:, 2] == 0))
        self.assertTrue(np.all(np.asarray(geometry_after)[:, 2] == 0))
        self.assertTrue(np.all(np.asarray(cut_after)[:, 2] == 255))

    def test_topology_verifier_rejects_broken_blade_and_uncut_flower(self) -> None:
        blade = np.zeros((4, 4), dtype=np.uint8)
        blade[2, :] = 255
        flower = np.zeros((4, 4), dtype=np.uint8)
        flower[:2, :] = 255
        flower[3, :] = 255
        cut = np.zeros((4, 4), dtype=np.uint8)
        cut[2, :] = 255
        report = knot_assets.topology_report(blade, flower, flower, cut, min_component_area=2)
        self.assertTrue(report["accepted"])
        broken = blade.copy()
        broken[2, 1:3] = 0
        self.assertFalse(knot_assets.topology_report(broken, flower, flower, cut, min_component_area=2)["accepted"])
        uncut = np.full((4, 4), 255, dtype=np.uint8)
        self.assertFalse(knot_assets.topology_report(blade, uncut, uncut, cut, min_component_area=2)["accepted"])

    def test_candidates_have_distinct_polar_parameters(self) -> None:
        params = list(knot_assets.CANDIDATES.values())
        self.assertEqual(len(params), 3)
        self.assertEqual(len({(row["twist"], row["radial"], row["phase"]) for row in params}), 3)
        self.assertTrue(all(abs(row["twist"]) <= 0.1 and abs(row["radial"]) <= 0.03 for row in params))


if __name__ == "__main__":
    unittest.main()
