# WeepForTheDeparted — Subsystem Map
*(Repo-relative pointers; braces expand alternatives and wildcards include partials. Numeric tuning belongs to the balance/tuning owners below.)*

| Subsystem | File(s) | Responsibility |
|---|---|---|
| Mod entry | `WeepForTheDeparted.cs` | `WeepForTheDepartedMod`; compatibility lifecycle and packet dispatch |
| Balance & config | `Common/{WeepBalance,NaughtBalanceProfile,WeepOctoboltTuning,WeepCompatibility}.cs`, `Common/Configs/WeepConfig.cs` | Gameplay/visual tuning owners, compatibility and server configuration |
| Progression | `Common/Systems/NihilityProgression.cs` | Unlocks, scaled damage and bonus crit |
| Items | `Content/Items/{Weapons/Naught,Debug/NihilityDebugItem}.cs` | Weapon input dispatch and debug controls |
| Player state | `Common/Players/NaughtPlayer*.cs`, `Common/Players/NihilityDebugPlayer.cs` | State, combat, domain, input and lifecycle |
| Player splits | `Common/Players/NaughtPlayer.{Mechanics.Ultimate,Net.State,Update.Passives,Visuals.Presentation}.cs` | Ultimate activation, state replication, passive updates and presentation |
| Octobolt controller | `Common/Players/OctoboltVolleyController{,.Plan,.Rewards,.Volley}.cs` | Player-owned volley state, planning, rewards and execution; replaces player Octobolt mechanics partials |
| Knot/debuff state | `Common/GlobalNPCs/CrimsonKnotGlobalNPC*.cs` | `CrimsonKnotGlobalNpc`; debuff attribution, targeting and knot presentation |
| Knot/debuff splits | `Common/GlobalNPCs/CrimsonKnotGlobalNPC.{Charms.Crucible,Debuffs.Queries,Targeting,Visuals.Knots}.cs` | Crucible spread, query helpers, root targeting and knot drawing |
| Debuff systems | `Common/Systems/{CrimsonKnotSystem*,AttributedNpcDebuffSystem*}.cs` | Knot passes and attributed debuffs; `AttributedNpcDebuffSystem.Hooks.cs` owns hook adapters |
| Buff mirrors | `Content/Buffs/*.cs` | Player mirrors and NPC debuff definitions |
| Time stop | `Common/Systems/NihilityTimeStopSystem.cs`, `Common/GlobalNPCs/NihilityTimeStopNPC.cs`, `Common/GlobalProjectiles/NihilityTimeStopProjectile.cs` | `NihilityTimeStopNpc` and projectile freeze adapters |
| Fleeting Step | `Common/GlobalProjectiles/FleetingStep{Projectile,System*}.cs` | Projectile state and `FleetingStepSystem.Net.cs` replication |
| Networking | `Common/Networking/{WeepNet,WeepProjectile,CritFeedbackSystem,DismemberNet,UltimateNet}.cs` | Authority, feedback and replication |
| Caster/domain splits | `Common/Networking/{CasterProjectile*,DomainNet*}.cs` | `CasterProjectile.Damage.cs` owns typed damage; `DomainNet.Update.cs` owns domain updates |
| Cue router | `Common/Networking/WeepCueRouter.cs`, `Common/WeepSound.cs` | Shared cue emission/playback and sound definitions |
| World render hub | `Common/Visuals/WeepWorldRenderHub.cs` | Pass registration/cleanup, projectile buckets and knot drawing; replaces CrimsonKnotRenderHandle |
| Render scopes | `Common/Visuals/WeepRenderScope.cs`, `Common/Visuals/Weep2DPrimitives.cs` | Primitive/SpriteBatch state scopes, quads, lines and circles |
| Domain/starfield | `Common/Visuals/{NihilityDomain*,BlackHoleSky,DomainStarSystem*}.cs` | Domain lifecycle, resonance and `DomainStarSystem.Render.cs` drawing |
| Afterimages/sheath | `Common/Visuals/{NihilityAfterimage*,NaughtSheathLayer}.cs` | Player trails and sheath layer |
| Slash rendering | `Common/Visuals/{NaughtSlashArcRenderer*,NaughtSlashRenderSystem}.cs` | Arc geometry, pass routing and `NaughtSlashArcRenderer.Presets.cs` profiles |
| Octobolt rendering | `Common/Visuals/{OctoboltPortalRenderSystem,OctoboltVfxRenderer*}.cs` | Portal passes, rift geometry and `OctoboltVfxRenderer.Slash.cs` drawing |
| Ultimate rendering | `Common/Visuals/{Ult3DProjection,Ult3DTypes,Ult3DRenderHandle*}.cs` | Shared geometry types, projection and weapon/environment/ribbon rendering |
| Ultimate render splits | `Common/Visuals/Ult3DRenderHandle.{Sheath,SeamsAndGleams}.cs` | Sheath/hilt layers and seam/gleam geometry |
| Dismember | `Common/Visuals/Dismember/NihilityDismember*.cs` | `NihilityDismemberNpc`; geometry, render cache and lifecycle |
| Dismember splits | `Common/Visuals/Dismember/NihilityDismember{.Targets,DrawHook}.cs` | Target filtering and standalone draw-hook lifecycle |
| Combo/dash/clone | `Content/Projectiles/Naught{HeldSwing*,Slash*,Dash*,Clone*,CycleSlash*,ExWave}.cs` | Odachi beats, Flash Step, clones and collector |
| Clone splits | `Content/Projectiles/NaughtClone.{AI,Expiry,PoseVisuals,UpgradeVisuals}.cs` | AI phases, expiry rules, pose trails and upgrade feedback |
| Combo splits | `Content/Projectiles/{NaughtDash.Clones,NaughtHeldSwing.Events,NaughtCycleSlash.CollectorVisuals}.cs` | Clone placement, swing events and collector feedback |
| Cross-Rift | `Content/Projectiles/OctoboltCrossRift*.cs` | Rift lifecycle, shard spawning, rendering and replication |
| Cross-Rift splits | `Content/Projectiles/OctoboltCrossRift.{Ambient,Combat,Lightning,ShardMotion}.cs` | Ambient effects, hits, lightning and shard integration |
| Ultimate choreography | `Content/Projectiles/SlashedDreamUltimate*.cs` | Authority, state machine, poses, hit transport and finale |
| Ultimate phase splits | `Content/Projectiles/SlashedDreamUltimate.{Rainblade1Phases,Rainblade2Phases,Rainblade3Phases,StygianResurgePhases}.cs` | Extracted rainblade and resurge phase orchestration |
| Ultimate support splits | `Content/Projectiles/SlashedDreamUltimate.{Camera,RainbladeHits,Resurge,Siphon,Stance}.cs` | Camera, shared hit processing, resurge combat, siphon and stance |
| Charm projectiles | `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/CrimsonKnotTransferBeam.cs` | Charm attacks; `Charms/VoidFissure.Targets.cs` isolates target collection |
| Shaders | `Content/Shaders/{ShaderLoader.cs,*.fx}` | Shader bindings and effect sources |
| Particles | `Content/Visuals/Particles/{WeepParticles,*PRT}.cs` | `WeepParticle` replaces `IWeepSpawnSync`; spawn/cache plumbing and `*Prt` types (filenames retain `PRT`) |
| HUD/ledger | `Common/UI/{AcheronChrysosRegistration,AcheronLedgerBuilder*,AcheronCharmsCatalog*,AcheronCharmsTab*}.cs` | Non-Heir registration, descriptors and inscriptions |
| Catalog/layout splits | `Common/UI/{AcheronCharmsCatalog.Descriptions,AcheronCharmsTab.Layout}.cs` | Charm descriptions and tab layout |
| Ledger draw splits | `Common/UI/AcheronCharmsTab.Draw.{Inspector,Sockets}.cs`, `Common/UI/NihilityLedger/NihilityLedgerTheme.cs` | Inspector/socket drawing and theme |
| Build tooling | `.editorconfig`, `Directory.Build.{props,targets}`, `dotnet-tools.json`, `WeepForTheDeparted.csproj`, `build.txt` | Analyzer policy, formatter manifest, build configuration and hygiene hook |

## Intended Invariants
- `Common/UI/AcheronChrysosRegistration.cs`: `RegisterCharacter(..., isChrysosHeir: false)` excludes Acheron from Cyrene.
- `Common/Players/NaughtPlayer*.cs`: passive combat, Domain and Ultimate honor `IsNaughtActive`; direct weapon actions require `IsNaughtHeld`.
- Removed `Common/Players/NaughtPlayer.Mechanics.Octobolt{,Plan,Volley}.cs`: use `Common/Players/OctoboltVolleyController*.cs`.
- Removed `Common/Visuals/CrimsonKnotRenderHandle.cs`: use `Common/Visuals/WeepWorldRenderHub.cs`; other renderers retain effect-specific drawing.
