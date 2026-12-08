# WeepForTheDeparted — Local Agent Guidance

Before working here, consult `G:\GitRepos\ChrysosLib\AGENTS.md` and `G:\GitRepos\ChrysosLib\PROJECT_CONTEXT.md` for workflow, `CHRY001–CHRY005` hygiene, MP/tML rules, and tool discipline (`cs_outline.py`, `tml_xml.py`).

- **Structure & Constants:** Consult `SubsystemMap.md` and `TuningKnobs/index.md` first; read `Common/WeepBalance.cs` / `Common/NaughtBalanceProfile.cs` (`Common/Configs/WeepConfig.cs`) for numeric values.
- **Gameplay Reference (`docs/WeepForTheDeparted_Gameplay_and_Balance_Reference.md`):** Strictly on-demand (excluded via `.rgignore`). Update in the same task only if combat math, scaling, crit/DR rules, cooldowns, durations, ICDs, ranges, caps, charms, eidolons, boss unlocks, Balance Modes, recipes, keybinds, or config defaults change (skip for pure technical/visual/UI/refactor changes). Keep prose strictly gameplay-only (`s`, `1 tile = 16 px`, `%` of scaled weapon damage; no C# symbols, file paths, or line-number TOC).
- **Extra Ref Paths** *(others live in `ChrysosLib/PROJECT_CONTEXT.md`)*:
  - `G:\GitRepos\Mirror Wakizashi` — Divine Instruments (`MirrorWakizashi`, `SayaPlayer` flash dash)
  - `C:\Users\Shiraori\Documents\My Games\Terraria\tModLoader\ModReader\ImprovedCrits` — `CustomCritPlayer` >100% overcrit/`!` text, `StrikeNPC`, hit hooks
