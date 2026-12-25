"""Fast pure tests for acceptance semantics; no ClassSetupData CSV needed."""

import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import naught_balance_validation as validation


SOURCE = {"path": "fixture.csv", "sha256": "0" * 64}
META = {"scenario": "charmed", "rail_hit_rate": 0.9, "has_sig": True,
        "ext_debuffs": 1, "target_source": SOURCE, "input_source": SOURCE,
        "balance_source": [SOURCE]}
BANDS = {"kit": [100.0, 120.0], "lmb": [50.0, 72.0]}


def row(stage="Stage A", kit=110.0, lmb=60.0):
    return {"era": "vanilla", "stage": stage, "kit_pct": kit, "lmb_pct": lmb, "comparability": META}


def report(rows):
    return {"schema_version": 1, "comparability": META, "bands": BANDS, "rows": rows}


class ValidationTests(unittest.TestCase):
    def test_explore_is_diagnostic_and_strict_fails_outlier(self):
        result = validation.assess([row(kit=125)], BANDS)
        self.assertTrue(result["passed"])
        self.assertEqual(result["rows"][0]["status"], "OUT_OF_BAND")
        self.assertFalse(validation.assess([row(kit=125)], BANDS, strict=True)["passed"])

    def test_selected_stage_enforces_band_only_for_selected_identity(self):
        rows = [row("Stage A", 125), row("Stage B", 125)]
        result = validation.assess(rows, BANDS, required_stages=[("vanilla", "Stage A")])
        self.assertFalse(result["passed"])
        self.assertEqual(result["rows"][1]["status"], "OUT_OF_BAND")
        with self.assertRaisesRegex(ValueError, "missing"):
            validation.assess(rows, BANDS, required_stages=[("calamity_hm", "Stage A")])

    def test_baseline_blocks_worsening_but_reports_existing_outlier(self):
        baseline = validation.make_baseline(report([row("Stage A", 125)]), BANDS)
        stable = validation.assess([row("Stage A", 124)], BANDS, baseline=baseline)
        self.assertTrue(stable["passed"])
        self.assertEqual(stable["rows"][0]["status"], "UNRESOLVED_BASELINE")
        improved = validation.assess([row("Stage A", 121)], BANDS, baseline=baseline)
        self.assertTrue(improved["passed"])
        regressed = validation.assess([row("Stage A", 126)], BANDS, baseline=baseline)
        self.assertFalse(regressed["passed"])
        self.assertEqual(regressed["rows"][0]["status"], "FAILED_REGRESSION")

    def test_baseline_rejects_incompatible_assumptions_or_stage_coverage(self):
        baseline = validation.make_baseline(report([row()]), BANDS)
        bad = dict(baseline)
        bad["comparability"] = dict(META, rail_hit_rate=0.75)
        with self.assertRaisesRegex(ValueError, "rail_hit_rate"):
            validation.assess([row()], BANDS, baseline=bad)
        with self.assertRaisesRegex(ValueError, "coverage"):
            validation.assess([row("different")], BANDS, baseline=baseline)
        malformed = dict(baseline)
        malformed["rows"] = [dict(baseline["rows"][0], comparability=dict(META, scenario="basekit"))]
        with self.assertRaisesRegex(ValueError, "row comparability"):
            validation.assess([row()], BANDS, baseline=malformed)
        with self.assertRaisesRegex(ValueError, "schema_version"):
            validation.assess([row()], BANDS, baseline={"schema_version": 99})

    def test_bad_metrics_and_exceptions_never_bypass_validation(self):
        for value in (float("nan"), float("inf"), "125"):
            with self.assertRaises(ValueError):
                validation.assess([row(kit=value)], BANDS)
        exceptions = {"schema_version": 1, "exceptions": [{"era": "vanilla", "stage": "Stage A",
                      "metric": "kit", "max_deviation": 3, "reason": "documented"}]}
        result = validation.assess([row(kit=122)], BANDS, strict=True, exceptions=exceptions)
        self.assertTrue(result["passed"])
        self.assertEqual(result["rows"][0]["status"], "EXCEPTION_WITHIN_LIMIT")
        broken = {"schema_version": 1, "exceptions": [{"era": "vanilla", "stage": "Stage A",
                  "metric": "kit", "max_deviation": float("inf"), "reason": ""}]}
        with self.assertRaises(ValueError):
            validation.assess([row()], BANDS, exceptions=broken)

    def test_precise_metric_definitions(self):
        rotation = {"lmb": 60, "dash": 5, "volley": 5, "rift_dot": 5, "ult": 20, "charm": 5}
        row_data = row(kit=110, lmb=55)
        row_data["rotation_shares"] = rotation
        checked = validation.validate_rows([row_data], BANDS)[0]
        self.assertEqual(checked["kit_pct"], 110)
        self.assertEqual(checked["lmb_pct"], 55)
        self.assertEqual(checked["rotation_shares"]["lmb"], 60)
        self.assertEqual(checked["rotation_shares"]["ult"], 20)

    def test_comparability_includes_all_assumptions(self):
        baseline = validation.make_baseline(report([row()]), BANDS)
        for key in validation.COMPARABILITY_KEYS:
            changed = dict(META)
            changed[key] = "different"
            with self.subTest(key=key), self.assertRaises(ValueError):
                validation.assess([row()], BANDS, baseline=dict(baseline, comparability=changed))

    def test_failed_status_cannot_be_masked_by_second_metric_exception(self):
        baseline = validation.make_baseline(report([row(kit=110, lmb=72)]), BANDS)
        exception = {"schema_version": 1, "exceptions": [{"era": "vanilla", "stage": "Stage A",
                     "metric": "lmb", "max_deviation": 20, "reason": "bounded exception"}]}
        result = validation.assess([row(kit=130, lmb=90)], BANDS, baseline=baseline, strict=True, exceptions=exception)
        self.assertFalse(result["passed"])
        self.assertEqual(result["rows"][0]["status"], "FAILED_REQUIRED")

    def test_exception_within_limit_never_masks_out_of_band_or_unresolved_baseline(self):
        for excepted_metric, kit_val, lmb_val in (
            ("lmb", 130.0, 80.0),
            ("kit", 130.0, 80.0),
        ):
            exceptions = {
                "schema_version": 1,
                "exceptions": [{
                    "era": "vanilla",
                    "stage": "Stage A",
                    "metric": excepted_metric,
                    "max_deviation": 20.0,
                    "reason": "bounded exception",
                }],
            }
            with self.subTest(mode="explore_no_baseline", excepted_metric=excepted_metric):
                out = validation.assess([row(kit=kit_val, lmb=lmb_val)], BANDS, mode="explore", exceptions=exceptions)
                self.assertEqual(out["rows"][0]["status"], "OUT_OF_BAND")

            baseline = validation.make_baseline(report([row(kit=kit_val, lmb=lmb_val)]), BANDS)
            with self.subTest(mode="baseline_non_strict", excepted_metric=excepted_metric):
                unresolved = validation.assess([row(kit=kit_val, lmb=lmb_val)], BANDS, mode="validate", baseline=baseline, exceptions=exceptions)
                self.assertTrue(unresolved["passed"])
                self.assertEqual(unresolved["rows"][0]["status"], "UNRESOLVED_BASELINE")

        both_exceptions = {
            "schema_version": 1,
            "exceptions": [
                {"era": "vanilla", "stage": "Stage A", "metric": "kit", "max_deviation": 15.0, "reason": "kit bounded"},
                {"era": "vanilla", "stage": "Stage A", "metric": "lmb", "max_deviation": 15.0, "reason": "lmb bounded"},
            ],
        }
        both_ok = validation.assess([row(kit=125.0, lmb=80.0)], BANDS, mode="explore", exceptions=both_exceptions)
        self.assertEqual(both_ok["rows"][0]["status"], "EXCEPTION_WITHIN_LIMIT")

    def test_comparability_metadata_is_required_typed_and_uniform(self):
        missing = row()
        missing.pop("comparability")
        with self.assertRaisesRegex(ValueError, "comparability"):
            validation.assess([missing], BANDS, baseline={})
        inconsistent = row("Stage B")
        inconsistent["comparability"] = dict(META, scenario="basekit")
        with self.assertRaisesRegex(ValueError, "inconsistent"):
            validation.assess([row(), inconsistent], BANDS)
        for key, bad in (("has_sig", 1), ("ext_debuffs", True)):
            changed = dict(META, **{key: bad})
            with self.subTest(key=key), self.assertRaises(ValueError):
                validation.validate_comparability(changed)

    def test_schema_booleans_and_malformed_exception_identity_rejected(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "bad.json"
            path.write_text('{"schema_version":true,"exceptions":[]}', encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "schema_version"):
                validation.load_document(path, "exceptions")
        malformed = {"schema_version": 1, "exceptions": [{"era": [], "stage": "Stage A",
                     "metric": "kit", "max_deviation": 2, "reason": "reason"}]}
        with self.assertRaisesRegex(ValueError, "era, stage"):
            validation.assess([row()], BANDS, exceptions=malformed)

    def test_nested_nonfinite_shares_rejected_before_json_output(self):
        bad = row()
        bad["rotation_shares"] = {name: 0 for name in validation.ROTATION_SHARES}
        bad["rotation_shares"]["ult"] = float("nan")
        with self.assertRaisesRegex(ValueError, "rotation share ult"):
            validation.assess([bad], BANDS)


if __name__ == "__main__":
    unittest.main()
