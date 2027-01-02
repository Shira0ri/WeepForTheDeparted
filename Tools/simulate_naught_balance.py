"""Deterministic tick-level single-target rotation simulator for Naught (WeepForTheDeparted).

Reads live constants from Common/Tuning/WeepBalance.cs & Common/Tuning/WeepLightConeTuning.cs,
simulates Naught's full combat rotation across ChrysosLib progression unlock nodes,
and compares current WeepBalance base damage tables against ClassSetupData Boss-TTK curves.

Usage:
    python Tools/simulate_naught_balance.py
    python Tools/simulate_naught_balance.py --scenario starter_charms
    python Tools/simulate_naught_balance.py --override SelfDebuffCooldownTicks=900 --ult-scale 1.35
    python Tools/simulate_naught_balance.py --emit-profile
"""

import argparse
import csv
import hashlib
import importlib.util
import json
import math
import os
import re
import sys
from itertools import product
from pathlib import Path

import naught_balance_validation as validation

WEEP_ROOT = Path(__file__).resolve().parent.parent
CHRYSOS_ROOT = WEEP_ROOT.parent / "ChrysosLib"
CLASS_SETUP_DIR = Path(r"g:\GitRepos\ClassSetupData")
CURVE_CSV = CLASS_SETUP_DIR / "target_dps_curve.csv"
STATS_CSV = CLASS_SETUP_DIR / "stage_player_stats.csv"

