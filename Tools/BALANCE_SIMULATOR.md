# Naught balance simulator

Run from the repository root. The tool compares current table DPS against ClassSetupData real-fight boss target curves; it does not retune production values automatically.

By default, CSVs are read from `g:\GitRepos\ClassSetupData` (`2 / 4 / 4` offensive accessory slots for Pre-HM / HM / Post-ML) and the solver from the sibling `ChrysosLib` checkout. Set `WEEP_CLASS_SETUP_DATA` and `CHRYSOSLIB_DIR` to relocate them, or pass `--data-dir PATH` and `--chrysoslib-dir PATH`; CLI flags take precedence over environment variables. The data directory must contain `target_dps_curve.csv` and `stage_player_stats.csv`; the ChrysosLib directory must contain `tools/solve_heir_balance.py`.

```powershell
python Tools/simulate_naught_balance.py
python Tools/simulate_naught_balance.py --mode validate --strict
python Tools/simulate_naught_balance.py --mode validate --baseline Tools/naught-balance-baseline.json
python Tools/simulate_naught_balance.py --rail-hit-rate 0.85 --scenario basekit --details --json
python Tools/simulate_naught_balance.py --sweep --json
python -m unittest discover -s Tools -p 'test_*.py'
```

## Real-Fight Uptime, Signature Slot Replacement & Ult Cadence

- **Per-Move Real-Fight Uptimes:** True Melee swings & melee blade-arc double-hit echoes (`20%`), Void-Rending Slash Beat-4 precision rail (`95%` default `--rail-hit-rate`), Domain Horizon Cut (`100%`), Flash Step Dash direct hits (`5%`), Octobolt Volley & Void Rift (`100%`), and Ultimate / A6 Thunder Core / EX Follow-Up (`100%`).
- **Signature Slot Replacement:** When `has_sig=True` (default), *Along the Passing Shore* replaces 1 standard offensive accessory slot from the `2 / 4 / 4` `stage_player_stats.csv` row (subtracting `swap_*` weakest-accessory deltas) and applies full Light Cone stats (`lc_dmg`, `lc_crit`, and debuff-scaled *Mirage Fizzle* Final DMG at `100%` True Melee proximity).
- **Anti-Double-Discounting Target Benchmark:** Simulated real-fight DPS is scored directly against MNL-capped `real_boss_dps = true_melee_100 * 0.60` (equal to `hp / (real_s - invuln_s)` on uncapped stages while preserving Calamity's `mnl_dps` ceiling). The solver aims mid-band at `102%` (`SOLVER_TARGET_MULT = 1.02`, capped at `mnl_dps`).
- **Ult Cadence Diagnostic:** Each explore/validate run reports 600s first-Ult and steady-state Ult intervals for Solo (`ext_debuffs=0`, Signature only, Post-E2 -> `~63–68s` steady-state, `~23–28s` 1st Ult with A2) and Max (`ext_debuffs=8`, 9 total debuffs, E6 Post-ML -> `~35–38s` steady-state). Void Afflictions (Withered River, Crimson Nihility, Shadow Crucible) and EX Follow-Up grant `0` Slashed Dream.

## Validation Semantics & Baselines

`explore` is diagnostic and exits zero for balance outliers; its report labels acceptance `not_enforced` rather than claiming a pass. Stage profiles automatically use Vanilla or Calamity according to the full era key (`--track` selects only the legacy `--emit-profile` output and cadence track). `validate` without a baseline enforces all stage bands; with a baseline, it fails new/worsened deviations and exposes pre-existing monotonic-table outliers as unresolved. `--strict` applies current bands to every stage; repeat `--required-stage ERA:STAGE` to require selected stages. Baselines are explicit inputs/outputs (`--write-baseline` writes only when asked, in explore mode only); writing is rejected in validation or sweep, never automatic. A baseline records exact stage identities, scenario, rail hit rate, signature/debuff assumptions, target/input paths plus SHA-256 fingerprints, and balance-source fingerprints. Balance-source changes are recorded but do not by themselves make a baseline incomparable. Acceptance bands must match. Baseline deviations are not approved deviations.

Defaults use the B10 real-fight target-ratio bands: full-kit real-fight DPS / `real_boss_dps` = **`95.0–110.0%`**; LMB+Rail real-fight DPS / `real_boss_dps` = **`40.0–68.0%`** (primary scenario: `charmed`, `has_sig=True`, `ext_debuffs=1`). These benchmark ratios differ from rotation contribution shares (e.g. LMB/Ult share of simulated kit damage). Exceptions JSON uses `{"schema_version":1,"exceptions":[{"era":"vanilla","stage":"...","metric":"kit","max_deviation":3,"reason":"..."}]}`; each exception is narrow, stage/metric-specific, finite and reason-bearing.

The bounded sweep crosses rail rates, ultimate scales, and basekit/charmed scenarios, evaluating both vanilla and calamity tracks per candidate. Rows rank fewer out-of-band stages, then lower worst deviation; a top-ranked candidate is not necessarily in-band or optimized. `--max-candidates` caps work. Existing `--override`, `--no-sig`, `--ext-debuffs`, `--ult-scale`, `--octo-scale`, `--sweep`, and `--emit-profile` remain available.

Automated checks: `python -m unittest discover -s Tools -p 'test_*.py'`, then `python Tools/simulate_naught_balance.py --mode explore --json`, `python Tools/simulate_naught_balance.py --mode validate --baseline Tools/naught-balance-baseline.json` (and `--mode validate --strict` for full-band audits), plus a synthetic-regression baseline negative control. For C# changes, run `dotnet build WeepForTheDeparted.csproj -c Debug --nologo -v q`, `dotnet run --project Tests/Runner/HeadlessRunner.csproj -c Debug --nologo`, and `python g:\GitRepos\ChrysosLib\tools\check_hygiene.py --repo .`. C# warnings are errors; `.editorconfig` enables SDK analyzers and props add Meziantou, Sonar and Roslynator. `MA0051` and hygiene `CHRY002` enforce a unified `100`-line method cap. Python has no configured line/method analyzer limit.
