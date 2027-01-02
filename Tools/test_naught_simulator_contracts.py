"""Simulator wiring tests that do not require live target CSVs."""

import copy
import io
import json
import os
import shutil
import subprocess
import tempfile
import sys
import unittest
from pathlib import Path
from unittest import mock
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parent))
import simulate_naught_balance as simulator


class SimulatorContractTests(unittest.TestCase):
    def setUp(self):
        solver = SimpleNamespace(UNLOCK_ORDER=["Pre-Boss", "A2", "A4", "A6", "E1", "E2", "E3", "E4", "E5", "E6"], load_inputs=None)
        self.solver_patch = mock.patch.object(simulator, "shb", solver)
        self.solver_patch.start()
        self.addCleanup(self.solver_patch.stop)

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

    def test_unmocked_simulate_rotation_smoke(self):
        wb = simulator.load_weep_balance()
        for track in ("vanilla", "calamity"):
            for node in ("Pre-Boss", "E3", "E6"):
                for scenario in ("basekit", "starter_charms", "charmed"):
                    with self.subTest(track=track, node=node, scenario=scenario):
                        res = simulator.simulate_rotation(
                            wb[track],
                            node,
                            atk_spd_bonus=0.15,
                            crit_chance=0.30,
                            crit_dmg_mult=2.0,
                            scenario=scenario,
                            beat3_mult=wb["beat3_mult"],
                            rail_def_pen=wb["rail_def_pen"],
                            rail_knot_bonus=wb["rail_knot_bonus"],
                            sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
                            e4_ult_mult=wb["e4_ult_mult"],
                        )
                        self.assertGreater(res["kit_mult"], 0.0)
                        self.assertTrue(all(v >= 0.0 for v in (res["def_shred"], res["dr_bypass"], res["vuln"])))
                        self.assertAlmostEqual(sum(res["shares"].values()), 100.0, places=6)
                        self.assertGreaterEqual(res["ult_casts"], 0)

    def test_red_oni_opener_no_milestones_and_first_beat4_knots(self):
        wb = simulator.load_weep_balance()
        for track in ("vanilla", "calamity"):
            prof = wb[track]
            self.assertEqual(prof["RedOniOpenerDream"], 5)
            self.assertEqual(prof["RedOniOpenerKnots"], 5)
            self.assertNotIn("RedOniOpenerFloor", prof)
            self.assertNotIn("RedOniMilestoneDream", prof)

        def ult_dmg(res: dict, rail_rate: float) -> float:
            _, pure_cycle, _ = simulator._pure_lmb_cycle_metrics(
                wb["beat3_mult"], rail_rate, simulator.DEFAULT_MELEE_UPTIME, wb["sure_hit_double_hit_mult"]
            )
            return res["kit_mult"] * pure_cycle * (res["shares"]["ult"] / 100.0)

        prof = dict(wb["vanilla"])
        zero_opener = dict(prof, RedOniOpenerDream=0, RedOniOpenerKnots=0)
        dream_only = dict(prof, RedOniOpenerDream=5, RedOniOpenerKnots=0)
        full_opener = dict(prof, RedOniOpenerDream=5, RedOniOpenerKnots=5)
        r_zero = simulator.simulate_rotation(
            zero_opener, "Pre-Boss", atk_spd_bonus=0.0, scenario="starter_charms",
            has_sig=False, ext_debuffs=0, rail_hit_rate=1.0,
        )
        r_dream = simulator.simulate_rotation(
            dream_only, "Pre-Boss", atk_spd_bonus=0.0, scenario="starter_charms",
            has_sig=False, ext_debuffs=0, rail_hit_rate=1.0,
        )
        r_full = simulator.simulate_rotation(
            full_opener, "Pre-Boss", atk_spd_bonus=0.0, scenario="starter_charms",
            has_sig=False, ext_debuffs=0, rail_hit_rate=1.0,
        )
        r_whiff = simulator.simulate_rotation(
            full_opener, "Pre-Boss", atk_spd_bonus=0.0, scenario="starter_charms",
            has_sig=False, ext_debuffs=0, rail_hit_rate=0.0,
        )
        self.assertGreaterEqual(r_dream["ult_casts"], r_zero["ult_casts"])
        self.assertGreater(ult_dmg(r_full, 1.0), ult_dmg(r_dream, 1.0))
        self.assertLess(ult_dmg(r_whiff, 0.0), ult_dmg(r_full, 1.0))

    def test_sure_hit_double_hit_and_e4_domain_shred_upgrades(self):
        wb = simulator.load_weep_balance()
        self.assertGreater(wb["sure_hit_double_hit_mult"], 0.0)
        self.assertGreater(wb["e4_ult_mult"], 1.08)
        prof = wb["calamity"]
        no_dh = simulator.simulate_rotation(
            prof, "E3", atk_spd_bonus=0.20, crit_chance=0.40, scenario="charmed",
            double_hit_rate=0.0, sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
            e4_ult_mult=wb["e4_ult_mult"],
        )
        with_dh = simulator.simulate_rotation(
            prof, "E3", atk_spd_bonus=0.20, crit_chance=0.40, scenario="charmed",
            double_hit_rate=0.675, sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
            e4_ult_mult=wb["e4_ult_mult"],
        )
        self.assertGreater(with_dh["shares"]["lmb"], no_dh["shares"]["lmb"])
        e3 = simulator.simulate_rotation(
            prof, "E3", atk_spd_bonus=0.25, crit_chance=0.45, scenario="charmed",
            sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
            e4_ult_mult=wb["e4_ult_mult"],
        )
        e4 = simulator.simulate_rotation(
            prof, "E4", atk_spd_bonus=0.25, crit_chance=0.45, scenario="charmed",
            sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
            e4_ult_mult=wb["e4_ult_mult"],
        )
        self.assertGreater(e4["shred_uptime"], e3["shred_uptime"] + 0.15)
        self.assertGreater(e4["domain_dr_shred"], e3["domain_dr_shred"] * 1.8)
        self.assertGreater(e4["domain_def_shred"], e3["domain_def_shred"] * 2.0)
        self.assertGreater(e4["kit_mult"], e3["kit_mult"])

    def test_audit_rows_strips_domain_def_shred_on_dr_bosses_and_stays_monotonic(self):
        wb = dict(simulator.load_weep_balance(), minor_traces=[])
        st = {
            "dmg_pct": 0.9, "dmg_true_melee": 0.1, "crit_pct": 40.0, "crit_dmg_pct": 0.0,
            "atk_spd": 0.2, "armor_pen": 10.0, "minions": 1.0,
        }
        stats = {
            ("calamity_post_ml", "Pre-Polterghast", "M"): st,
            ("calamity_post_ml", "Pre-Devourer of Gods", "M"): st,
        }
        curve = [
            {"era": "calamity_post_ml", "stage": "Pre-Polterghast", "def": "90", "dr": "20.0", "true_melee_100": "5000.0"},
            {"era": "calamity_post_ml", "stage": "Pre-Devourer of Gods", "def": "50", "dr": "0.0", "true_melee_100": "5000.0"},
        ]
        kit = {
            "kit_mult": 2.0, "def_shred": 0.56, "domain_def_shred": 0.50,
            "scaling_def_shred": 0.12, "vuln": 0.0, "dr_bypass": 0.15,
            "withered_dr_bypass": 0.10, "karma_dr_bypass": 0.05,
            "charm_dr_bypass": 0.15, "true_dmg_share": 0.0,
        }
        fake_prof = {"name": "t", "class": "M", "archetype": "true_melee", "track": "calamity", "weapon_prefix": "godly",
                     "base_crit": 4.0, "scales_atk_spd": True, "lmb_hits_per_sec": 4.5, "lmb_hit_mult": 1.03, "kit_nodes": {"E6": kit}}
        fake_sim = {"node": "E6", "shares": {"lmb": 50, "dash": 10, "volley": 10, "rift_dot": 5, "ult": 20, "charm": 5}}
        seen_final_def_shreds = {}

        def fake_eval(dmg, _st, boss_def, _dr, _prof, k, extra=None, is_lmb=False):
            if not is_lmb:
                seen_final_def_shreds[boss_def] = k["def_shred"]
                # Return deterministic DPS linear in dmg so binary search converges to 240 for def=90 and 210 for def=50.
                return dmg * (3060.0 / 240.0 if boss_def == 90.0 else 3060.0 / 210.0)
            return 100.0

        fake_solver = SimpleNamespace(
            UNLOCK_ORDER=["Pre-Boss", "A2", "A4", "A6", "E1", "E2", "E3", "E4", "E5", "E6"],
            STAGE_UNLOCK={
                ("calamity_post_ml", "Pre-Polterghast"): "E6",
                ("calamity_post_ml", "Pre-Devourer of Gods"): "E6",
            },
            ARCHETYPE_COL={"true_melee": ("true_melee_100", 0.60)},
            CHRYSOS_CAPS={"def_shred": 1.00, "vuln": 0.35, "dr_shred": 0.50, "dr_bypass": 0.30, "dr_gain_cap": 1.50},
            load_inputs=lambda: (curve, stats),
            menacing_bonus=lambda _e, _s: 0.28,
            resolve_kit_node=lambda _p, _n: kit,
            eval_dps=fake_eval,
        )
        with mock.patch.object(simulator, "shb", fake_solver):
            report = simulator.audit_rows(
                wb, {"vanilla": fake_prof, "calamity": fake_prof},
                {"vanilla": [fake_sim], "calamity": [fake_sim]},
                "charmed", 0.95, True, 1,
            )
        # DR boss (Pre-Polterghast, def=90) receives only scaling_def_shred (0.12); 0%-DR boss (Pre-DoG, def=50) keeps full def_shred (0.56).
        self.assertAlmostEqual(seen_final_def_shreds[90.0], 0.12, places=6)
        self.assertAlmostEqual(seen_final_def_shreds[50.0], 0.56, places=6)
        # Monotonic clamp prevents Pre-DoG's solved 210 from dropping below Pre-Polterghast's 240.
        self.assertEqual(report["rows"][0]["solved_damage"], 240)
        self.assertEqual(report["rows"][1]["solved_damage"], 240)

    def test_mirage_weft_active_at_e2_plus_and_deals_thread_damage(self):
        wb = simulator.load_weep_balance()
        for track in ("vanilla", "calamity"):
            with self.subTest(track=track):
                res_default = simulator.simulate_rotation(
                    wb[track], "E2", atk_spd_bonus=0.25, crit_chance=0.40, scenario="charmed"
                )
                self.assertTrue(res_default["loadout"].startswith("MirageWeft/"))
                # MirageWeft thread contributes charm damage cleanly alongside Ruin charms.
                res_mw_karma = simulator.simulate_rotation(
                    wb[track], "E3", atk_spd_bonus=0.25, crit_chance=0.40, scenario="charmed",
                    soul_override="MirageWeft", ruin_override="KarmaSever",
                )
                res_nd_karma = simulator.simulate_rotation(
                    wb[track], "E3", atk_spd_bonus=0.25, crit_chance=0.40, scenario="charmed",
                    soul_override="NamelessDecoy", ruin_override="KarmaSever",
                )
                self.assertGreater(res_mw_karma["shares"]["charm"], 0.0)
                self.assertEqual(res_nd_karma["shares"]["charm"], 0.0)
                # MirageWeftThread applies no debuff of its own; toggling thread damage with identical dash CD
                # must add thread damage without granting extra Ult casts via fabricated debuff procs.
                prof_zero = copy.deepcopy(wb[track])
                prof_zero["MirageWeftDamageMult"] = 0.0
                prof_zero["MirageWeftDashCdMult"] = 1.0
                prof_dmg = copy.deepcopy(prof_zero)
                prof_dmg["MirageWeftDamageMult"] = wb[track]["MirageWeftDamageMult"]
                res_zero = simulator.simulate_rotation(
                    prof_zero, "E3", atk_spd_bonus=0.25, crit_chance=0.40, scenario="charmed",
                    soul_override="MirageWeft", ruin_override="KarmaSever",
                )
                res_dmg = simulator.simulate_rotation(
                    prof_dmg, "E3", atk_spd_bonus=0.25, crit_chance=0.40, scenario="charmed",
                    soul_override="MirageWeft", ruin_override="KarmaSever",
                )
                self.assertEqual(res_zero["ult_casts"], res_dmg["ult_casts"])
                self.assertGreater(res_dmg["kit_mult"], res_zero["kit_mult"])
                self.assertGreater(res_dmg["shares"]["charm"], 0.0)

    def test_a6_thunder_core_permanent_basekit_and_no_refund(self):
        wb = simulator.load_weep_balance()
        for track in ("vanilla", "calamity"):
            with self.subTest(track=track):
                prof = wb[track]
                # ThunderCore is no longer a swappable Ruin charm in any progression loadout
                for node in ("Pre-Boss", "A2", "A4", "A6", "E1", "E2"):
                    res = simulator.simulate_rotation(
                        prof, node, atk_spd_bonus=0.10, crit_chance=0.30, scenario="charmed"
                    )
                    self.assertNotIn("ThunderCore", res["loadout"])

                # Basekit A6 includes permanent Thunder Core chain-lightning pulses; A4 does not
                zero_pulse_prof = dict(prof, ThunderCorePulseMult=0.0)
                a4_with = simulator.simulate_rotation(
                    prof, "A4", atk_spd_bonus=0.10, crit_chance=0.30, scenario="basekit", ext_debuffs=0
                )
                a4_zero = simulator.simulate_rotation(
                    zero_pulse_prof, "A4", atk_spd_bonus=0.10, crit_chance=0.30, scenario="basekit", ext_debuffs=0
                )
                self.assertAlmostEqual(a4_with["kit_mult"], a4_zero["kit_mult"], places=6)

                a6_with = simulator.simulate_rotation(
                    prof, "A6", atk_spd_bonus=0.10, crit_chance=0.30, scenario="basekit", ext_debuffs=0
                )
                a6_zero = simulator.simulate_rotation(
                    zero_pulse_prof, "A6", atk_spd_bonus=0.10, crit_chance=0.30, scenario="basekit", ext_debuffs=0
                )
                self.assertGreater(a6_with["kit_mult"], a6_zero["kit_mult"])
                # Zero Slashed Dream / Crimson Knot refund: ult_casts is unchanged when A6 pulses are toggled
                self.assertEqual(a6_with["ult_casts"], a6_zero["ult_casts"])

                # Rainblade knot stack bonus scales A6 pulse damage cleanly
                no_stack_prof = dict(prof, ThunderCoreStackDamageBonus=0.0)
                a6_no_stack = simulator.simulate_rotation(
                    no_stack_prof, "A6", atk_spd_bonus=0.10, crit_chance=0.30, scenario="basekit", ext_debuffs=0
                )
                self.assertGreater(a6_with["kit_mult"], a6_no_stack["kit_mult"])

                # Normal CRIT roll (no guaranteed_crit_ratio boost): delta from A6 does not scale with crit_chance
                a6_low_crit = simulator.simulate_rotation(
                    prof, "A6", atk_spd_bonus=0.10, crit_chance=0.10, scenario="basekit", ext_debuffs=0
                )
                a6_low_zero = simulator.simulate_rotation(
                    zero_pulse_prof, "A6", atk_spd_bonus=0.10, crit_chance=0.10, scenario="basekit", ext_debuffs=0
                )
                a6_hi_crit = simulator.simulate_rotation(
                    prof, "A6", atk_spd_bonus=0.10, crit_chance=0.80, scenario="basekit", ext_debuffs=0
                )
                a6_hi_zero = simulator.simulate_rotation(
                    zero_pulse_prof, "A6", atk_spd_bonus=0.10, crit_chance=0.80, scenario="basekit", ext_debuffs=0
                )
                self.assertAlmostEqual(
                    a6_low_crit["kit_mult"] - a6_low_zero["kit_mult"],
                    a6_hi_crit["kit_mult"] - a6_hi_zero["kit_mult"],
                    places=6,
                )

    def test_post_ml_ex_followup_only_fires_when_post_ml_with_no_dream_or_ult_reset(self):
        wb = simulator.load_weep_balance()
        pre_ml = simulator.simulate_rotation(
            wb["calamity"], "E6", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed", is_post_ml=False
        )
        post_ml = simulator.simulate_rotation(
            wb["calamity"], "E6", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed", is_post_ml=True
        )
        self.assertEqual(pre_ml["ex_procs"], 0)
        self.assertGreater(post_ml["ex_procs"], 0)
        self.assertGreater(post_ml["kit_mult"], pre_ml["kit_mult"])
        self.assertGreater(post_ml["shares"]["ult"], pre_ml["shares"]["ult"])
        # B10: EX cooldown (1800 ticks = 30s) does NOT reset on Ult and grants 0 Slashed Dream.
        self.assertLessEqual(post_ml["ex_procs"], 180 * 60 // int(wb["calamity"]["ExFollowUpCooldownTicks"]))
        self.assertEqual(post_ml["ult_casts"], pre_ml["ult_casts"])

    def test_karma_sever_e6_scale_increases_charm_dr_bypass(self):
        wb = simulator.load_weep_balance()
        prof = copy.deepcopy(wb["calamity"])
        prof["KarmaSeverE6Scale"] = 0.0
        zero_scale = simulator.simulate_rotation(
            prof, "E6", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed",
            tide_override="WitheredRiver", ruin_override="KarmaSever",
        )
        full_scale = simulator.simulate_rotation(
            wb["calamity"], "E6", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed",
            tide_override="WitheredRiver", ruin_override="KarmaSever",
        )
        self.assertGreater(full_scale["charm_dr_bypass"], zero_scale["charm_dr_bypass"])
        # E5 does NOT apply KarmaSeverE6Scale even when non-zero.
        e5_zero = simulator.simulate_rotation(
            prof, "E5", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed",
            tide_override="WitheredRiver", ruin_override="KarmaSever",
        )
        e5_full = simulator.simulate_rotation(
            wb["calamity"], "E5", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed",
            tide_override="WitheredRiver", ruin_override="KarmaSever",
        )
        self.assertAlmostEqual(e5_full["charm_dr_bypass"], e5_zero["charm_dr_bypass"], places=6)
        # NaughtDash is excluded from IsE6InheritedUltimateStrike: inflating DashSlashDamageMults must
        # dilute karma_dr_bypass (not raise it toward KarmaSeverBossDrPeel * KarmaSeverE6Scale).
        prof_big_dash = copy.deepcopy(wb["calamity"])
        prof_big_dash["DashSlashDamageMults"] = [40.0, 40.0, 40.0, 40.0]
        big_dash = simulator.simulate_rotation(
            prof_big_dash, "E6", atk_spd_bonus=0.30, crit_chance=0.60, scenario="charmed",
            tide_override="WitheredRiver", ruin_override="KarmaSever",
        )
        self.assertLess(big_dash["karma_dr_bypass"], full_scale["karma_dr_bypass"])

    def test_a4_abyss_permanent_convex_final_dmg_and_void_exclusion(self):
        wb = simulator.load_weep_balance()
        expected_curve = [0.02, 0.05, 0.09, 0.14, 0.20]
        for track in ("vanilla", "calamity"):
            prof = wb[track]
            self.assertNotIn("AbyssGripPerDebuff", prof)
            self.assertNotIn("AbyssGripMaxDebuffs", prof)
            self.assertEqual(prof["AbyssDamageBonusByDebuffCount"], expected_curve)

        prof = wb["vanilla"]
        # Pre-A4 nodes receive 0% A4 bonus and 0 vuln even with external debuffs.
        pre_a4 = simulator.simulate_rotation(
            prof, "A2", atk_spd_bonus=0.10, scenario="charmed", has_sig=True, ext_debuffs=4
        )
        self.assertEqual(pre_a4["abyss_final_dmg_bonus"], 0.0)
        self.assertEqual(pre_a4["vuln"], 0.0)

        # At A4 and beyond (including E1+ where WitheredRiver occupies Tide and basekit with no charms),
        # A4 applies the exact convex curve as a self-only Final DMG multiplier and 0 team-wide vuln.
        a4_zero = simulator.simulate_rotation(
            prof, "A4", atk_spd_bonus=0.10, scenario="basekit", has_sig=False, ext_debuffs=0
        )
        self.assertEqual(a4_zero["abyss_final_dmg_bonus"], 0.0)
        self.assertEqual(a4_zero["vuln"], 0.0)

        # Verify Void Affliction exclusion: Domain Crimson Nihility is active during sim (shred_uptime > 0),
        # yet 0 non-Void debuffs still yields 0.0 A4 bonus.
        self.assertGreater(a4_zero["shred_uptime"], 0.0)

        zero_curve_prof = copy.deepcopy(prof)
        zero_curve_prof["AbyssDamageBonusByDebuffCount"] = [0.0, 0.0, 0.0, 0.0, 0.0]
        for count, expected_bonus in [(1, 0.02), (2, 0.05), (3, 0.09), (4, 0.14), (5, 0.20), (8, 0.20)]:
            with_a4 = simulator.simulate_rotation(
                prof, "A4", atk_spd_bonus=0.10, scenario="basekit", has_sig=False, ext_debuffs=count
            )
            without_a4 = simulator.simulate_rotation(
                zero_curve_prof, "A4", atk_spd_bonus=0.10, scenario="basekit", has_sig=False, ext_debuffs=count
            )
            self.assertAlmostEqual(with_a4["abyss_final_dmg_bonus"], expected_bonus, places=6)
            self.assertEqual(with_a4["vuln"], 0.0)
            self.assertAlmostEqual(
                with_a4["kit_mult"] / without_a4["kit_mult"],
                1.0 + expected_bonus,
                places=6,
            )

        # E1+ with WitheredRiver equipped still keeps permanent A4 bonus (not replaced by WitheredRiver).
        e1_with = simulator.simulate_rotation(
            prof, "E1", atk_spd_bonus=0.10, scenario="charmed", has_sig=True, ext_debuffs=2
        )
        self.assertAlmostEqual(e1_with["abyss_final_dmg_bonus"], 0.09, places=6)
        self.assertEqual(e1_with["vuln"], 0.0)

    def test_stage_crit_includes_table_e1_and_lc_crit_and_clamps_at_one(self):
        wb = simulator.load_weep_balance()
        no_sig_pre = simulator._stage_crit_and_tier(wb, "vanilla", "vanilla", "Gearing up", "Pre-Boss", 10.0, False)
        sig_pre = simulator._stage_crit_and_tier(wb, "vanilla", "vanilla", "Gearing up", "Pre-Boss", 10.0, True)
        self.assertAlmostEqual(no_sig_pre, (10.0 + 9.0 + wb["vanilla_crit"][0]) / 100.0, places=6)
        self.assertAlmostEqual(sig_pre, (10.0 + 9.0 + wb["vanilla_crit"][0] + wb["lc_crit"][0]) / 100.0, places=6)
        e6_idx = simulator.CALAMITY_STAGE_TO_TABLE_IDX[("calamity_post_ml", "Pre-Yharon")]
        sig_e6 = simulator._stage_crit_and_tier(wb, "calamity", "calamity_post_ml", "Pre-Yharon", "E6", 20.0, True)
        expected_e6 = (20.0 + 9.0 + wb["calamity_crit"][e6_idx] + wb["calamity"]["E1CritBonus"] + wb["lc_crit"][2]) / 100.0
        self.assertAlmostEqual(sig_e6, expected_e6, places=6)
        vanilla_ml_idx = simulator.VANILLA_STAGE_TO_TABLE_IDX["Pre-Moon Lord"]
        vanilla_end_idx = simulator.VANILLA_STAGE_TO_TABLE_IDX["Endgame"]
        self.assertAlmostEqual(
            simulator._stage_bonus_crit_pct(wb, "vanilla", "vanilla", "Pre-Moon Lord", "E6", True),
            wb["vanilla_crit"][vanilla_ml_idx] + wb["vanilla"]["E1CritBonus"] + wb["lc_crit"][1],
            places=6,
        )
        self.assertAlmostEqual(
            simulator._stage_bonus_crit_pct(wb, "vanilla", "vanilla", "Endgame", "E6", True),
            wb["vanilla_crit"][vanilla_end_idx] + wb["vanilla"]["E1CritBonus"] + wb["lc_crit"][2],
            places=6,
        )
        clamped = simulator._stage_crit_and_tier(wb, "calamity", "calamity_post_ml", "Pre-Yharon", "E6", 95.0, True)
        self.assertEqual(clamped, 1.0)

    def test_audit_rows_applies_zero_dr_armor_pen_fallback(self):
        wb = simulator.load_weep_balance()
        meta_stats = {("vanilla", "Pre-Wall of Flesh", "M"): {
            "dmg_pct": 0.5, "dmg_true_melee": 0.0, "crit_pct": 20.0, "crit_dmg_pct": 0.0,
            "atk_spd": 0.2, "armor_pen": 0.0, "minions": 1.0,
        }}
        curve = [{"era": "vanilla", "stage": "Pre-Wall of Flesh", "def": "40", "dr": "0.0", "true_melee_100": "200.0"}]
        fake_kit = {
            "kit_mult": 1.5, "def_shred": 0.35, "domain_def_shred": 0.0,
            "vuln": 0.0, "dr_bypass": 0.15,
            "withered_dr_bypass": 0.10, "karma_dr_bypass": 0.05,
            "charm_dr_bypass": 0.15, "true_dmg_share": 0.0,
        }
        fake_prof = {"name": "t", "class": "M", "archetype": "true_melee", "track": "vanilla", "weapon_prefix": "godly",
                     "base_crit": 4.0, "scales_atk_spd": True, "lmb_hits_per_sec": 3.871, "lmb_hit_mult": 1.10, "kit_nodes": {"A6": fake_kit}}
        fake_sim = {"node": "A6", "shares": {"lmb": 50, "dash": 10, "volley": 10, "rift_dot": 5, "ult": 20, "charm": 5}}
        captured_extras = []

        def fake_eval(_dmg, _st, _def, _dr, _prof, _kit, extra=None, is_lmb=False):
            captured_extras.append((is_lmb, dict(extra or {})))
            return 100.0

        fake_solver = SimpleNamespace(
            UNLOCK_ORDER=["Pre-Boss", "A2", "A4", "A6", "E1", "E2", "E3", "E4", "E5", "E6"],
            STAGE_UNLOCK={("vanilla", "Pre-Wall of Flesh"): "A6"},
            ARCHETYPE_COL={"true_melee": ("true_melee_100", 0.60)},
            CHRYSOS_CAPS={"def_shred": 1.00, "vuln": 0.35, "dr_shred": 0.50, "dr_bypass": 0.30, "dr_gain_cap": 1.50},
            load_inputs=lambda: (curve, meta_stats),
            menacing_bonus=lambda _e, _s: 0.20,
            resolve_kit_node=lambda _p, _n: fake_kit,
            run_solver=lambda _p, use_menacing=True: [{"era": "vanilla", "stage": "Pre-Wall of Flesh", "base_dmg": 8}],
            eval_dps=fake_eval,
        )
        with mock.patch.object(simulator, "shb", fake_solver):
            simulator.audit_rows(
                wb, {"vanilla": fake_prof, "calamity": fake_prof},
                {"vanilla": [fake_sim], "calamity": [fake_sim]},
                "charmed", 0.90, True, 1,
            )
        kit_call = next(extra for is_lmb, extra in captured_extras if not is_lmb)
        lmb_call = next(extra for is_lmb, extra in captured_extras if is_lmb)
        # Uses domain_def_shred (0.0, ignoring ScalingArmorPenetration 0.35) and floors separately:
        # floor(40 * 0.10) + floor(40 * 0.05) = 4 + 2 = 6.
        # LMB receives WitheredRiver proportional bypass only: floor(40 * 0.10) = 4.
        self.assertEqual(kit_call["armor_pen"], 6.0)
        self.assertEqual(lmb_call["armor_pen"], 4.0)
        # Both kit and LMB receive matching table + LC crit, LC dmg, and Mirage Fizzle Final DMG (no E1 at A6).
        expected_crit = wb["vanilla_crit"][simulator.VANILLA_STAGE_TO_TABLE_IDX["Pre-Wall of Flesh"]] + wb["lc_crit"][0]
        self.assertAlmostEqual(kit_call["crit_pct"], expected_crit, places=6)
        self.assertAlmostEqual(lmb_call["crit_pct"], expected_crit, places=6)
        expected_fizzle = wb["lc_fizzle"][0] * (2.0 / wb["lc_fizzle_cap"])
        self.assertAlmostEqual(kit_call["mult_dmg"], expected_fizzle, places=6)
        self.assertAlmostEqual(lmb_call["mult_dmg"], expected_fizzle, places=6)
        self.assertGreaterEqual(kit_call["dmg_pct"], wb["lc_dmg"][0] - 1e-9)
        # Verify separate flooring differs from combined flooring (def=35 -> floor(3.5)+floor(1.75)=3+1=4 vs floor(5.25)=5).
        self.assertEqual(simulator._stage_bonus_crit_pct(wb, "vanilla", "vanilla", "Pre-Wall of Flesh", "A6", True), expected_crit)
        fake_kit_35 = dict(fake_kit, domain_def_shred=0.0)
        curve_35 = [{"era": "vanilla", "stage": "Pre-Wall of Flesh", "def": "35", "dr": "0.0", "true_melee_100": "200.0"}]
        captured_35 = []
        fake_solver_35 = SimpleNamespace(
            UNLOCK_ORDER=fake_solver.UNLOCK_ORDER, STAGE_UNLOCK=fake_solver.STAGE_UNLOCK,
            ARCHETYPE_COL=fake_solver.ARCHETYPE_COL, CHRYSOS_CAPS=fake_solver.CHRYSOS_CAPS,
            load_inputs=lambda: (curve_35, meta_stats), menacing_bonus=lambda _e, _s: 0.20,
            resolve_kit_node=lambda _p, _n: fake_kit_35,
            run_solver=lambda _p, use_menacing=True: [{"era": "vanilla", "stage": "Pre-Wall of Flesh", "base_dmg": 8}],
            eval_dps=lambda _d, _st, _def, _dr, _p, _k, extra=None, is_lmb=False: captured_35.append((is_lmb, dict(extra or {}))) or 100.0,
        )
        with mock.patch.object(simulator, "shb", fake_solver_35):
            simulator.audit_rows(
                wb, {"vanilla": fake_prof, "calamity": fake_prof},
                {"vanilla": [fake_sim], "calamity": [fake_sim]},
                "charmed", 0.90, True, 1,
            )
        self.assertEqual(next(e for is_lmb, e in captured_35 if not is_lmb)["armor_pen"], 4.0)

    def test_audit_rows_only_enables_ex_followup_for_post_ml_stages(self):
        wb = dict(simulator.load_weep_balance(), minor_traces=[])
        stats = {
            ("calamity_hm", "Pre-Moon Lord", "M"): {
                "dmg_pct": 0.8, "dmg_true_melee": 0.0, "crit_pct": 40.0, "crit_dmg_pct": 0.1,
                "atk_spd": 0.3, "armor_pen": 12.0, "minions": 1.0,
            },
            ("calamity_post_ml", "Pre-Yharon", "M"): {
                "dmg_pct": 1.3, "dmg_true_melee": 0.2, "crit_pct": 60.0, "crit_dmg_pct": 0.0,
                "atk_spd": 0.2, "armor_pen": 12.0, "minions": 1.0,
            },
        }
        curve = [
            {"era": "calamity_hm", "stage": "Pre-Moon Lord", "def": "50", "dr": "15.0", "true_melee_100": "2081.0"},
            {"era": "calamity_post_ml", "stage": "Pre-Yharon", "def": "90", "dr": "0.0", "true_melee_100": "21610.0"},
        ]
        post_ml_kit = {"kit_mult": 3.10, "def_shred": 0.2, "vuln": 0.0, "dr_bypass": 0.15, "charm_dr_bypass": 0.10, "true_dmg_share": 0.0}
        fake_prof = {"name": "t", "class": "M", "archetype": "true_melee", "track": "calamity", "weapon_prefix": "godly",
                     "base_crit": 4.0, "scales_atk_spd": True, "lmb_hits_per_sec": 1.6935, "lmb_hit_mult": 1.164, "kit_nodes": {"E6": post_ml_kit}}
        fake_sim = {"node": "E6", "shares": {"lmb": 40, "dash": 10, "volley": 10, "rift_dot": 5, "ult": 30, "charm": 5}}
        seen_kits = {}

        def fake_eval(dmg, _st, boss_def, _dr, _prof, kit, extra=None, is_lmb=False):
            if not is_lmb:
                seen_kits[boss_def] = kit["kit_mult"]
                return dmg * (1273.572 / 99.0 if kit["kit_mult"] < 3.0 else 13225.32 / 400.0)
            return 100.0

        fake_solver = SimpleNamespace(
            UNLOCK_ORDER=["Pre-Boss", "A2", "A4", "A6", "E1", "E2", "E3", "E4", "E5", "E6"],
            STAGE_UNLOCK={
                ("calamity_hm", "Pre-Moon Lord"): "E6",
                ("calamity_post_ml", "Pre-Yharon"): "E6",
            },
            ARCHETYPE_COL={"true_melee": ("true_melee_100", 0.60)},
            CHRYSOS_CAPS={"def_shred": 1.00, "vuln": 0.35, "dr_shred": 0.50, "dr_bypass": 0.30, "dr_gain_cap": 1.50},
            load_inputs=lambda: (curve, stats),
            menacing_bonus=lambda _e, _s: 0.24,
            resolve_kit_node=lambda _p, _n: post_ml_kit,
            eval_dps=fake_eval,
        )
        with mock.patch.object(simulator, "shb", fake_solver):
            report = simulator.audit_rows(
                wb, {"vanilla": fake_prof, "calamity": fake_prof},
                {"vanilla": [fake_sim], "calamity": [fake_sim]},
                "charmed", 0.95, True, 1,
            )
        # Pre-Moon Lord (def=50) must use simulated pre-ML E6 (< 3.0) for both kit_mult and solved_damage.
        self.assertLess(seen_kits[50.0], 3.0)
        self.assertEqual(seen_kits[90.0], 3.10)
        self.assertEqual(report["rows"][0]["solved_damage"], 99)
        self.assertEqual(report["rows"][1]["solved_damage"], 400)

    def test_b10_sig_slot_swap_withered_zero_dream_and_cadence_diagnostic(self):
        wb = simulator.load_weep_balance()
        # WitheredRiver is a Void Affliction (B05) and must grant 0 Slashed Dream even when equipped.
        with_wr = simulator.simulate_rotation(
            wb["calamity"], "E2", atk_spd_bonus=0.25, scenario="charmed",
            has_sig=False, ext_debuffs=0, tide_override="WitheredRiver",
        )
        no_wr = simulator.simulate_rotation(
            wb["calamity"], "E2", atk_spd_bonus=0.25, scenario="charmed",
            has_sig=False, ext_debuffs=0, tide_override=None,
        )
        self.assertEqual(with_wr["ult_casts"], no_wr["ult_casts"])
        self.assertEqual(with_wr["first_ult_s"], no_wr["first_ult_s"])

        # Signature slot swap deducts replaced accessory stats only when has_sig=True.
        raw_st = {
            "dmg_pct": 1.00, "dmg_true_melee": 0.10, "crit_pct": 40.0,
            "crit_dmg_pct": 0.10, "atk_spd": 0.30, "armor_pen": 12.0,
            "swap_dmg_pct": 0.13, "swap_dmg_true_melee": 0.0, "swap_crit_pct": 5.0,
            "swap_crit_dmg_pct": 0.0, "swap_speed_m": 0.12, "swap_armor_pen": 0.0,
        }
        swapped = simulator._apply_sig_slot_swap(raw_st, True)
        unswapped = simulator._apply_sig_slot_swap(raw_st, False)
        self.assertAlmostEqual(swapped["dmg_pct"], 0.87, places=6)
        self.assertAlmostEqual(swapped["crit_pct"], 35.0, places=6)
        self.assertAlmostEqual(swapped["atk_spd"], 0.18, places=6)
        self.assertAlmostEqual(unswapped["dmg_pct"], 1.00, places=6)

        # Cadence diagnostic returns first_ult_s and steady_state_ult_s for Solo (ext=0) and Max (ext=8).
        fake_stats = {
            ("calamity_hm", "Post-Mechanical Boss 1", "M"): {"atk_spd": 0.30, "crit_pct": 35.0, "crit_dmg_pct": 0.0},
            ("calamity_post_ml", "Pre-Yharon", "M"): {"atk_spd": 0.25, "crit_pct": 50.0, "crit_dmg_pct": 0.0},
        }
        with mock.patch.object(simulator.shb, "load_inputs", return_value=([], fake_stats)):
            cad = simulator.compute_ult_cadence_diagnostic(wb, "calamity", has_sig=True)
        self.assertIsNotNone(cad["solo_ext0_e2"]["steady_state_ult_s"])
        self.assertIsNotNone(cad["max_ext8_e6"]["steady_state_ult_s"])
        self.assertGreater(cad["solo_ext0_e2"]["steady_state_ult_s"], cad["max_ext8_e6"]["steady_state_ult_s"])
        self.assertLessEqual(cad["solo_ext0_e2"]["first_ult_s"], 35.0)

    def test_balance_profile_parser_parity_and_missing_const_or_lc_raises(self):
        import re

        profile_cs = (simulator.WEEP_ROOT / "Common" / "Tuning" / "NaughtBalanceProfile.cs").read_text(encoding="utf-8")
        expected_props = set(re.findall(r"public\s+[\w<>]+\s+(\w+)\s*\{\s*get;\s*init;\s*\}", profile_cs))
        self.assertGreater(len(expected_props), 0)

        wb = simulator.load_weep_balance()
        self.assertEqual(len(wb["vanilla_dmg"]), 17)
        self.assertEqual(len(wb["vanilla_crit"]), 17)
        self.assertEqual(wb["vanilla_dmg"][4], wb["vanilla_dmg"][3])
        self.assertEqual(wb["vanilla_dmg"][13], wb["vanilla_dmg"][12])
        self.assertEqual(wb["vanilla_dmg"][14], wb["vanilla_dmg"][12])
        for track in ("vanilla", "calamity"):
            self.assertEqual(set(wb[track].keys()), expected_props)

        no_trailing_comma = """
        public static readonly NaughtBalanceProfile Synthetic = new()
        {
            BaseSwordDamage = 12,
            ExFollowUpCooldownTicks = 1080
        };
        """
        parsed = simulator.parse_profile_block(no_trailing_comma, "Synthetic")
        self.assertEqual(parsed, {"BaseSwordDamage": 12, "ExFollowUpCooldownTicks": 1080})

        balance_text = (simulator.WEEP_ROOT / "Common" / "Tuning" / "WeepBalance.cs").read_text(encoding="utf-8")
        lc_text = (simulator.WEEP_ROOT / "Common" / "Tuning" / "WeepLightConeTuning.cs").read_text(encoding="utf-8")
        prog_text = (simulator.WEEP_ROOT / "Common" / "Systems" / "NihilityProgression.cs").read_text(encoding="utf-8")
        with tempfile.TemporaryDirectory() as temp:
            common = Path(temp) / "Common" / "Tuning"
            common.mkdir(parents=True)
            systems = Path(temp) / "Common" / "Systems"
            systems.mkdir(parents=True)
            (systems / "NihilityProgression.cs").write_text(prog_text, encoding="utf-8")
            (common / "WeepBalance.cs").write_text(
                re.sub(r".*SureHitRailDefPen.*\n", "", balance_text),
                encoding="utf-8",
            )
            (common / "WeepLightConeTuning.cs").write_text(lc_text, encoding="utf-8")
            with mock.patch.object(simulator, "WEEP_ROOT", Path(temp)):
                with self.assertRaisesRegex(ValueError, "SureHitRailDefPen"):
                    simulator.load_weep_balance()

            (common / "WeepBalance.cs").write_text(balance_text, encoding="utf-8")
            (common / "WeepLightConeTuning.cs").write_text(
                re.sub(r".*PassiveMeleeDamageBonus.*\n", "", lc_text),
                encoding="utf-8",
            )
            with mock.patch.object(simulator, "WEEP_ROOT", Path(temp)):
                with self.assertRaisesRegex(ValueError, "PassiveMeleeDamageBonus"):
                    simulator.load_weep_balance()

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
        with patches[0], patches[1], patches[2], patches[3], patches[4], mock.patch.object(simulator, "configure_paths"), mock.patch("sys.stdout", output):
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


class SimulatorPathTests(unittest.TestCase):
    def test_relocated_data_and_solver_with_env_and_cli_precedence(self):
        tools = Path(__file__).resolve().parent
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            relocated_tools = root / 'Weep' / 'Tools'
            relocated_tools.mkdir(parents=True)
            for name in ('simulate_naught_balance.py', 'naught_balance_validation.py'):
                shutil.copyfile(tools / name, relocated_tools / name)
            broken = root / 'ChrysosLib' / 'tools'
            broken.mkdir(parents=True)
            (broken / 'solve_heir_balance.py').write_text('raise RuntimeError("sibling loaded")', encoding='utf-8')
            data = root / 'relocated data'
            data.mkdir()
            (data / 'target_dps_curve.csv').write_text('era,stage\nvanilla,test\n', encoding='utf-8')
            (data / 'stage_player_stats.csv').write_text('era,stage,cls\nvanilla,test,M\n', encoding='utf-8')
            shared = root / 'relocated library'
            (shared / 'tools').mkdir(parents=True)
            (shared / 'tools' / 'solve_heir_balance.py').write_text(
                'import csv\ndef load_inputs():\n'
                '    with open(CURVE_CSV, newline="") as f: curve=list(csv.DictReader(f))\n'
                '    with open(STATS_CSV, newline="") as f: stats={(r["era"],r["stage"],r["cls"]):r for r in csv.DictReader(f)}\n'
                '    return curve,stats\n', encoding='utf-8')
            env = os.environ.copy()
            env.update(WEEP_CLASS_SETUP_DATA=str(data), CHRYSOSLIB_DIR=str(shared), PYTHONPATH=str(relocated_tools))
            check = (
                'import simulate_naught_balance as s; '
                'a=s.configure_parser().parse_args(); s.configure_paths(a); '
                'c,t=s.shb.load_inputs(); '
                'assert c[0]["stage"] == "test"; '
                'assert ("vanilla", "test", "M") in t; '
                'assert s.CURVE_CSV == s.shb.CURVE_CSV'
            )
            result = subprocess.run([sys.executable, '-c', check], env=env, capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stderr)
            env.update(WEEP_CLASS_SETUP_DATA=str(root / 'missing-data'), CHRYSOSLIB_DIR=str(root / 'missing-lib'))
            result = subprocess.run([sys.executable, '-c', check, '--data-dir', str(data),
                                     '--chrysoslib-dir', str(shared)], env=env, capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stderr)
            help_result = subprocess.run([sys.executable, str(relocated_tools / 'simulate_naught_balance.py'), '--help'], env=env, capture_output=True, text=True)
            self.assertEqual(help_result.returncode, 0, help_result.stderr)
            missing = subprocess.run([sys.executable, str(relocated_tools / 'simulate_naught_balance.py')],
                                     env=env, capture_output=True, text=True)
            self.assertEqual(missing.returncode, 2)
            self.assertIn('--data-dir', missing.stderr)
            missing_lib = subprocess.run([sys.executable, str(relocated_tools / 'simulate_naught_balance.py'),
                                          '--data-dir', str(data)], env=env, capture_output=True, text=True)
            self.assertEqual(missing_lib.returncode, 2)
            self.assertIn('--chrysoslib-dir', missing_lib.stderr)


if __name__ == "__main__":
    unittest.main()
