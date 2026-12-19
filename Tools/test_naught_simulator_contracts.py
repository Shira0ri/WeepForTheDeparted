"""Simulator wiring tests that do not require live target CSVs."""

import copy
import io
import json
import sys
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import simulate_naught_balance as simulator


class SimulatorContractTests(unittest.TestCase):
    def test_rail_rate_track_selection_and_assumptions_propagate(self):
        vanilla = {
            "Pre-Boss": ("vanilla", "Gearing up"), "A2": ("vanilla", "Pre-Skeletron"),
            "A4": ("vanilla", "Pre-Skeletron"), "A6": ("vanilla", "Pre-Wall of Flesh"),
            "E1": ("vanilla", "Gearing up in Hardmode"), "E2": ("vanilla", "Pre-3 mechanical bosses"),
            "E3": ("vanilla", "Pre-Plantera"), "E4": ("vanilla", "Pre-Golem"),
            "E5": ("vanilla", "Pre-Lunatic Cultist"), "E6": ("vanilla", "Pre-Moon Lord"),
        }
        calamity = {
            "Pre-Boss": ("calamity_pre_hm", "Pre-Boss"), "A2": ("calamity_pre_hm", "Pre-Eater of Worlds / Brain of Cthulhu"),
            "A4": ("calamity_pre_hm", "Pre-Skeletron"), "A6": ("calamity_pre_hm", "Pre-Wall of Flesh"),
            "E1": ("calamity_hm", "Pre-Mechanical Bosses"), "E2": ("calamity_hm", "Post-Mechanical Boss 1"),
            "E3": ("calamity_hm", "Pre-Plantera"), "E4": ("calamity_hm", "Pre-Golem"),
            "E5": ("calamity_hm", "Pre-Lunar Events"), "E6": ("calamity_post_ml", "Pre-Yharon"),
        }
        calls = []

        def stats_for(track):
            stages = vanilla if track == "vanilla" else calamity
            data = {"crit_pct": 20.0, "crit_dmg_pct": 0.0, "atk_spd": 0.10 if track == "vanilla" else 0.20}
            return {(era, stage, "M"): data for era, stage in stages.values()}

        def fake_sim(_profile, node, speed, **kwargs):
            calls.append((speed, kwargs))
            return {"kit_mult": 1.0, "def_shred": 0, "vuln": 0, "dr_bypass": 0,
                    "shares": {"lmb": 50, "dash": 10, "volley": 10, "rift_dot": 5, "ult": 20, "charm": 5},
                    "ult_casts": 0, "loadout": "test"}

        wb = simulator.load_weep_balance()
        with mock.patch.object(simulator.shb, "load_inputs", side_effect=[(None, stats_for("vanilla")), (None, stats_for("calamity"))]), \
                mock.patch.object(simulator, "simulate_rotation", side_effect=fake_sim):
            van_prof, _ = simulator.build_sim_profile(wb, "basekit", "vanilla", False, 2, 0.75)
            cal_prof, _ = simulator.build_sim_profile(wb, "charmed", "calamity", True, 3, 0.5)
        self.assertEqual(van_prof["track"], "vanilla")
        self.assertEqual(cal_prof["track"], "calamity")
        self.assertEqual(len(calls), 20)
        self.assertTrue(all(call[1]["rail_hit_rate"] == 0.75 for call in calls[:10]))
        self.assertTrue(all(call[1]["rail_hit_rate"] == 0.5 for call in calls[10:]))
        self.assertEqual(calls[0][0], 0.10)
        self.assertEqual(calls[10][0], 0.20)
        self.assertFalse(calls[0][1]["has_sig"])
        self.assertEqual(calls[0][1]["ext_debuffs"], 2)
        self.assertTrue(calls[10][1]["has_sig"])
        self.assertEqual(calls[10][1]["ext_debuffs"], 3)

    def test_scaling_does_not_retarget_locked_defense_or_knot_constants(self):
        wb = simulator.load_weep_balance()
        original = copy.deepcopy(wb)
        simulator.apply_scaling(wb, octo_scale=1.2, ult_scale=1.1)
        for track in ("vanilla", "calamity"):
            self.assertEqual(wb[track]["SureHitRailDefPen"] if "SureHitRailDefPen" in wb[track] else original["rail_def_pen"], original["rail_def_pen"])
            self.assertEqual(wb[track]["RainbladeBaseMult"], round(original[track]["RainbladeBaseMult"] * 1.1, 2))
            self.assertEqual(wb[track]["CycleSlashDamageMult"], round(original[track]["CycleSlashDamageMult"] * 1.2, 2))
        self.assertEqual(wb["rail_def_pen"], original["rail_def_pen"])
        self.assertEqual(wb["rail_knot_bonus"], original["rail_knot_bonus"])

    def test_sweep_candidate_cap_rejects_before_work(self):
        args = simulator.configure_parser().parse_args(["--sweep", "--max-candidates", "1"])
        with self.assertRaisesRegex(ValueError, "exceeding"):
            simulator.run_sweep(args)
        unsafe = simulator.configure_parser().parse_args(["--sweep", "--max-candidates", "999"])
        with self.assertRaisesRegex(ValueError, "between 1 and"):
            simulator.run_sweep(unsafe)
        large = simulator.configure_parser().parse_args(["--sweep", "--sweep-rail-rates", ",".join(str(value / 20) for value in range(1, 12))])
        with mock.patch.object(simulator, "product", side_effect=AssertionError("product should not be materialized")):
            with self.assertRaisesRegex(ValueError, "exceeding"):
                simulator.run_sweep(large)

    def test_sweep_uses_configured_bands(self):
        args = simulator.configure_parser().parse_args([
            "--sweep", "--json", "--sweep-rail-rates", "0.5", "--sweep-ult-scales", "1.0",
            "--max-candidates", "2", "--kit-band", "115,120", "--lmb-band", "55,65",
        ])
        metadata = {"scenario": "basekit", "rail_hit_rate": 0.5, "has_sig": True,
                    "ext_debuffs": 1, "target_source": {"path": "x", "sha256": "0" * 64},
                    "input_source": {"path": "x", "sha256": "0" * 64},
                    "balance_source": [{"path": "x", "sha256": "0" * 64}]}
        rows = [{"era": "vanilla", "stage": "Stage A", "kit_pct": 110, "lmb_pct": 60,
                 "comparability": metadata, "rotation_shares": {"lmb": 50, "dash": 10,
                 "volley": 10, "rift_dot": 5, "ult": 20, "charm": 5}}]
        report = {"rows": rows}
        sim_row = {"shares": rows[0]["rotation_shares"]}
        output = io.StringIO()
        with mock.patch.object(simulator, "load_weep_balance", return_value={"vanilla": {}, "calamity": {}}), \
                mock.patch.object(simulator, "apply_scaling"), mock.patch.object(simulator, "apply_overrides"), \
                mock.patch.object(simulator, "build_sim_profile", return_value=({}, [sim_row])), \
                mock.patch.object(simulator, "audit_rows", return_value=report), \
                mock.patch("sys.stdout", output):
            simulator.run_sweep(args)
        result = json.loads(output.getvalue())
        self.assertEqual(result["bands"], {"kit": [115.0, 120.0], "lmb": [55.0, 65.0]})
        self.assertTrue(all(candidate["in_band"] == 0 for candidate in result["candidates"]))
        self.assertTrue(all(candidate["out_of_band"] == 1 for candidate in result["candidates"]))

    def test_cli_exit_codes_and_json_without_external_csvs(self):
        metadata = {"scenario": "charmed", "rail_hit_rate": 0.9, "has_sig": True,
                    "ext_debuffs": 1, "target_source": {"path": "x", "sha256": "0" * 64},
                    "input_source": {"path": "x", "sha256": "0" * 64},
                    "balance_source": [{"path": "x", "sha256": "0" * 64}]}
        report = {"comparability": metadata, "rows": [{"era": "vanilla", "stage": "Stage A",
                  "kit_pct": 125, "lmb_pct": 60, "comparability": metadata}]}
        patches = (mock.patch.object(simulator, "load_weep_balance", return_value={}),
                   mock.patch.object(simulator, "apply_scaling"),
                   mock.patch.object(simulator, "apply_overrides"),
                   mock.patch.object(simulator, "build_sim_profile", return_value=({}, [])),
                   mock.patch.object(simulator, "audit_rows", return_value=report))
        output = io.StringIO()
        with patches[0], patches[1], patches[2], patches[3], patches[4], mock.patch("sys.stdout", output):
            with mock.patch.object(sys, "argv", ["sim", "--mode", "explore", "--json"]):
                simulator.main()
            explored = json.loads(output.getvalue().splitlines()[0])
            self.assertEqual(explored["acceptance"], "not_enforced")
            self.assertIsNone(explored["passed"])
            with mock.patch.object(sys, "argv", ["sim", "--mode", "validate", "--strict", "--json"]):
                with self.assertRaises(SystemExit) as failure:
                    simulator.main()
                self.assertEqual(failure.exception.code, 1)
            with mock.patch.object(sys, "argv", ["sim", "--rail-hit-rate", "2"]):
                with self.assertRaises(SystemExit) as invalid:
                    simulator.main()
                self.assertEqual(invalid.exception.code, 2)
            with mock.patch.object(sys, "argv", ["sim", "--sweep", "--write-baseline", "out.json"]):
                with self.assertRaises(SystemExit) as ignored_output:
                    simulator.main()
                self.assertEqual(ignored_output.exception.code, 2)


if __name__ == "__main__":
    unittest.main()