def load_solver(root):
    solver_path = root / "tools" / "solve_heir_balance.py"
    if not solver_path.is_file():
        raise ValueError(f"Missing solver {solver_path}; set --chrysoslib-dir or CHRYSOSLIB_DIR to a ChrysosLib checkout")
    spec = importlib.util.spec_from_file_location("weep_solve_heir_balance", solver_path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


shb = None


def configure_paths(args):
    global CHRYSOS_ROOT, CLASS_SETUP_DIR, CURVE_CSV, STATS_CSV, shb
    root = Path(args.chrysoslib_dir).expanduser().resolve()
    data = Path(args.data_dir).expanduser().resolve()
    for name in ("target_dps_curve.csv", "stage_player_stats.csv"):
        if not (data / name).is_file():
            raise ValueError(f"Missing {data / name}; set --data-dir or WEEP_CLASS_SETUP_DATA to the directory containing both CSVs")
    shb = load_solver(root)
    CHRYSOS_ROOT, CLASS_SETUP_DIR = root, data
    CURVE_CSV, STATS_CSV = data / "target_dps_curve.csv", data / "stage_player_stats.csv"
    shb.CLASS_SETUP_DIR, shb.CURVE_CSV, shb.STATS_CSV = data, CURVE_CSV, STATS_CSV

SIM_TICKS = 180 * 60  # 180 seconds at 60 TPS
CADENCE_SIM_TICKS = 600 * 60  # 600 seconds for low-quantization steady-state cadence diagnostics
DASH_DURATION = 7
RIFT_RIP_OPEN_END = 18
RIFT_LIFETIME = 120
DEFAULT_MELEE_UPTIME = 0.20
DEFAULT_RAIL_HIT_RATE = 0.95
DEFAULT_DASH_UPTIME = 0.05
SOLVER_TARGET_MULT = 1.02

# VanillaBaseDamageTable (17 entries) -> ClassSetupData Vanilla stages (11 entries)
# ChrysosVanillaStage: 0 PreBoss, 1 PostKS, 2 PostEoC, 3 PostEvil, 4 PostQueenBee,
# 5 PostSkeletron, 6 PostWoF, 7 PostQS, 8 PostMech1, 9 PostMech2, 10 PostAllMechs,
# 11 PostPlantera, 12 PostGolem, 13 PostFishron, 14 PostEmpress, 15 PostCultist, 16 PostML
VANILLA_STAGE_TO_TABLE_IDX = {
    "Gearing up": 0,
    "Pre-bosses": 0,
    "Pre-Skeletron": 3,
    "Pre-Wall of Flesh": 5,
    "Gearing up in Hardmode": 6,
    "Pre-3 mechanical bosses": 6,
    "Pre-Plantera": 10,
    "Pre-Golem": 11,
    "Pre-Lunatic Cultist": 12,
    "Pre-Moon Lord": 15,
    "Endgame": 16,
}

# CalamityBaseDamageTable (22 entries) -> ClassSetupData Calamity stages (21 entries)
# ChrysosCalamityStage: 0 PreBoss, 1 PostDS, 2 PostEoC, 3 PostEvil, 4 PostCalEvil,
# 5 PostSkeletron, 6 PostWoF, 7 PostMech1, 8 PostMech2, 9 PostAllMechs, 10 PostPlantera,
# 11 PostGolem, 12 PostPBG, 13 PostCultist, 14 PostML, 15 PostProv, 16 PostPolter,
# 17 PostDoG, 18 PostYharon, 19 PostScal, 20 PostExos, 21 Endgame
CALAMITY_STAGE_TO_TABLE_IDX = {
    ("calamity_pre_hm", "Pre-Boss"): 0,
    ("calamity_pre_hm", "Pre-Eater of Worlds / Brain of Cthulhu"): 2,
    ("calamity_pre_hm", "Pre-The Hive Mind / The Perforators"): 3,
    ("calamity_pre_hm", "Pre-Skeletron"): 4,
    ("calamity_pre_hm", "Pre-Wall of Flesh"): 5,
    ("calamity_hm", "Pre-Mechanical Bosses"): 6,
    ("calamity_hm", "Post-Mechanical Boss 1"): 7,
    ("calamity_hm", "Post-Mechanical Boss 2"): 8,
    ("calamity_hm", "Pre-Plantera"): 9,
    ("calamity_hm", "Pre-Golem"): 10,
    ("calamity_hm", "Post-Golem"): 11,
    ("calamity_hm", "Pre-Lunar Events"): 12,
    ("calamity_hm", "Pre-Moon Lord"): 13,
    ("calamity_post_ml", "Pre-Providence"): 14,
    ("calamity_post_ml", "Pre-Polterghast"): 15,
    ("calamity_post_ml", "Pre-Devourer of Gods"): 16,
    ("calamity_post_ml", "Pre-Yharon"): 17,
    ("calamity_post_ml", "Pre-Exo Mechs & Calamitas"): 18,
    ("calamity_post_ml", "Post-Calamitas"): 19,
    ("calamity_post_ml", "Post-Exo Mechs"): 20,
    ("calamity_post_ml", "Endgame"): 21,
}


VANILLA_STAGE_ENUM = {
    "PreBoss": 0,
    "PostKingSlime": 1,
    "PostEoC": 2,
    "PostEvilBoss": 3,
    "PostQueenBee": 4,
    "PostSkeletron": 5,
    "PostWallOfFlesh": 6,
    "PostQueenSlime": 7,
    "PostMech1": 8,
    "PostMech2": 9,
    "PostAllMechs": 10,
    "PostPlantera": 11,
    "PostGolem": 12,
    "PostFishron": 13,
    "PostEmpress": 14,
    "PostCultist": 15,
    "PostMoonLord": 16,
}

# Mirrors NihilityProgression.MapVanillaToCalamityStageIndex
VANILLA_TO_CALAMITY_STAGE_IDX = {
    0: 0, 1: 1, 2: 2, 3: 3, 4: 3, 5: 5, 6: 6, 7: 6,
    8: 7, 9: 8, 10: 9, 11: 10, 12: 11, 13: 11, 14: 11, 15: 13, 16: 14,
}


def parse_minor_traces(text: str) -> list[dict]:
    m = re.search(r"MinorTraces\s*=\s*\[(.*?)\];", text, re.S)
    if not m:
        raise ValueError("Could not find MinorTraces array in NihilityProgression.cs")
    entries = []
    for stat, stage, bonus in re.findall(
        r'new\(\s*"[^"]+"\s*,\s*MinorTraceStat\.(\w+)\s*,\s*ChrysosVanillaStage\.(\w+)\s*,\s*"[^"]+"\s*,\s*([-+]?\d+(?:\.\d+)?)f?\s*\)',
        m.group(1),
    ):
        entries.append({
            "stat": stat,
            "vanilla_stage": VANILLA_STAGE_ENUM[stage],
            "bonus": float(bonus),
        })
    if not entries:
        raise ValueError("Parsed empty MinorTraces array")
    return entries


def parse_cs_int_array(text: str, name: str) -> list[int]:
    m = re.search(rf"{name}\s*=\s*\{{([^}}]+)\}}", text, re.S)
    if not m:
        raise ValueError(f"Could not find array {name}")
    return [int(x) for x in re.findall(r"-?\d+", m.group(1))]


def parse_profile_block(text: str, name: str, profiles: dict | None = None) -> dict:
    m = re.search(
        rf"NaughtBalanceProfile\s+{name}\s*=\s*(?:new\(\)|(\w+)\s+with)\s*\{{(.*?)\}};",
        text,
        re.S,
    )
    if not m:
        raise ValueError(f"Could not find profile {name}")
    base_name, body = m.group(1), m.group(2)
    out = {}
    if base_name is not None:
        if not profiles or base_name not in profiles:
            raise ValueError(f"Profile {name} inherits from unknown base profile {base_name}")
        for k, v in profiles[base_name].items():
            out[k] = list(v) if isinstance(v, list) else v
    for k, v in re.findall(r"\b(\w+)\s*=\s*([-+]?\d+(?:\.\d+)?)f?(?=\s*(?:,|//|$|\}))", body, re.M):
        out[k] = float(v) if "." in v else int(v)
    for k, v in re.findall(r"(\w+)\s*=\s*ImmutableArray\.Create\(([^)]+)\)", body):
        out[k] = [float(x.rstrip("f")) for x in re.findall(r"[-+]?\d+(?:\.\d+)?f?", v)]
    return out


def load_weep_balance() -> dict:
    text = (WEEP_ROOT / "Common" / "Tuning" / "WeepBalance.cs").read_text(encoding="utf-8")
    lc_text = (WEEP_ROOT / "Common" / "Tuning" / "WeepLightConeTuning.cs").read_text(encoding="utf-8")

    def parse_lc_arr(name: str) -> list[float]:
        m = re.search(rf"{name}\s*=\s*\[([^\]]+)\]", lc_text)
        if not m:
            raise ValueError(f"Could not find Light Cone array {name}")
        values = [float(x.rstrip("f")) for x in re.findall(r"[-+]?\d+(?:\.\d+)?f?", m.group(1))]
        if not values:
            raise ValueError(f"Empty Light Cone array {name}")
        return values

    def parse_lc_int(name: str) -> int:
        m = re.search(rf"const\s+int\s+{name}\s*=\s*(\d+);", lc_text)
        if not m:
            raise ValueError(f"Could not find Light Cone const {name}")
        return int(m.group(1))

    def parse_const(name: str) -> float:
        m = re.search(rf"const\s+float\s+{name}\s*=\s*([-+]?\d+(?:\.\d+)?)f?;", text)
        if not m:
            raise ValueError(f"Could not find const {name}")
        return float(m.group(1))

    vanilla_profile = parse_profile_block(text, "Vanilla")
    calamity_profile = parse_profile_block(text, "Calamity", {"Vanilla": vanilla_profile})
    return {
        "vanilla_dmg": parse_cs_int_array(text, "VanillaBaseDamageTable"),
        "vanilla_crit": parse_cs_int_array(text, "VanillaBonusCritTable"),
        "calamity_dmg": parse_cs_int_array(text, "CalamityBaseDamageTable"),
        "calamity_crit": parse_cs_int_array(text, "CalamityBonusCritTable"),
        "vanilla": vanilla_profile,
        "calamity": calamity_profile,
        "lc_dmg": parse_lc_arr("PassiveMeleeDamageBonus"),
        "lc_crit": parse_lc_arr("PassiveCritChanceBonus"),
        "lc_fizzle": parse_lc_arr("MaxFizzleFinalDamageBonus"),
        "lc_fizzle_cap": parse_lc_int("FizzleDebuffCap"),
        "beat3_mult": parse_const("SureHitNonFinalBeat3DamageMult"),
        "sure_hit_double_hit_mult": parse_const("SureHitDoubleHitMult"),
        "e4_ult_mult": parse_const("E4UltimateDamageMult"),
        "rail_def_pen": parse_const("SureHitRailDefPen"),
        "rail_knot_bonus": parse_const("SureHitRailKnotBonusPerStack"),
        "minor_traces": parse_minor_traces(
            (WEEP_ROOT / "Common" / "Systems" / "NihilityProgression.cs").read_text(encoding="utf-8")
        ),
    }


def node_flags(node: str) -> dict:
    idx = shb.UNLOCK_ORDER.index(node)
    return {
        "a2": idx >= shb.UNLOCK_ORDER.index("A2"),
        "a4": idx >= shb.UNLOCK_ORDER.index("A4"),
        "a6": idx >= shb.UNLOCK_ORDER.index("A6"),
        "e1": idx >= shb.UNLOCK_ORDER.index("E1"),
        "e2": idx >= shb.UNLOCK_ORDER.index("E2"),
        "e3": idx >= shb.UNLOCK_ORDER.index("E3"),
        "e4": idx >= shb.UNLOCK_ORDER.index("E4"),
        "e5": idx >= shb.UNLOCK_ORDER.index("E5"),
        "e6": idx >= shb.UNLOCK_ORDER.index("E6"),
    }


def _pure_lmb_cycle_metrics(beat3_mult: float, rail_hit_rate: float, melee_uptime: float, double_hit_mult: float) -> tuple[float, float, float]:
    """Return (hits_per_cycle, dmg_per_cycle, rail_dmg_share) for pure LMB+Rail real-fight uptime."""
    echo_hits = rail_hit_rate * melee_uptime if double_hit_mult > 0.0 else 0.0
    graze_hits = (1.0 - rail_hit_rate) * melee_uptime
    hits_per_cycle = 3.0 * melee_uptime + rail_hit_rate + echo_hits + graze_hits
    rail_dmg = beat3_mult * rail_hit_rate
    beat4_dmg = beat3_mult * (
        rail_hit_rate
        + rail_hit_rate * melee_uptime * double_hit_mult
        + (1.0 - rail_hit_rate) * melee_uptime
    )
    dmg_per_cycle = 3.0 * melee_uptime + beat4_dmg
    if hits_per_cycle <= 0.0 or dmg_per_cycle <= 0.0:
        return 1.0, 1.0, 0.0
    return hits_per_cycle, dmg_per_cycle, rail_dmg / dmg_per_cycle


def compute_abyss_final_damage_bonus(distinct_debuffs: int, curve: list[float]) -> float:
    """Mirror NaughtCombatMath.ComputeAbyssFinalDamageBonus."""
    if distinct_debuffs <= 0 or not curve:
        return 0.0
    return float(curve[min(distinct_debuffs, len(curve)) - 1])


def simulate_rotation(
    prof: dict,
    node: str,
    atk_spd_bonus: float,
    crit_chance: float = 0.25,
    crit_dmg_mult: float = 2.0,
    scenario: str = "charmed",
    has_sig: bool = True,
    ext_debuffs: int = 1,
    beat3_mult: float = 1.40,
    rail_def_pen: float = 0.30,
    rail_knot_bonus: float = 0.05,
    rail_hit_rate: float = DEFAULT_RAIL_HIT_RATE,
    double_hit_rate: float = DEFAULT_MELEE_UPTIME,
    sure_hit_double_hit_mult: float = 0.35,
    e4_ult_mult: float = 1.10,
    is_post_ml: bool = False,
    minor_def_pen: float = 0.0,
    soul_override: str | None = None,
    tide_override: str | None = None,
    ruin_override: str | None = None,
    dash_uptime: float = DEFAULT_DASH_UPTIME,
    sim_ticks: int = SIM_TICKS,
) -> dict:
    """Simulate real-fight single-target Naught combat and return normalized weapon-damage units."""
    ef = node_flags(node)
    idx = shb.UNLOCK_ORDER.index(node)
    melee_uptime = max(0.0, min(1.0, double_hit_rate))
    dash_uptime = max(0.0, min(1.0, dash_uptime))

    # Progression-appropriate 3-charm single-target boss loadout
    if scenario == "basekit":
        soul, tide, ruin = None, None, None
    elif scenario == "starter_charms":
        soul, tide, ruin = "RedOni", None, None
    else:
        # Charmed progression:
        # Soul: None (Pre-Boss) -> NamelessDecoy (A2..E1) -> MirageWeft (E2+)  [A2 Red Oni is permanent base-kit]
        # Tide: None (Pre-Boss..A6) -> WitheredRiver (E1+)  [A4 The Abyss is permanent base-kit]
        # Ruin: None (Pre-Boss..E2) -> KarmaSever (E3..E5) -> SynchronizedExecution (E6)  [A6 Thunder Core is permanent base-kit]
        if idx == 0:
            soul = None
        elif idx < shb.UNLOCK_ORDER.index("E2"):
            soul = "NamelessDecoy"
        else:
            soul = "MirageWeft"
        tide = None if idx < shb.UNLOCK_ORDER.index("E1") else "WitheredRiver"
        if idx < shb.UNLOCK_ORDER.index("E3"):
            ruin = None
        elif idx < shb.UNLOCK_ORDER.index("E6"):
            ruin = "KarmaSever"
        else:
            ruin = "SynchronizedExecution"

    if soul_override is not None:
        soul = soul_override
    if tide_override is not None:
        tide = tide_override
    if ruin_override is not None:
        ruin = ruin_override

    # Effective speed scaling (mirrors Common/Tuning/NaughtAttackSpeed.cs)
    melee_spd = max(0.01, 1.0 + atk_spd_bonus)
    lmb_floor = prof.get("LmbSwingSpeedFloor", 0.70)
    lmb_cap = prof.get("LmbSwingSpeedCap", 2.25)
    lmb_speed = min(lmb_cap, max(lmb_floor, melee_spd))
    lmb_overcap = melee_spd / lmb_cap if melee_spd > lmb_cap else 1.0

    dash_cap = prof.get("FlashStepSpeedCap", 2.00)
    dash_speed = min(dash_cap, max(1.0, melee_spd))
    dash_overcap = melee_spd / dash_cap if melee_spd > dash_cap else 1.0

    anim_cap = prof.get("AbilityAnimSpeedCap", 1.75)
    anim_speed = min(anim_cap, max(1.0, melee_spd))
    anim_overcap = melee_spd / anim_cap if melee_spd > anim_cap else 1.0

    ability_spd_scale = (1.0 + max(0.0, anim_speed - 1.0) * prof["AbilityAttackSpeedFactor"]) * anim_overcap
    avg_crit_factor = 1.0 + min(1.0, crit_chance) * (crit_dmg_mult - 1.0)
    guaranteed_crit_ratio = crit_dmg_mult / avg_crit_factor  # multiplier for guaranteed-crit hits relative to normal hits

    # LMB 4-hit combo state
    combo_step = 0
    beat_elapsed = 0.0
    beat_hit_done = False

    # Dash / Octobolt state
    dash_cd_mult = prof["MirageWeftDashCdMult"] if soul == "MirageWeft" else 1.0
    eff_dash_cd = max(1, round((prof["DashCooldownTicks"] / dash_speed) * dash_cd_mult))
    eff_dash_recast = max(1, round(prof["DashRecastCooldownTicks"] / dash_speed))
    eff_clone_fuse = max(6, round(prof["CloneExpiryDelayTicks"] / anim_speed))
    eff_mirage_cd = max(6, round(prof["MirageWeftHitCooldownTicks"] / anim_speed))
    dash_cd = 0
    dash_charges = int(prof["DashMaxCharges"])
    dash_recast_cd = 0
    dash_active_ticks = 0
    dash_chain_active = False
    clones = 0
    clone_fuse = 0
    mirage_hit_cd = 0
    mirage_thread_active = False
    ex_cd = 0
    ex_procs = 0

    # Active Cross-Rift portals (list of [timer, finale_mult])
    active_rifts = []

    # Domain [C] state
    domain_active = 0
    domain_cd = 0
    domain_shred_timer = 0
    domain_shred_ticks = 0
    rail_shred_credit = 0.5
    melee_hit_credit = 0.0
    has_a2 = ef["a2"] or soul == "RedOni"
    has_a4 = ef["a4"]
    has_a6 = ef["a6"]

    # Slashed Dream & Crimson Knot state
    dream = int(prof["RedOniOpenerDream"]) if has_a2 else 0
    knots = 0
    red_oni_knot_primed = has_a2
    self_debuff_global_cd = 0
    self_debuff_sig_cd = 0
    self_debuff_ext_cds = [0] * max(0, ext_debuffs)
    e2_dream_timer = 0

    # Totals in "base weapon hit" equivalents
    dmg_lmb = 0.0
    dmg_hit4_rail = 0.0
    dmg_dash = 0.0
    dmg_volley = 0.0
    dmg_rift_dot = 0.0
    dmg_ult = 0.0
    dmg_ex = 0.0
    dmg_charm_procs = 0.0
    dmg_true_ult_charm = 0.0
    ult_casts = 0
    ult_cast_ticks = []
    rift_count = 0

    def in_domain() -> bool:
        return domain_active > 0

    def e4_mult(is_true_ult: bool, is_e6_inherited: bool) -> float:
        if not ef["e4"]:
            return 1.0
        if is_true_ult:
            return e4_ult_mult
        if ef["e6"] and is_e6_inherited and in_domain():
            return e4_ult_mult
        return 1.0

    def grant_debuff_proc():
        nonlocal dream, knots
        dream = min(14 if ef["e5"] else 12, dream + 1)
        knots = min(9, knots + 1)

    def try_trigger_ex_followup():
        nonlocal ex_cd, ex_procs, dmg_ex, knots
        if not is_post_ml or ex_cd > 0 or knots <= 0:
            return
        # Mirrors NaughtExWave.cs: GetNaughtDamage (no ability_spd_scale), isUltimate: true.
        # B10: grants +1 Crimson Knot only (0 Slashed Dream; 30s CD does not reset on Ult).
        ex_mult = (
            prof["ExFollowUpAoeMult"]
            + int(prof["ExFollowUpBounceCount"]) * prof["ExFollowUpBounceMult"]
        )
        dmg_ex += ex_mult * e4_mult(True, False)
        ex_cd = int(prof["ExFollowUpCooldownTicks"])
        ex_procs += 1
        knots = min(9, knots + 1)

    def apply_hit_debuffs():
        nonlocal self_debuff_global_cd, self_debuff_sig_cd
        global_cd = int(prof["SelfDebuffGlobalCooldownTicks"])
        cd_ticks = int(prof["SelfDebuffCooldownTicks"])
        # B05: Void Afflictions (WitheredRiver, CrimsonNihility, ShadowCrucible) grant 0 Slashed Dream & 0 Knot.
        if has_sig and self_debuff_global_cd <= 0 and self_debuff_sig_cd <= 0:
            self_debuff_global_cd = global_cd
            self_debuff_sig_cd = cd_ticks
            grant_debuff_proc()
        for i in range(len(self_debuff_ext_cds)):
            if self_debuff_global_cd <= 0 and self_debuff_ext_cds[i] <= 0:
                self_debuff_global_cd = global_cd
                self_debuff_ext_cds[i] = cd_ticks
                grant_debuff_proc()
        try_trigger_ex_followup()

    for t in range(sim_ticks):
        # Timers
        if dash_cd > 0:
            dash_cd -= 1
            if dash_cd == 0:
                dash_charges = int(prof["DashMaxCharges"])
        if dash_recast_cd > 0:
            dash_recast_cd -= 1
        if dash_active_ticks > 0:
            dash_active_ticks -= 1
        if domain_active > 0:
            domain_active -= 1
            if domain_active == 0:
                domain_cd = int(prof["DomainCooldownTicks"])
        elif domain_cd > 0:
            domain_cd -= 1
        if domain_shred_timer > 0:
            domain_shred_timer -= 1
            domain_shred_ticks += 1
        if self_debuff_global_cd > 0:
            self_debuff_global_cd -= 1
        if self_debuff_sig_cd > 0:
            self_debuff_sig_cd -= 1
        if mirage_hit_cd > 0:
            mirage_hit_cd -= 1
        if ex_cd > 0:
            ex_cd -= 1
        for i in range(len(self_debuff_ext_cds)):
            if self_debuff_ext_cds[i] > 0:
                self_debuff_ext_cds[i] -= 1

        # E2 passive Slashed Dream
        if ef["e2"]:
            e2_dream_timer += 1
            if e2_dream_timer >= int(prof["E2PassiveDreamIntervalTicks"]):
                e2_dream_timer = 0
                dream = min(14 if ef["e5"] else 12, dream + 1)

        # Pop Domain [C] on cooldown
        if domain_active == 0 and domain_cd == 0:
            domain_active = int(prof["DomainHoldDurationTicks"])

        # Cast Ultimate [V] at 9+ Slashed Dream (SP time-stop: 0 boss-clock ticks elapsed)
        if dream >= 9:
            dream -= 9
            ult_casts += 1
            ult_cast_ticks.append(t)
            rb_base = prof["E3RainbladeBaseMult"] if ef["e3"] else prof["RainbladeBaseMult"]
            rb_knot = prof["E3RainbladeKnotMult"] if ef["e3"] else prof["RainbladeKnotMult"]
            res_base = prof["E5ResurgeBaseMult"] if ef["e5"] else prof["ResurgeBaseMult"]
            res_knot = prof["E5ResurgeKnotMult"] if ef["e5"] else prof["ResurgeKnotMult"]
            res_karma = prof["KarmaSeverResurgeBonusMult"] if ruin == "KarmaSever" else 1.0

            ult_mult = 0.0
            knotted_rainblades = 0
            k_rem = knots
            for _rb in range(3):
                det = min(3, k_rem)
                if det > 0:
                    knotted_rainblades += 1
                k_rem -= det
                ult_mult += rb_base + det * rb_knot
            ult_mult += (res_base + k_rem * res_knot) * res_karma
            knots = 0

            ult_dmg = ult_mult * ability_spd_scale * e4_mult(True, False)
            dmg_ult += ult_dmg

            if has_a6:
                # A6 Thunder Core (permanent Post-Skeletron base-kit): 6 normal-CRIT chain-lightning pulses
                # scaled by knotted Rainblades (0..3), zero post-Ult DMG buff, zero Slashed Dream/Knot refund.
                stack_mult = 1.0 + knotted_rainblades * prof["ThunderCoreStackDamageBonus"]
                pulses = (
                    6
                    * prof["ThunderCorePulseMult"]
                    * stack_mult
                    * ability_spd_scale
                    * e4_mult(True, False)
                )
                dmg_ult += pulses

            if ruin == "SynchronizedExecution":
                # Assume player aligns 4 clones before Ult ~75% of the time (avg 3 effective participating clones)
                eff_clones = 3.0
                mirror_rb = 3.0 * eff_clones * prof["SyncMirrorRainbladeMult"] * ability_spd_scale * e4_mult(True, False)
                cross_slash = prof["SyncCrossSlashMult"] * ability_spd_scale * guaranteed_crit_ratio * e4_mult(True, False)
                dmg_charm_procs += mirror_rb + cross_slash
                dmg_true_ult_charm += mirror_rb + cross_slash

        # MirageWeft active thread damage while clones persist (spawned on dash, localNPCHitCooldown scaled by anim_speed).
        # MirageWeftThread applies no debuff of its own; DebuffRewardSource.MirageWeft only gates existing debuff rewards.
        if soul == "MirageWeft" and mirage_thread_active and clones > 0 and mirage_hit_cd <= 0:
            mirage_hit_cd = eff_mirage_cd
            dmg_charm_procs += prof["MirageWeftDamageMult"] * ability_spd_scale
            try_trigger_ex_followup()

        # Lingering Cross-Rift DoT ticks
        interval = int(prof["OctoboltRiftLingerIntervalTicks"])
        linger_ratio = prof["OctoboltRiftLingerDamageRatio"]
        next_rifts = []
        for r in active_rifts:
            r[0] += 1
            if interval > 0 and RIFT_RIP_OPEN_END <= r[0] < RIFT_LIFETIME:
                if (r[0] - RIFT_RIP_OPEN_END) % interval == 0:
                    dmg_rift_dot += r[1] * linger_ratio * e4_mult(False, True)
                    apply_hit_debuffs()
            if r[0] < RIFT_LIFETIME:
                next_rifts.append(r)
        active_rifts = next_rifts

        # Clone chain fuse -> Octobolt Volley + Cross-Rift Finale
        if clone_fuse > 0:
            clone_fuse -= 1
            if clone_fuse == 0 and clones > 0:
                tier = min(3, max(1, clones))
                unit = prof["E5CycleSlashDamageMult"] if ef["e5"] else prof["CycleSlashDamageMult"]
                base_total = (4.0 if tier >= 3 else float(tier)) * unit
                bonus_cuts = (1 if ef["e6"] else 0) + (min(clones, int(prof["NamelessDecoyBonusSlashCap"])) if soul == "NamelessDecoy" else 0)
                base_cuts_total = 0.30 * base_total
                finale_mult = 0.70 * base_total * prof["OctoboltRiftBurstMult"]
                volley_mult = (base_cuts_total + bonus_cuts * unit + finale_mult) * dash_overcap
                dmg_volley += volley_mult * e4_mult(False, True)
                active_rifts.append([1, finale_mult * dash_overcap])
                rift_count += 1
                apply_hit_debuffs()
                dream = min(14 if ef["e5"] else 12, dream + 1)
                knot_gain = 1 + (1 if soul == "NamelessDecoy" else 0)
                knots = min(9, knots + knot_gain)
                clones = 0
                mirage_thread_active = False

        # Trigger 4-dash Octobolt chain when charges ready
        can_start_chain = (not dash_chain_active) and dash_charges == int(prof["DashMaxCharges"]) and dash_cd == 0
        can_continue_chain = dash_chain_active and dash_charges > 0 and dash_recast_cd == 0 and dash_active_ticks == 0
        if can_start_chain or can_continue_chain:
            dash_chain_active = True
            charge_idx = int(prof["DashMaxCharges"]) - dash_charges
            dash_charges -= 1
            dash_cd = eff_dash_cd
            dash_active_ticks = DASH_DURATION
            clones += 1
            if soul == "MirageWeft":
                mirage_thread_active = True
            if dash_charges > 0:
                dash_recast_cd = eff_dash_recast
            else:
                dash_chain_active = False
                clone_fuse = eff_clone_fuse

            d_mults = prof["DashSlashDamageMults"]
            d_mult = d_mults[min(charge_idx, len(d_mults) - 1)]
            dmg_dash += d_mult * dash_overcap * dash_uptime
            combo_step = 0
            beat_elapsed = 0.0
            beat_hit_done = False
            continue

        # LMB Held Swing when not dashing
        if dash_active_ticks == 0:
            beat_dur = 20.0 if combo_step == 3 else 14.0
            beat_elapsed += lmb_speed
            if not beat_hit_done and beat_elapsed >= 4.0:
                beat_hit_done = True
                if combo_step == 3:
                    # Hit 4 Void-Rending Slash (95% uptime) + Melee Double-Hit Echo (20% uptime):
                    # Void-Rending Slash ALWAYS fires FIRST at 100% (normal Naught CRIT + E1,
                    # 30% Scaling Def Pen, Knot Resonance). Inside Full Domain, rail hits also
                    # apply/refresh Crimson Nihility (Void Affliction).
                    # When in melee reach (melee_uptime), the blade arc lands second as an echo at
                    # sure_hit_double_hit_mult. On rail miss, Domain Horizon Cut hits at 100% (+ melee echo)
                    # while outside Domain only the melee blade arc can land (melee_uptime).
                    knot_mult = 1.0 + knots * rail_knot_bonus
                    normal_beat4 = beat3_mult * lmb_overcap * e4_mult(False, True)
                    rail_hit = normal_beat4 * knot_mult
                    hit4_rail_part = rail_hit * rail_hit_rate
                    hit4_arc_echo = normal_beat4 * sure_hit_double_hit_mult * (rail_hit_rate * melee_uptime)
                    hit4_graze_part = (
                        normal_beat4 * (1.0 - rail_hit_rate) * (1.0 + melee_uptime * sure_hit_double_hit_mult)
                        if in_domain()
                        else normal_beat4 * (1.0 - rail_hit_rate) * melee_uptime
                    )
                    dmg_hit4_rail += hit4_rail_part
                    dmg_lmb += hit4_rail_part + hit4_arc_echo + hit4_graze_part
                    if red_oni_knot_primed and rail_hit_rate > 0.0:
                        red_oni_knot_primed = False
                        knots = min(9, knots + int(prof["RedOniOpenerKnots"]))
                    if in_domain() and rail_hit_rate > 0.0:
                        rail_shred_credit += rail_hit_rate
                        if rail_shred_credit >= 1.0 - 1e-9:
                            rail_shred_credit -= 1.0
                            shred_dur = (
                                prof["E4DomainShredDurationTicks"]
                                if ef["e4"]
                                else prof["DomainShredDurationTicks"]
                            )
                            domain_shred_timer = int(shred_dur)
                    if in_domain() or rail_hit_rate > 0.0:
                        apply_hit_debuffs()
                else:
                    # Beats 1-3: 100% Horizon Cut + melee double-hit echo inside Domain; 20% True Melee outside Domain.
                    if in_domain():
                        dmg_lmb += (1.0 + melee_uptime * sure_hit_double_hit_mult) * lmb_overcap * e4_mult(False, True)
                        apply_hit_debuffs()
                    else:
                        dmg_lmb += melee_uptime * lmb_overcap * e4_mult(False, True)
                        if melee_uptime > 0.0:
                            melee_hit_credit += melee_uptime
                            if melee_hit_credit >= 1.0 - 1e-9:
                                melee_hit_credit -= 1.0
                                apply_hit_debuffs()
            if beat_elapsed >= beat_dur:
                combo_step = (combo_step + 1) % 4
                beat_elapsed = 0.0
                beat_hit_done = False

    # Pure LMB+Rail baseline (same real-fight uptimes & atk_spd, no abilities, no charms, no Domain, no E4/E6)
    pure_lmb_hits_per_cycle, pure_lmb_dmg_per_cycle, _ = _pure_lmb_cycle_metrics(
        beat3_mult, rail_hit_rate, melee_uptime, sure_hit_double_hit_mult
    )
    pure_lmb_hits_per_sec = (pure_lmb_hits_per_cycle / (62.0 / 60.0)) * lmb_speed
    pure_lmb_hit_mult = pure_lmb_dmg_per_cycle / pure_lmb_hits_per_cycle
    pure_lmb_total = pure_lmb_hits_per_sec * pure_lmb_hit_mult * lmb_overcap * (sim_ticks / 60.0)

    dmg_ult_with_ex = dmg_ult + dmg_ex
    raw_total_kit = dmg_lmb + dmg_dash + dmg_volley + dmg_rift_dot + dmg_ult_with_ex + dmg_charm_procs
    # A4 ("The Abyss"): permanent Post-Evil-Boss base-kit self-only Final DMG multiplier on Naught damage.
    # Counts distinct non-Void-Affliction debuffs only (Mirage Fizzle + external debuffs; excludes Crimson Nihility / Withered River / Shadow Crucible).
    non_void_debuffs = (1 if has_sig else 0) + max(0, ext_debuffs)
    abyss_bonus = (
        compute_abyss_final_damage_bonus(non_void_debuffs, prof["AbyssDamageBonusByDebuffCount"])
        if has_a4
        else 0.0
    )
    abyss_mult = 1.0 + abyss_bonus
    total_kit = raw_total_kit * abyss_mult
    kit_mult = total_kit / pure_lmb_total
    shred_uptime = domain_shred_ticks / sim_ticks
    active_domain_def_shred = prof["E4DomainDefenseShredFraction"] if ef["e4"] else prof["DomainDefenseShredFraction"]
    active_domain_dr_shred = prof["E4DomainDrShredFraction"] if ef["e4"] else prof["DomainDrShredFraction"]
    domain_def_shred = active_domain_def_shred * shred_uptime
    scaling_def_shred = minor_def_pen + rail_def_pen * (dmg_hit4_rail / raw_total_kit)
    domain_dr_shred = active_domain_dr_shred * shred_uptime
    withered_dr_bypass = 0.0
    karma_dr_bypass = 0.0
    eff_vuln = 0.0

    # Tide / Ruin charm passive debuff multipliers
    if tide == "WitheredRiver":
        withered_dr_bypass += prof["WitheredRiverDrPeel"]
    if ruin == "KarmaSever":
        # True-ult strikes get full def pen + DR bypass; E6 inherited strikes (NaughtHeldSwing, NaughtSlashVisual,
        # NaughtCycleSlash, OctoboltCrossRift — excluding NaughtDash) get KarmaSeverE6Scale DR bypass only.
        dmg_true_ult = dmg_ult_with_ex + dmg_true_ult_charm
        dmg_e6_inherited = dmg_lmb + dmg_volley + dmg_rift_dot
        scaling_def_shred += prof["KarmaSeverUltDefPen"] * (dmg_true_ult / raw_total_kit)
        karma_weight = dmg_true_ult
        if ef["e6"]:
            karma_weight += prof["KarmaSeverE6Scale"] * dmg_e6_inherited
        karma_dr_bypass += prof["KarmaSeverBossDrPeel"] * (karma_weight / raw_total_kit)

    eff_def_shred = 1.0 - (1.0 - min(1.0, domain_def_shred)) * (1.0 - min(1.0, scaling_def_shred))
    charm_dr_bypass = withered_dr_bypass + karma_dr_bypass
    eff_dr_bypass = domain_dr_shred + charm_dr_bypass

    first_ult_s = round(ult_cast_ticks[0] / 60.0, 2) if ult_cast_ticks else None
    steady_state_ult_s = (
        round((ult_cast_ticks[-1] - ult_cast_ticks[0]) / (len(ult_cast_ticks) - 1) / 60.0, 2)
        if len(ult_cast_ticks) >= 2
        else None
    )

    return {
        "node": node,
        "loadout": f"{soul or '-'}/{tide or '-'}/{ruin or '-'}",
        "kit_mult": kit_mult,
        "abyss_final_dmg_bonus": abyss_bonus,
        "def_shred": eff_def_shred,
        "domain_def_shred": domain_def_shred,
        "scaling_def_shred": scaling_def_shred,
        "dr_bypass": eff_dr_bypass,
        "domain_dr_shred": domain_dr_shred,
        "withered_dr_bypass": withered_dr_bypass,
        "karma_dr_bypass": karma_dr_bypass,
        "charm_dr_bypass": charm_dr_bypass,
        "vuln": eff_vuln,
        "shred_uptime": shred_uptime,
        "ult_casts": ult_casts,
        "first_ult_s": first_ult_s,
        "steady_state_ult_s": steady_state_ult_s,
        "ex_procs": ex_procs,
        "shares": {
            "lmb": dmg_lmb / raw_total_kit * 100.0,
            "dash": dmg_dash / raw_total_kit * 100.0,
            "volley": dmg_volley / raw_total_kit * 100.0,
            "rift_dot": dmg_rift_dot / raw_total_kit * 100.0,
            "ult": dmg_ult_with_ex / raw_total_kit * 100.0,
            "charm": dmg_charm_procs / raw_total_kit * 100.0,
        },
    }


def _stage_minor_trace_bonuses(wb: dict, track: str, era: str, stage: str) -> tuple[float, float, float]:
    """Return (damage_pct, crit_damage_pct, def_pen_pct) unlocked from MinorTraces at this stage."""
    traces = wb.get("minor_traces") or ()
    if not traces:
        return 0.0, 0.0, 0.0
    if track == "vanilla":
        stage_idx = VANILLA_STAGE_TO_TABLE_IDX[stage]
    else:
        stage_idx = CALAMITY_STAGE_TO_TABLE_IDX[(era, stage)]
    dmg = 0.0
    crit_dmg = 0.0
    def_pen = 0.0
    for tr in traces:
        req = tr["vanilla_stage"]
        if track == "calamity":
            req = VANILLA_TO_CALAMITY_STAGE_IDX[req]
        if stage_idx < req:
            continue
        stat = tr["stat"]
        if stat == "Damage":
            dmg += tr["bonus"]
        elif stat == "CritDamage":
            crit_dmg += tr["bonus"]
        elif stat == "DefPen":
            def_pen += tr["bonus"]
    return dmg, crit_dmg, def_pen


def _solve_base_dmg_with_extras(target_kit_dps, st, boss_def, boss_dr, profile, kit, extra):
    lo, hi = 1.0, 50000.0
    for _ in range(40):
        mid = 0.5 * (lo + hi)
        if shb.eval_dps(mid, st, boss_def, boss_dr, profile, kit, extra=extra, is_lmb=False) < target_kit_dps:
            lo = mid
        else:
            hi = mid
    return max(1, round(hi))


def _light_cone_tier(era: str, stage: str) -> int:
    if era == "calamity_post_ml" or (era == "vanilla" and stage == "Endgame"):
        return 2
    if era == "calamity_hm" or (
        era == "vanilla" and stage not in ("Gearing up", "Pre-bosses", "Pre-Skeletron", "Pre-Wall of Flesh")
    ):
        return 1
    return 0


def _stage_light_cone_bonuses(wb: dict, era: str, stage: str, has_sig: bool, ext_debuffs: int) -> tuple[float, float, float]:
    """Return (passive_dmg_pct_frac, passive_crit_pct_pts, mirage_fizzle_final_dmg_frac) for Along the Passing Shore."""
    if not has_sig:
        return 0.0, 0.0, 0.0
    tier = _light_cone_tier(era, stage)
    dmg_bonus = float(wb["lc_dmg"][min(tier, len(wb["lc_dmg"]) - 1)])
    crit_bonus = float(wb["lc_crit"][min(tier, len(wb["lc_crit"]) - 1)])
    max_fizzle = float(wb["lc_fizzle"][min(tier, len(wb["lc_fizzle"]) - 1)])
    cap = max(1, int(wb.get("lc_fizzle_cap", 4)))
    distinct_debuffs = min(cap, 1 + max(0, ext_debuffs))
    fizzle_bonus = max_fizzle * (distinct_debuffs / float(cap))
    return dmg_bonus, crit_bonus, fizzle_bonus


def _apply_sig_slot_swap(st: dict, has_sig: bool) -> dict:
    """When Signature is equipped, replace 1 standard offensive accessory slot (2/4/4 total)."""
    out = dict(st)
    if not has_sig:
        return out
    out["dmg_pct"] = max(0.0, out.get("dmg_pct", 0.0) - out.get("swap_dmg_pct", 0.0))
    out["dmg_true_melee"] = max(0.0, out.get("dmg_true_melee", 0.0) - out.get("swap_dmg_true_melee", 0.0))
    out["crit_pct"] = max(0.0, out.get("crit_pct", 0.0) - out.get("swap_crit_pct", 0.0))
    out["crit_dmg_pct"] = max(0.0, out.get("crit_dmg_pct", 0.0) - out.get("swap_crit_dmg_pct", 0.0))
    out["atk_spd"] = max(0.0, out.get("atk_spd", 0.0) - out.get("swap_speed_m", 0.0))
    out["armor_pen"] = max(0.0, out.get("armor_pen", 0.0) - out.get("swap_armor_pen", 0.0))
    return out


def _real_boss_target_dps(source: dict, target_col: str) -> float:
    """Compute MNL-capped real-fight boss DPS benchmark = true_melee_100 * 0.60 (equals hp/(real_s-invuln_s) uncapped)."""
    return float(source[target_col]) * 0.60


def _stage_bonus_crit_pct(wb: dict, track: str, era: str, stage: str, node: str, has_sig: bool) -> float:
    """Return total bonus crit percentage points from stage table, E1, and Light Cone passive."""
    if track == "vanilla":
        tbl_idx = VANILLA_STAGE_TO_TABLE_IDX[stage]
        bonus_crit = float(wb["vanilla_crit"][tbl_idx])
    else:
        tbl_idx = CALAMITY_STAGE_TO_TABLE_IDX[(era, stage)]
        bonus_crit = float(wb["calamity_crit"][tbl_idx])
    if shb.UNLOCK_ORDER.index(node) >= shb.UNLOCK_ORDER.index("E1"):
        bonus_crit += float(wb[track]["E1CritBonus"])
    if has_sig:
        lc_tier = _light_cone_tier(era, stage)
        bonus_crit += float(wb["lc_crit"][min(lc_tier, len(wb["lc_crit"]) - 1)])
    return bonus_crit


def _stage_crit_and_tier(wb: dict, track: str, era: str, stage: str, node: str, base_crit_pct: float, has_sig: bool) -> float:
    """Compute effective crit probability (0..1) including table bonus crit, E1 crit, and Light Cone passive crit."""
    # base_crit (4%) + Godly prefix (5%) = 9.0%
    return min(1.0, (base_crit_pct + 9.0 + _stage_bonus_crit_pct(wb, track, era, stage, node, has_sig)) / 100.0)


def build_sim_profile(
    wb: dict, scenario: str, track: str = "calamity", has_sig: bool = True,
    ext_debuffs: int = 1, rail_hit_rate: float = DEFAULT_RAIL_HIT_RATE, double_hit_rate: float = DEFAULT_MELEE_UPTIME
) -> dict:
    """Build the solver profile from simulated rotation data at representative progression stages."""
    _, stats = shb.load_inputs()
    calamity_stages = {
        "Pre-Boss": ("calamity_pre_hm", "Pre-Boss"),
        "A2": ("calamity_pre_hm", "Pre-Eater of Worlds / Brain of Cthulhu"),
        "A4": ("calamity_pre_hm", "Pre-Skeletron"),
        "A6": ("calamity_pre_hm", "Pre-Wall of Flesh"),
        "E1": ("calamity_hm", "Pre-Mechanical Bosses"),
        "E2": ("calamity_hm", "Post-Mechanical Boss 1"),
        "E3": ("calamity_hm", "Pre-Plantera"),
        "E4": ("calamity_hm", "Pre-Golem"),
        "E5": ("calamity_hm", "Pre-Lunar Events"),
        "E6": ("calamity_post_ml", "Pre-Yharon"),
    }
    vanilla_stages = {
        "Pre-Boss": ("vanilla", "Gearing up"), "A2": ("vanilla", "Pre-Skeletron"),
        "A4": ("vanilla", "Pre-Skeletron"), "A6": ("vanilla", "Pre-Wall of Flesh"),
        "E1": ("vanilla", "Gearing up in Hardmode"), "E2": ("vanilla", "Pre-3 mechanical bosses"),
        "E3": ("vanilla", "Pre-Plantera"), "E4": ("vanilla", "Pre-Golem"),
        "E5": ("vanilla", "Pre-Lunatic Cultist"), "E6": ("vanilla", "Pre-Moon Lord"),
    }
    rep_stage = vanilla_stages if track == "vanilla" else calamity_stages
    prof = wb[track]
    kit_nodes = {}
    sim_rows = []
    for node in shb.UNLOCK_ORDER:
        era, stage = rep_stage[node]
        st = _apply_sig_slot_swap(stats[(era, stage, "M")], has_sig)
        atk_spd = st["atk_spd"]
        _, minor_crit_dmg, minor_def_pen = _stage_minor_trace_bonuses(wb, track, era, stage)
        crit_c = _stage_crit_and_tier(wb, track, era, stage, node, st["crit_pct"], has_sig)
        crit_d = 2.0 + st["crit_dmg_pct"] + minor_crit_dmg
        is_post_ml = (era == "calamity_post_ml") or (era == "vanilla" and stage == "Endgame")
        sim = simulate_rotation(
            prof,
            node,
            atk_spd,
            crit_chance=crit_c,
            crit_dmg_mult=crit_d,
            scenario=scenario,
            has_sig=has_sig,
            ext_debuffs=ext_debuffs,
            beat3_mult=wb["beat3_mult"],
            rail_def_pen=wb["rail_def_pen"],
            rail_knot_bonus=wb["rail_knot_bonus"],
            rail_hit_rate=rail_hit_rate,
            double_hit_rate=double_hit_rate,
            sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
            e4_ult_mult=wb["e4_ult_mult"],
            is_post_ml=is_post_ml,
            minor_def_pen=minor_def_pen,
        )
        sim_rows.append(sim)
        kit_nodes[node] = {
            "kit_mult": round(sim["kit_mult"], 3),
            "abyss_final_dmg_bonus": round(sim.get("abyss_final_dmg_bonus", 0.0), 4),
            "def_shred": round(sim["def_shred"], 4),
            "domain_def_shred": round(sim.get("domain_def_shred", 0.0), 4),
            "scaling_def_shred": round(sim.get("scaling_def_shred", 0.0), 4),
            "vuln": round(sim["vuln"], 4),
            "dr_bypass": round(sim["dr_bypass"], 4),
            "withered_dr_bypass": round(sim.get("withered_dr_bypass", 0.0), 4),
            "karma_dr_bypass": round(sim.get("karma_dr_bypass", 0.0), 4),
            "charm_dr_bypass": round(sim.get("charm_dr_bypass", 0.0), 4),
            "true_dmg_share": 0.0,
        }

    double_hit_mult = wb["sure_hit_double_hit_mult"]
    pure_lmb_hits_per_cycle, pure_lmb_dmg_per_cycle, pure_lmb_rail_share = _pure_lmb_cycle_metrics(
        wb["beat3_mult"], rail_hit_rate, double_hit_rate, double_hit_mult
    )
    profile = {
        "name": "Acheron (Naught — WeepForTheDeparted)",
        "class": "M",
        "archetype": "true_melee",
        "track": track,
        "weapon_prefix": "godly",
        "base_crit": 4.0,
        "scales_atk_spd": True,
        "lmb_hits_per_sec": round(pure_lmb_hits_per_cycle / (62.0 / 60.0), 4),
        "lmb_hit_mult": round(pure_lmb_dmg_per_cycle / pure_lmb_hits_per_cycle, 4),
        "pure_lmb_rail_share": round(pure_lmb_rail_share, 4),
        "kit_nodes": kit_nodes,
        "light_cone": {
            "pre_hm": {"dmg_pct": wb["lc_dmg"][0], "crit_pct": wb["lc_crit"][0], "mult_dmg": wb["lc_fizzle"][0]},
            "hm": {"dmg_pct": wb["lc_dmg"][1], "crit_pct": wb["lc_crit"][1], "mult_dmg": wb["lc_fizzle"][1]},
            "post_ml": {"dmg_pct": wb["lc_dmg"][2], "crit_pct": wb["lc_crit"][2], "mult_dmg": wb["lc_fizzle"][2]},
        },
    }
    return profile, sim_rows


def compute_ult_cadence_diagnostic(
    wb: dict,
    track: str = "calamity",
    has_sig: bool = True,
    rail_hit_rate: float = DEFAULT_RAIL_HIT_RATE,
    double_hit_rate: float = DEFAULT_MELEE_UPTIME,
) -> dict:
    """Report first-Ult and steady-state Ult cadence at ext_debuffs=0 (Solo E2) and ext_debuffs=8 (Max E6 Post-ML)."""
    _, stats = shb.load_inputs()
    solo_key = ("calamity_hm", "Post-Mechanical Boss 1", "M") if track == "calamity" else ("vanilla", "Pre-3 mechanical bosses", "M")
    max_key = ("calamity_post_ml", "Pre-Yharon", "M") if track == "calamity" else ("vanilla", "Endgame", "M")
    solo_st = _apply_sig_slot_swap(stats[solo_key], has_sig) if solo_key in stats else {"atk_spd": 0.30, "crit_pct": 35.0, "crit_dmg_pct": 0.0}
    max_st = _apply_sig_slot_swap(stats[max_key], has_sig) if max_key in stats else {"atk_spd": 0.30, "crit_pct": 50.0, "crit_dmg_pct": 0.0}
    solo = simulate_rotation(
        wb[track], "E2", solo_st["atk_spd"], scenario="charmed", has_sig=has_sig, ext_debuffs=0,
        beat3_mult=wb["beat3_mult"], rail_def_pen=wb["rail_def_pen"], rail_knot_bonus=wb["rail_knot_bonus"],
        rail_hit_rate=rail_hit_rate, double_hit_rate=double_hit_rate,
        sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"], e4_ult_mult=wb["e4_ult_mult"],
        is_post_ml=False, sim_ticks=CADENCE_SIM_TICKS,
    )
    peak = simulate_rotation(
        wb[track], "E6", max_st["atk_spd"], scenario="charmed", has_sig=has_sig, ext_debuffs=8,
        beat3_mult=wb["beat3_mult"], rail_def_pen=wb["rail_def_pen"], rail_knot_bonus=wb["rail_knot_bonus"],
        rail_hit_rate=rail_hit_rate, double_hit_rate=double_hit_rate,
        sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"], e4_ult_mult=wb["e4_ult_mult"],
        is_post_ml=True, sim_ticks=CADENCE_SIM_TICKS,
    )
    return {
        "track": track,
        "solo_ext0_e2": {
            "first_ult_s": solo["first_ult_s"],
            "steady_state_ult_s": solo["steady_state_ult_s"],
            "ult_casts_600s": solo["ult_casts"],
        },
        "max_ext8_e6": {
            "first_ult_s": peak["first_ult_s"],
            "steady_state_ult_s": peak["steady_state_ult_s"],
            "ult_casts_600s": peak["ult_casts"],
        },
    }


def source_provenance(path: Path) -> dict:
    """Record absolute source path and content fingerprint for reproducible baselines."""
    return {"path": str(path.resolve()), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}


def audit_rows(wb: dict, profiles: dict, sim_rows: dict, scenario: str, rail_hit_rate: float, has_sig: bool, ext_debuffs: int, double_hit_rate: float = DEFAULT_MELEE_UPTIME) -> dict:
    """Build full-identity rows using the matching progression-track profile for each era."""
    curve, stats = shb.load_inputs()
    target_col = shb.ARCHETYPE_COL[profiles["vanilla"]["archetype"]][0]
    sim_by_node = {track: {row["node"]: row for row in rows} for track, rows in sim_rows.items()}
    rows = []
    def _make_e6_sim(track_name: str, era_name: str, stage_name: str, post_ml: bool):
        key = (era_name, stage_name, "M")
        if key not in stats:
            return None
        s_st = _apply_sig_slot_swap(stats[key], has_sig)
        _, s_minor_crit_dmg, s_minor_def_pen = _stage_minor_trace_bonuses(wb, track_name, era_name, stage_name)
        s_crit_c = _stage_crit_and_tier(wb, track_name, era_name, stage_name, "E6", s_st["crit_pct"], has_sig)
        return simulate_rotation(
            wb[track_name],
            "E6",
            s_st["atk_spd"],
            crit_chance=s_crit_c,
            crit_dmg_mult=2.0 + s_st["crit_dmg_pct"] + s_minor_crit_dmg,
            scenario=scenario,
            has_sig=has_sig,
            ext_debuffs=ext_debuffs,
            beat3_mult=wb["beat3_mult"],
            rail_def_pen=wb["rail_def_pen"],
            rail_knot_bonus=wb["rail_knot_bonus"],
            rail_hit_rate=rail_hit_rate,
            double_hit_rate=double_hit_rate,
            sure_hit_double_hit_mult=wb["sure_hit_double_hit_mult"],
            e4_ult_mult=wb["e4_ult_mult"],
            is_post_ml=post_ml,
            minor_def_pen=s_minor_def_pen,
        )

    def _kit_from_sim(sim_data: dict) -> dict:
        return {
            "kit_mult": round(sim_data["kit_mult"], 3),
            "abyss_final_dmg_bonus": round(sim_data.get("abyss_final_dmg_bonus", 0.0), 4),
            "def_shred": round(sim_data["def_shred"], 4),
            "domain_def_shred": round(sim_data.get("domain_def_shred", 0.0), 4),
            "scaling_def_shred": round(sim_data.get("scaling_def_shred", 0.0), 4),
            "vuln": round(sim_data["vuln"], 4),
            "dr_bypass": round(sim_data["dr_bypass"], 4),
            "withered_dr_bypass": round(sim_data.get("withered_dr_bypass", 0.0), 4),
            "karma_dr_bypass": round(sim_data.get("karma_dr_bypass", 0.0), 4),
            "charm_dr_bypass": round(sim_data.get("charm_dr_bypass", 0.0), 4),
            "true_dmg_share": 0.0,
        }

    def _zero_dr_armor_pen(kit_data: dict, boss_def: float, boss_dr: float) -> float:
        if boss_dr > 0.0 or boss_def <= 0.0:
            return 0.0
        # WeepCompatibility.ApplyProportionalDrBypass uses post-shred defense (not ScalingArmorPenetration)
        # and floors WitheredRiver and KarmaSever separately under the shared 30% DR bypass cap.
        post_shred_def = boss_def * (1.0 - min(shb.CHRYSOS_CAPS["def_shred"], kit_data.get("domain_def_shred", 0.0)))
        cap = shb.CHRYSOS_CAPS["dr_bypass"]
        if "withered_dr_bypass" in kit_data or "karma_dr_bypass" in kit_data:
            d1 = min(cap, max(0.0, kit_data.get("withered_dr_bypass", 0.0)))
            d2 = min(max(0.0, cap - d1), max(0.0, kit_data.get("karma_dr_bypass", 0.0)))
            return float(math.floor(post_shred_def * d1) + math.floor(post_shred_def * d2))
        charm_bypass = max(0.0, kit_data.get("charm_dr_bypass", 0.0))
        return float(math.floor(post_shred_def * min(cap, charm_bypass)))

    vanilla_endgame_sim = _make_e6_sim("vanilla", "vanilla", "Endgame", True)
    calamity_pre_ml_sim = _make_e6_sim("calamity", "calamity_hm", "Pre-Moon Lord", False)
    prev_solved = {"vanilla": 0, "calamity": 0}
    for source in curve:
        era, stage = source["era"], source["stage"]
        st = _apply_sig_slot_swap(stats[(era, stage, "M")], has_sig)
        st["dmg_pct"] += shb.menacing_bonus(era, stage)
        node = shb.STAGE_UNLOCK[(era, stage)]
        track = "vanilla" if era == "vanilla" else "calamity"
        profile = profiles[track]
        override_sim = None
        if era == "vanilla" and stage == "Endgame":
            override_sim = vanilla_endgame_sim
        elif era == "calamity_hm" and stage == "Pre-Moon Lord":
            override_sim = calamity_pre_ml_sim
        if override_sim is not None:
            rotation = override_sim
            kit = _kit_from_sim(override_sim)
        else:
            kit = shb.resolve_kit_node(profile, node)
            rotation = sim_by_node[track][node]
        if era == "vanilla":
            index = VANILLA_STAGE_TO_TABLE_IDX[stage]
            current_damage = wb["vanilla_dmg"][index]
        else:
            index = CALAMITY_STAGE_TO_TABLE_IDX[(era, stage)]
            current_damage = wb["calamity_dmg"][index]
        bonus_crit = _stage_bonus_crit_pct(wb, track, era, stage, node, has_sig)
        lc_dmg, _, lc_fizzle = _stage_light_cone_bonuses(wb, era, stage, has_sig, ext_debuffs)
        minor_dmg, minor_crit_dmg, minor_def_pen = _stage_minor_trace_bonuses(wb, track, era, stage)
        target = _real_boss_target_dps(source, target_col)
        boss_def = float(source["def"])
        boss_dr = float(source["dr"])
        pure_lmb_rail_share = float(profile.get("pure_lmb_rail_share", 0.0))
        abyss_bonus = float(kit.get("abyss_final_dmg_bonus", 0.0))
        withered_dr = float(kit.get("withered_dr_bypass", 0.0))
        lmb_mult_dmg = (1.0 + lc_fizzle) * (1.0 + abyss_bonus) - 1.0
        lmb_extras = {
            "crit_pct": float(bonus_crit),
            "dmg_pct": minor_dmg + lc_dmg,
            "crit_dmg": minor_crit_dmg,
            "def_shred": minor_def_pen + wb["rail_def_pen"] * pure_lmb_rail_share,
            "dr_bypass": withered_dr,
            "mult_dmg": lmb_mult_dmg,
        }
        if boss_dr <= 0.0 and boss_def > 0.0 and withered_dr > 0.0:
            lmb_extras["armor_pen"] = float(math.floor(boss_def * min(shb.CHRYSOS_CAPS["dr_bypass"], withered_dr)))
        kit_extras = {
            "crit_pct": float(bonus_crit),
            "dmg_pct": minor_dmg + lc_dmg,
            "crit_dmg": minor_crit_dmg,
            "mult_dmg": lc_fizzle,
        }
        dr_to_ap = _zero_dr_armor_pen(kit, boss_def, boss_dr)
        if dr_to_ap > 0.0:
            kit_extras["armor_pen"] = dr_to_ap
        stage_kit = kit
        if boss_dr > 0.0 and kit.get("domain_def_shred", 0.0) > 0.0:
            stage_kit = dict(kit)
            if "scaling_def_shred" in kit:
                stage_kit["def_shred"] = kit["scaling_def_shred"]
            else:
                stage_kit["def_shred"] = max(0.0, kit["def_shred"] - kit["domain_def_shred"])
        desired_kit = target * SOLVER_TARGET_MULT
        mnl_raw = source.get("mnl_dps")
        if mnl_raw:
            desired_kit = min(desired_kit, float(mnl_raw))
        solved_damage = _solve_base_dmg_with_extras(desired_kit, st, boss_def, boss_dr, profile, stage_kit, kit_extras)
        solved_damage = max(solved_damage, prev_solved[track])
        prev_solved[track] = solved_damage
        lmb_dps = shb.eval_dps(current_damage, st, boss_def, boss_dr, profile, stage_kit, extra=lmb_extras, is_lmb=True)
        kit_dps = shb.eval_dps(current_damage, st, boss_def, boss_dr, profile, stage_kit, extra=kit_extras)
        rows.append({"era": era, "stage": stage, "node": node, "current_damage": current_damage,
                     "solved_damage": solved_damage,
                     "kit_pct": kit_dps / target * 100.0, "lmb_pct": lmb_dps / target * 100.0,
                     "rotation_shares": rotation["shares"]})
    provenance = {
        "scenario": scenario, "rail_hit_rate": rail_hit_rate, "has_sig": has_sig,
        "ext_debuffs": ext_debuffs, "target_source": source_provenance(CURVE_CSV),
        "input_source": source_provenance(STATS_CSV),
        "balance_source": [source_provenance(WEEP_ROOT / "Common" / "Tuning" / "WeepBalance.cs"),
                           source_provenance(WEEP_ROOT / "Common" / "Tuning" / "WeepLightConeTuning.cs"),
                           source_provenance(WEEP_ROOT / "Common" / "Systems" / "NihilityProgression.cs")],
    }
    for row in rows:
        row["comparability"] = provenance
    return {"schema_version": validation.SCHEMA_VERSION, "comparability": provenance, "rows": rows}


def audit_current_tables(wb: dict, profile: dict, sim_rows: list[dict] | None = None,
                         scenario: str = "charmed", rail_hit_rate: float = DEFAULT_RAIL_HIT_RATE,
                         has_sig: bool = True, ext_debuffs: int = 1, double_hit_rate: float = DEFAULT_MELEE_UPTIME):
    """Compatibility wrapper: print concise live-table diagnostics."""
    if "vanilla" in profile:
        profiles = profile
        if sim_rows is None:
            sim_rows = {track: build_sim_profile(wb, scenario, track, has_sig, ext_debuffs, rail_hit_rate, double_hit_rate)[1] for track in profiles}
    else:
        profiles = {profile["track"]: profile}
        other = "calamity" if profile["track"] == "vanilla" else "vanilla"
        profiles[other] = build_sim_profile(wb, scenario, other, has_sig, ext_debuffs, rail_hit_rate, double_hit_rate)[0]
        if sim_rows is None:
            sim_rows = {track: build_sim_profile(wb, scenario, track, has_sig, ext_debuffs, rail_hit_rate, double_hit_rate)[1] for track in profiles}
        else:
            sim_rows = {profile["track"]: sim_rows,
                        other: build_sim_profile(wb, scenario, other, has_sig, ext_debuffs, rail_hit_rate, double_hit_rate)[1]}
    report = audit_rows(wb, profiles, sim_rows, scenario, rail_hit_rate, has_sig, ext_debuffs, double_hit_rate)
    print(f"{'Stage':<50} | {'Node':<8} | {'Cur':>4} {'Solv':>4} | {'Kit%':>7} {'LMB%':>7} | Status")
    for row in report["rows"]:
        flags = validation.deviations(row, validation.DEFAULT_BANDS)
        status = "OK" if not any(flags.values()) else ",".join(k for k, v in flags.items() if v)
        print(f"{row['era']}:{row['stage']:<40} | {row['node']:<8} | {row['current_damage']:>4} {row['solved_damage']:>4} | {row['kit_pct']:>6.1f}% {row['lmb_pct']:>6.1f}% | {status}")
    return report


MAX_SWEEP_CANDIDATES = 60

ULT_MULT_KEYS = (
    "RainbladeBaseMult",
    "RainbladeKnotMult",
    "E3RainbladeBaseMult",
    "E3RainbladeKnotMult",
    "ResurgeBaseMult",
    "ResurgeKnotMult",
    "E5ResurgeBaseMult",
    "E5ResurgeKnotMult",
)


def apply_scaling(wb: dict, octo_scale: float = 1.0, ult_scale: float = 1.0, sync_scale: float = 1.0):
    for tr in ("vanilla", "calamity"):
        p = wb[tr]
        if octo_scale != 1.0:
            p["DashSlashDamageMults"] = [round(x * octo_scale, 2) for x in p["DashSlashDamageMults"]]
            p["CycleSlashDamageMult"] = round(p["CycleSlashDamageMult"] * octo_scale, 2)
            p["E5CycleSlashDamageMult"] = round(p["E5CycleSlashDamageMult"] * octo_scale, 2)
        if ult_scale != 1.0:
            for k in ULT_MULT_KEYS:
                p[k] = round(p[k] * ult_scale, 2)
        if sync_scale != 1.0:
            p["SyncMirrorRainbladeMult"] = round(p["SyncMirrorRainbladeMult"] * sync_scale, 2)


def apply_overrides(wb: dict, overrides: list[str]):
    for raw in overrides:
        if "=" not in raw:
            raise ValueError(f"Invalid --override '{raw}'; expected KEY=VALUE")
        key, val_str = raw.split("=", 1)
        key, val_str = key.strip(), val_str.strip()
        if not val_str:
            raise ValueError(f"Override '{key}' requires a value")
        for tr in ("vanilla", "calamity"):
            p = wb[tr]
            if key not in p:
                raise ValueError(f"Unknown balance key '{key}' in {tr} profile")
            cur = p[key]
            try:
                if isinstance(cur, list):
                    values = [float(x.strip()) for x in val_str.split(",")]
                    if not values or any(not math.isfinite(value) for value in values):
                        raise ValueError("values must be finite")
                    if len(values) != len(cur):
                        raise ValueError(f"expected {len(cur)} values")
                    p[key] = values
                elif isinstance(cur, int):
                    value = float(val_str)
                    if not math.isfinite(value):
                        raise ValueError("value must be finite")
                    p[key] = int(round(value))
                else:
                    p[key] = float(val_str)
                    if not math.isfinite(p[key]):
                        raise ValueError("value must be finite")
            except ValueError as error:
                raise ValueError(f"Invalid override '{raw}': {error}") from error


def parse_bands(args):
    return validation.validate_bands({
        "kit": parse_csv_floats(args.kit_band, "kit band"),
        "lmb": parse_csv_floats(args.lmb_band, "lmb band"),
    })


def run_sweep(args):
    rates = parse_csv_floats(args.sweep_rail_rates, "sweep rail rates")
    scales = parse_csv_floats(args.sweep_ult_scales, "sweep ultimate scales")
    if any(not 0.0 <= rate <= 1.0 for rate in rates) or any(not 0.1 <= scale <= 3.0 for scale in scales):
        raise ValueError("sweep rates must be in [0,1] and scales in [0.1,3]")
    if args.max_candidates <= 0 or args.max_candidates > MAX_SWEEP_CANDIDATES:
        raise ValueError(f"--max-candidates must be between 1 and {MAX_SWEEP_CANDIDATES}")
    candidate_count = len(rates) * len(scales) * 2
    if candidate_count > args.max_candidates:
        raise ValueError(f"sweep has {candidate_count} candidates, exceeding --max-candidates {args.max_candidates}")
    candidates = product(rates, scales, ("basekit", "charmed"))
    if args.ext_debuffs < 0 or not 0.1 <= args.octo_scale <= 3.0:
        raise ValueError("ext-debuffs must be non-negative and octo-scale in [0.1,3]")
    bands = parse_bands(args)
    summaries = []
    for rate, scale, scenario in candidates:
        wb = load_weep_balance()
        apply_scaling(wb, octo_scale=args.octo_scale, ult_scale=scale)
        apply_overrides(wb, args.override)
        profiles = {}
        sims = {}
        for track in ("vanilla", "calamity"):
            profiles[track], sims[track] = build_sim_profile(wb, scenario, track, not args.no_sig, args.ext_debuffs, rate, args.double_hit_rate)
        report = audit_rows(wb, profiles, sims, scenario, rate, not args.no_sig, args.ext_debuffs, args.double_hit_rate)
        rows = validation.assess(report["rows"], bands)["rows"]
        worst = max(rows, key=lambda row: max(row["deviations"].values()))
        all_sims = sims["vanilla"] + sims["calamity"]
        summary = {"scenario": scenario, "track": "both", "rail_hit_rate": rate, "ult_scale": scale,
                   "in_band": sum(row["status"] == "IN_BAND" for row in rows), "out_of_band": sum(row["status"] != "IN_BAND" for row in rows),
                   "stage_count": len(rows), "worst_stage": f"{worst['era']}:{worst['stage']}",
                   "worst_deviation": max(worst["deviations"].values()),
                   "kit_range": [min(row["kit_pct"] for row in rows), max(row["kit_pct"] for row in rows)],
                   "lmb_range": [min(row["lmb_pct"] for row in rows), max(row["lmb_pct"] for row in rows)],
                   "rotation_lmb_share_range": [min(row["shares"]["lmb"] for row in all_sims), max(row["shares"]["lmb"] for row in all_sims)],
                   "rotation_ult_share_range": [min(row["shares"]["ult"] for row in all_sims), max(row["shares"]["ult"] for row in all_sims)]}
        summaries.append(summary)
    summaries.sort(key=lambda item: (item["out_of_band"], item["worst_deviation"]))
    if args.json:
        print(json.dumps({"ranking": "fewest out-of-band stages, then smallest worst deviation; not an optimization guarantee", "bands": bands, "candidates": summaries}, separators=(",", ":"), allow_nan=False))
    else:
        print("Scenario/track | Rail | Ult | In/total | Worst stage (deviation) | Kit benchmark range | LMB benchmark range | Rotation LMB/Ult share ranges")
        for item in summaries:
            print(f"{item['scenario']}/{item['track']} | {item['rail_hit_rate']:.2f} | {item['ult_scale']:.2f} | "
                  f"in={item['in_band']} out={item['out_of_band']}/{item['stage_count']} | {item['worst_stage']} ({item['worst_deviation']:.1f}) | "
                  f"{item['kit_range'][0]:.1f}-{item['kit_range'][1]:.1f}% | {item['lmb_range'][0]:.1f}-{item['lmb_range'][1]:.1f}% | "
                  f"LMB {item['rotation_lmb_share_range'][0]:.1f}-{item['rotation_lmb_share_range'][1]:.1f}% / "
                  f"Ult {item['rotation_ult_share_range'][0]:.1f}-{item['rotation_ult_share_range'][1]:.1f}%")


def parse_csv_floats(raw, label):
    try:
        values = [float(part) for part in raw.split(",")]
    except ValueError as error:
        raise ValueError(f"invalid {label}") from error
    if not values or any(not math.isfinite(value) for value in values):
        raise ValueError(f"{label} must be finite and non-empty")
    return values


def configure_parser():
    ap = argparse.ArgumentParser(description="Explore or validate Naught balance against target-DPS bands.")
    ap.add_argument("--data-dir", default=os.environ.get("WEEP_CLASS_SETUP_DATA", str(Path(r"g:\GitRepos\ClassSetupData"))))
    ap.add_argument("--chrysoslib-dir", default=os.environ.get("CHRYSOSLIB_DIR", str(WEEP_ROOT.parent / "ChrysosLib")))
    ap.add_argument("--mode", choices=("explore", "validate"), default="explore")
    ap.add_argument("--scenario", choices=("basekit", "starter_charms", "charmed"), default="charmed")
    ap.add_argument("--track", choices=("vanilla", "calamity"), default="calamity")
    ap.add_argument("--ext-debuffs", type=int, default=1)
    ap.add_argument("--no-sig", action="store_true")
    ap.add_argument("--rail-hit-rate", type=float, default=DEFAULT_RAIL_HIT_RATE)
    ap.add_argument("--double-hit-rate", type=float, default=DEFAULT_MELEE_UPTIME)
    ap.add_argument("--override", action="append", default=[], metavar="KEY=VAL")
    ap.add_argument("--ult-scale", type=float, default=1.0)
    ap.add_argument("--octo-scale", type=float, default=1.0)
    ap.add_argument("--emit-profile", action="store_true")
    ap.add_argument("--sweep", action="store_true")
    ap.add_argument("--json", action="store_true")
    ap.add_argument("--details", action="store_true")
    ap.add_argument("--baseline")
    ap.add_argument("--write-baseline")
    ap.add_argument("--exceptions")
    ap.add_argument("--strict", action="store_true")
    ap.add_argument("--required-stage", action="append", default=[], metavar="ERA:STAGE")
    ap.add_argument("--kit-band", default="95,110")
    ap.add_argument("--lmb-band", default="40,68")
    ap.add_argument("--sweep-rail-rates", default="0.75,0.85,0.95")
    ap.add_argument("--sweep-ult-scales", default="0.50,0.60,0.70,0.80,1.00")
    ap.add_argument("--max-candidates", type=int, default=60)
    return ap


def main():
    args = configure_parser().parse_args()
    try:
        configure_paths(args)
        run(args)
    except (ValueError, OSError, KeyError, IndexError) as error:
        print(f"error: {error}", file=sys.stderr)
        raise SystemExit(2) from error


def run(args):
    if args.write_baseline and args.mode != "explore":
        raise ValueError("--write-baseline is only allowed in explore mode")
    if args.sweep and args.write_baseline:
        raise ValueError("--write-baseline cannot be combined with --sweep")
    if args.sweep:
        run_sweep(args)
        return
    if not math.isfinite(args.rail_hit_rate) or not 0.0 <= args.rail_hit_rate <= 1.0:
        raise ValueError("--rail-hit-rate must be finite and in [0,1]")
    if not math.isfinite(args.double_hit_rate) or not 0.0 <= args.double_hit_rate <= 1.0:
        raise ValueError("--double-hit-rate must be finite and in [0,1]")
    if args.ext_debuffs < 0 or not math.isfinite(args.ult_scale) or not math.isfinite(args.octo_scale) or not 0.1 <= args.ult_scale <= 3.0 or not 0.1 <= args.octo_scale <= 3.0:
        raise ValueError("ext-debuffs must be non-negative and scales finite in [0.1,3]")
    bands = parse_bands(args)
    wb = load_weep_balance()
    apply_scaling(wb, octo_scale=args.octo_scale, ult_scale=args.ult_scale)
    apply_overrides(wb, args.override)
    if args.emit_profile:
        profile, _ = build_sim_profile(wb, args.scenario, args.track, not args.no_sig, args.ext_debuffs, args.rail_hit_rate, args.double_hit_rate)
        print(json.dumps(profile, indent=2, allow_nan=False))
        return
    profiles = {}
    sim_rows = {}
    for track in ("vanilla", "calamity"):
        profiles[track], sim_rows[track] = build_sim_profile(wb, args.scenario, track, not args.no_sig, args.ext_debuffs, args.rail_hit_rate, args.double_hit_rate)
    report = audit_rows(wb, profiles, sim_rows, args.scenario, args.rail_hit_rate, not args.no_sig, args.ext_debuffs, args.double_hit_rate)
    cadence = None
    if wb and "calamity" in wb:
        cadence = compute_ult_cadence_diagnostic(wb, args.track, not args.no_sig, args.rail_hit_rate, args.double_hit_rate)
    if args.write_baseline:
        baseline = validation.make_baseline(report, bands)
        Path(args.write_baseline).write_text(json.dumps(baseline, separators=(",", ":"), allow_nan=False), encoding="utf-8")
    baseline = validation.load_document(args.baseline, "baseline") if args.baseline else None
    exceptions = validation.load_document(args.exceptions, "exceptions") if args.exceptions else None
    selected = []
    for stage in args.required_stage:
        if ":" not in stage:
            raise ValueError(f"invalid --required-stage {stage!r}; expected ERA:STAGE")
        selected.append(tuple(stage.split(":", 1)))
    strict = args.strict or (args.mode == "validate" and baseline is None and not selected)
    result = validation.assess(report["rows"], bands, args.mode, baseline, strict, selected, exceptions)
    report["bands"] = bands
    report["mode"] = args.mode
    report["passed"] = result["passed"] if args.mode == "validate" else None
    report["acceptance"] = "enforced" if args.mode == "validate" else "not_enforced"
    report["rows"] = result["rows"]
    if cadence is not None:
        report["ult_cadence"] = cadence
    compact = {key: value for key, value in report.items() if key != "rows"}
    compact["summary"] = {"stage_count": len(result["rows"]),
                          "in_band": sum(row["status"] == "IN_BAND" for row in result["rows"]),
                          "out_of_band": sum(row["status"] != "IN_BAND" for row in result["rows"])}
    if args.details:
        compact["rows"] = result["rows"]
    if args.json:
        print(json.dumps(compact, separators=(",", ":"), allow_nan=False))
    else:
        acceptance = ('PASS' if result['passed'] else 'FAIL') if args.mode == 'validate' else 'NOT ENFORCED'
        print(f"Mode: {args.mode}; acceptance: {acceptance}; target-ratio bands kit={bands['kit']}%, LMB={bands['lmb']}%")
        print(f"Stages: {compact['summary']['stage_count']}; in-band: {compact['summary']['in_band']}; unresolved/out-of-band: {compact['summary']['out_of_band']}")
        if cadence is not None:
            s0 = cadence["solo_ext0_e2"]
            s8 = cadence["max_ext8_e6"]
            print(
                f"Ult cadence ({cadence['track']}): Solo(ext=0,E2) first={s0['first_ult_s']}s steady={s0['steady_state_ult_s']}s | "
                f"Max(ext=8,E6) first={s8['first_ult_s']}s steady={s8['steady_state_ult_s']}s"
            )
        if args.details:
            for row in result["rows"]:
                print(f"{row['era']}:{row['stage']} kit={row['kit_pct']:.1f}% LMB={row['lmb_pct']:.1f}% {row['status']}")
    if args.mode == "validate" and not result["passed"]:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
