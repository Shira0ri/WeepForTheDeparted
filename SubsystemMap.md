# WeepForTheDeparted — Subsystem Map
*(Pointer map only; repo-relative paths. All balance & progression constants live in `Common/WeepBalance.cs`.)*

| Subsystem | File(s) | Key Entrypoints / Notes |
|---|---|---|
| Mod Entry & Balance | `WeepForTheDeparted.cs`, `Common/WeepBalance.cs`, `Common/WeepCompatibility.cs`, `Common/Configs/WeepConfig.cs` | `WeepBalance` Vanilla/Calamity profiles & stage tables, `ApplyProportionalDrBypass`, `WeepConfig` |
| Progression Bridge | `Common/Systems/NihilityProgression.cs` | `AcheronHeirKey`, Charm/Eidolon unlocks, `GetScaledBaseDamage`, `GetScaledBonusCrit` |
| Weapon & Debug Items | `Content/Items/Weapons/Naught.cs`, `Content/Items/Debug/NihilityDebugItem.cs` | True Melee item, `ChrysosLedgerSystem.ApplyScaledBaseDamage`, LMB/RMB dispatch |
| Player State & Combat | `Common/Players/NaughtPlayer*.cs`, `Common/Players/NihilityDebugPlayer.cs` | `IsNaughtHeld` / `IsNaughtActive` stow equivalence, `StrikeNPC`, Charm procs, loadout sync |
| Crimson Knots & Debuffs | `Common/GlobalNPCs/CrimsonKnotGlobalNPC*.cs`, `Common/Systems/CrimsonKnotSystem.cs`, `Common/Systems/AttributedNpcDebuffSystem.cs` | Knot pools, `GetAbyssGripVulnerability`, Withered River DR bypass, debuff attribution |
| Buff Mirrors & Debuffs | `Content/Buffs/*.cs` | `ChrysosBuffMirrorHelper`-backed player buffs, NPC debuff definitions |
| Combo, Dash & Clones | `Content/Projectiles/NaughtHeldSwing*.cs`, `NaughtSlashVisual.cs`, `NaughtDash*.cs`, `NaughtClone*.cs`, `NaughtCycleSlash*.cs`, `NaughtExWave.cs` | Odachi beats, Flash Step, clone cycles, EX waves |
| Ultimate Choreography | `Content/Projectiles/SlashedDreamUltimate*.cs`, `Common/Visuals/Ult3DRenderHandle*.cs` | Rainblades & Stygian Resurge, `ChrysosUltLockHelper`, `ChrysosWorldRenderSystem` slash pass |
| Charm Projectiles | `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/CrimsonKnotTransferBeam.cs`, `Common/GlobalProjectiles/FleetingStepProjectile*.cs` | Blood Lotus, Bladesong Needles, Mirage Weft, Thunder Core, Void Fissure, Fleeting Step |
| Domain, Freeze & Dismember | `Common/Visuals/NihilityDomain*.cs`, `BlackHoleSky.cs`, `CrimsonKnotRenderHandle.cs`, `Dismember/NihilityDismember*.cs`, `Common/Systems/WorldFreezeSystem.cs` | `ChrysosWorldRenderSystem` passes, SP freeze hooks, dismemberment |
| Shaders & Particles | `Content/Shaders/ShaderLoader.cs`, `Content/Shaders/*.fx`, `Content/Visuals/Particles/WeepParticles.cs`, `Content/Visuals/Particles/*PRT.cs` | `ChrysosParticleSystem` particles (`WeepParticles.Spawn`), HLSL screen/sprite shaders |
| Networking | `Common/Networking/WeepNet.cs`, `DomainNet*.cs`, `UltimateNet.cs`, `DismemberNet.cs`, `CasterProjectile.cs`, `CritFeedbackSystem.cs`, `WeepProjectile.cs` | Authoritative MP packets, caster ownership, domain/ult/dismember replication |
| Chrysos HUD & Ledger UI | `Common/UI/AcheronChrysosRegistration.cs`, `AcheronLedgerBuilder.cs`, `AcheronCharmsCatalog.cs`, `AcheronCharmsTab*.cs`, `NihilityLedger/NihilityLedgerTheme.cs` | Non-Heir registration, HUD & Ledger descriptors, Inscriptions tab |

## Intended Invariants
- **Non-Heir Registration (`Common/UI/AcheronChrysosRegistration.cs`):** Calls `RegisterCharacter(..., isChrysosHeir: false)` in `SetStaticDefaults` so `HeirRegistrySystem` indexes `Naught` while excluding Acheron from Cyrene.
- **Indefinite Stow (`Common/Players/NaughtPlayer*.cs`):** Passive debuff Dream, Still Water, E2, Domain (`C`), and Ult (`V`) honor `IsNaughtActive`; direct LMB/RMB weapon actions remain gated on `IsNaughtHeld`.
