# Naught balance simulator

Run from the repository root. The tool compares current table DPS against ClassSetupData target curves; it does not retune production values.

By default, CSVs are read from `g:\GitRepos\ClassSetupData` and the solver from the sibling `ChrysosLib` checkout. Set `WEEP_CLASS_SETUP_DATA` and `CHRYSOSLIB_DIR` to relocate them, or pass `--data-dir PATH` and `--chrysoslib-dir PATH`; CLI flags take precedence over environment variables. The data directory must contain `target_dps_curve.csv` and `stage_player_stats.csv`; the ChrysosLib directory must contain `tools/solve_heir_balance.py`.

```powershell
python Tools/simulate_naught_balance.py
python Tools/simulate_naught_balance.py --mode validate --strict
python Tools/simulate_naught_balance.py --mode validate --baseline Tools/naught-balance-baseline.json
python Tools/simulate_naught_balance.py --rail-hit-rate 0.75 --scenario basekit --details --json
python Tools/simulate_naught_balance.py --sweep --json
python -m unittest discover -s Tools -p 'test_*.py'
```

`explore` is diagnostic and exits zero for balance outliers; its report labels acceptance `not_enforced` rather than claiming a pass. Stage profiles automatically use Vanilla or Calamity according to the full era key (`--track` selects only the legacy `--emit-profile` output). `validate` without a baseline enforces all stage bands; with a baseline, it fails new/worsened deviations and exposes pre-existing outliers as unresolved. `--strict` applies current bands to every stage; repeat `--required-stage ERA:STAGE` to require selected stages. Baselines are explicit inputs/outputs (`--write-baseline` writes only when asked, in explore mode only); writing is rejected in validation or sweep, never automatic. A baseline records exact stage identities, scenario, rail hit rate, signature/debuff assumptions, target/input paths plus SHA-256 fingerprints, and balance-source fingerprints. Balance-source changes are recorded but do not by themselves make a baseline incomparable. Acceptance bands must match. Baseline deviations are not approved deviations.

Defaults preserve the existing diagnostic target-ratio bands: full-kit DPS / target benchmark = 100–120%; LMB DPS / target benchmark = 50–72%. These benchmark ratios differ from rotation contribution shares (e.g. LMB/Ult share of simulated kit damage). Exceptions JSON uses `{"schema_version":1,"exceptions":[{"era":"vanilla","stage":"...","metric":"kit","max_deviation":3,"reason":"..."}]}`; each exception is narrow, stage/metric-specific, finite and reason-bearing.

The bounded sweep crosses rail rates, ultimate scales, and basekit/charmed scenarios, evaluating both vanilla and calamity tracks per candidate. Rows rank fewer out-of-band stages, then lower worst deviation; a top-ranked candidate is not necessarily in-band or optimized. `--max-candidates` caps work. Existing `--override`, `--no-sig`, `--ext-debuffs`, `--ult-scale`, `--octo-scale`, `--sweep`, and `--emit-profile` remain available.

Automated checks: `python -m unittest discover -s Tools -p 'test_*.py'`, then `python Tools/simulate_naught_balance.py --mode explore --json`, `python Tools/simulate_naught_balance.py --mode validate --strict` (fails with exit code 1 whenever any stage is out of band without `--baseline` / `--exceptions` / `--required-stage`), and a synthetic-regression baseline negative control. For C# changes, run `dotnet build WeepForTheDeparted.csproj -c Debug --nologo -v q`, `dotnet run --project Tests/Runner/HeadlessRunner.csproj -c Debug --nologo`, and `python g:\GitRepos\ChrysosLib\tools\check_hygiene.py --repo .`. C# warnings are errors; `.editorconfig` enables SDK analyzers and props add Meziantou, Sonar and Roslynator. `MA0051` and hygiene `CHRY002` enforce a unified `100`-line method cap. Python has no configured line/method analyzer limit.
