# Workspace Rules & Reference Paths

Inspect companion repos below only when explicitly mentioned or inferred relevant. Edit only the requested repo.

## `WeepForTheDeparted` Docs & Token Discipline

1. **Agent Architecture Docs (`docs/agent/INDEX.md`)**:
   - **Consult first**: Read `docs/agent/INDEX.md` + only the 1 relevant `docs/agent/*.md` topic doc; read `Common/WeepBalance.cs` (`BossTrackerSystem.cs`, `WeepConfig.cs`) for numeric values.
   - **Update after**: Keep `docs/agent/*.md` structurally accurate when files, partials, hooks, packets, or shaders change. **Never duplicate numeric balance values** in `docs/agent/*.md`.
2. **Gameplay & Balance Reference (`docs/WeepForTheDeparted_Gameplay_and_Balance_Reference.md`)**:
   - **Trigger**: Update in the same task if combat math, scaling, crit/DR rules, cooldowns, durations, ICDs, ranges, caps, diminishing returns, charms, eidolons, boss unlocks, Balance Modes, recipes, keybinds, or config defaults change. Skip for pure technical/visual/UI-layout/refactor changes.
   - **Scope & Style**: Update all affected sections, summary tables, and shifted TOC line ranges. Keep prose **strictly gameplay-only** (no C# class/method/field names, file paths, hooks, shaders, or rendering internals; normalize units to seconds, `1 tile = 16 px`, `%` of scaled weapon damage; verify against C#). Report updates in final summary.
3. **Token Discipline**: Use targeted `StartLine`/`EndLine` reads (using TOC line ranges in the gameplay doc) and scoped searches; avoid bulk-reading large files.

## Companion Mod Paths & Triggers

| Path | Scope / Triggers |
| :--- | :--- |
| `G:\GitRepos\WeepForTheDeparted` | `Naught`, Charms, Eidolons, Domain, Freeze, Dismember; shared boss/strike/shader patterns |
| `G:\GitRepos\InnoVault` | `VaultHook`, `NPCOverride`, `RenderHandle`, `UIHandle`, `PRTLoader` |
| `G:\GitRepos\CalamityOverhaul` | CWR `NPCOverride`/Brutal AI, `BottomLeftHudStack`, Calamity compat |
| `G:\GitRepos\Mirror Wakizashi` | Divine Instruments (`MirrorWakizashi`, `BossTrackerSystem`, `SayaPlayer` flash dash) |
| `G:\GitRepos\WeaponOutLite` | Held-item/sheath `PlayerDrawLayer`, `noUseGraphic`, pose overrides |
| `C:\Users\Shiraori\Documents\My Games\Terraria\tModLoader\ModReader\ImprovedCrits` | `CustomCritPlayer` >100% overcrit/`!` text, `StrikeNPC`, `Projectile.CritChance`, `ModifyHitNPCWithItem`/`ModifyHitNPCWithProj`, `OnHitNPC` |
