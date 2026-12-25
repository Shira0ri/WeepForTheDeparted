# WeepForTheDeparted — Subsystem Map
*(Repo-relative pointers; braces expand alternatives and wildcards include partials. Numeric tuning belongs to the balance/tuning owners below.)*

| Subsystem | File(s) | Responsibility |
|---|---|---|
| Mod entry | `WeepForTheDepartedMod.cs` | `WeepForTheDepartedMod`; compatibility lifecycle and packet dispatch |
| Balance & config | `Common/{WeepBalance,NaughtBalanceProfile,WeepLightConeTuning,WeepOctoboltTuning,CrimsonKnotVisualTuning,WeepAudioTuning,WeepCompatibility}.cs`, `Common/Configs/*.cs` | Balance, weapon presentation, audio and server config |
| Screen-break mesh tuning | `Common/ScreenBreakMeshTuning.cs` | Shard presentation parameters |
| Progression | `Common/Systems/NihilityProgression.cs` | Unlocks, scaled damage and bonus crit |
| Items | `Content/Items/{Weapons/Naught,Accessories/AlongThePassingShore,Debug/NihilityDebugItem}.cs` | Weapon input dispatch, Signature Light Cone accessory and debug controls |
| Player state | `Common/Players/{NaughtPlayer*,AcheronLightConePlayer,NihilityDebugPlayer,UltCameraSystem}.cs` | State, combat, Light Cone runtime, domain, input and lifecycle |
| Player splits | `Common/Players/NaughtPlayer.{Mechanics.Ultimate,Net.State,Update.Passives,Visuals.Presentation}.cs` | Ultimate activation, state replication, passive updates and presentation |
| Octobolt controller | `Common/Players/OctoboltVolleyController{,.Plan,.Rewards,.Volley}.cs` | Player-owned volley state, planning, rewards and execution; replaces player Octobolt mechanics partials |
| Knot/debuff state | `Common/GlobalNPCs/CrimsonKnotGlobalNPC*.cs` | `CrimsonKnotGlobalNpc`; debuff attribution, targeting and knot presentation |
| Knot/debuff splits | `Common/GlobalNPCs/CrimsonKnotGlobalNPC.{Charms.Crucible,Debuffs.Queries,Targeting,Visuals.Knots}.cs`, `Common/GlobalNPCs/KnotVisual{Mode,Policy}.cs` | Crucible spread, query helpers, root targeting and presented-ult knot presentation |
| Debuff systems | `Common/Systems/{CrimsonKnotSystem*,AttributedNpcDebuffSystem*,Debuff*}.cs` | Knot passes, attributed debuff hook adapters and pure `DebuffRewardPolicy` decision seam |
| Buff mirrors | `Content/Buffs/*.cs` | Player mirrors and NPC debuff definitions; NihilityDomainDebuff registers shared DR shred with defense fallback |
| Time stop | `Common/Systems/NihilityTimeStopSystem.cs`, `Common/GlobalNPCs/NihilityTimeStopNPC.cs`, `Common/GlobalProjectiles/NihilityTimeStopProjectile.cs` | `NihilityTimeStopNpc` and projectile freeze adapters |
| Fleeting Step | `Common/GlobalProjectiles/FleetingStep{Projectile,System*}.cs` | Projectile state and `FleetingStepSystem.Net.cs` replication |
| Networking | `Common/Networking/{Weep*,CritFeedbackSystem,DismemberNet,UltimateNet}.cs` | Authority, feedback and replication |
| Caster/domain splits | `Common/Networking/{CasterProjectile*,DomainNet*}.cs` | `CasterProjectile.Damage.cs` owns typed damage; `DomainNet.Update.cs` owns domain updates |
| Finale domain eligibility | `Common/DomainEligibilityParams.cs`, `Common/Players/NaughtPlayer.DomainEligibility.cs` | Attack-owned domain eligibility for the sheathing snap and descendants |
| Cue router | `Common/Networking/WeepCueRouter*.cs`, `Common/{WeepSound,WeepAudioTuning}.cs` | Routed feedback, authored sound parameters and sound definitions |
| World render hub | `Common/Visuals/{WeepWorldRenderHub,WeepProjectileBucketClassifier,CrimsonKnotDrawAdapter}.cs` | Pass registration/cleanup, pure bucket classification and knot draw adapter |
| Render scopes | `Common/Visuals/{WeepRenderScope,WeepPrimitiveScope,WeepSpriteBatchScope,Weep2DPrimitives}.cs` | Primitive/SpriteBatch state scopes, quads, lines and circles |
| Screen-break finisher | `Common/Visuals/ScreenBreak{Envelope,FinisherSystem*}.cs`, `Common/Visuals/WeepWorldRenderHub.cs` | Shared phase envelope, capture composition, Shard presentation and render lifecycle |
| Domain/starfield | `Common/Visuals/{NihilityDomain*,BlackHoleSky,DomainStarSystem*}.cs` | Lifecycle (`ChrysosPostProcessSystem` AfterVanillaFilters pass) and scenery; `DomainStarSystem.Lensing.cs` owns halo-local star geometry |
| Domain atmosphere and wakes | `Common/Visuals/DomainAtmosphereSystem.cs`, `Common/Visuals/DomainWaterWakeSystem.cs`, `Content/Shaders/DomainWaterWake.fx` | Client-local atmosphere particles and water wake field |
| Domain bloom | `Common/Visuals/NihilityDomainBloom.cs` | Domain-masked bloom composition |
| Player/Naught water | [NaughtWaterReflectionSystem.cs](Common/Visuals/NaughtWaterReflectionSystem.cs) | Local-only capture, world-space waterline and rippled composition |
| Afterimages/sheath | `Common/Visuals/{NihilityAfterimage*,NaughtSheathLayer}.cs` | Player trails and sheath layer |
| Slash rendering | `Common/Visuals/{NaughtSlashArcRenderer*,NaughtSlashRenderSystem}.cs` | Arc geometry, pass routing and `NaughtSlashArcRenderer.Presets.cs` profiles |
| Domain attack visuals | `Common/Visuals/NaughtDomainAttackVisuals.cs`, `Common/NaughtDomainAttackTuning.cs` | Stage palette snapshots; full/partial-domain blade sprites; `OctoboltCrossRift.DomainVisuals.cs` brief finish |
| Octobolt rendering | `Common/Visuals/{OctoboltPortalRenderSystem,OctoboltVfxRenderer*}.cs` | Portal passes, rift geometry and `OctoboltVfxRenderer.Slash.cs` drawing |
| Ultimate render tuning | `Common/Visuals/UltRenderTuning.cs` | Ultimate ribbon and seam presentation |
| Ultimate rendering | `Common/Visuals/{Ult*3D,UltPlayerPose,Ult3DProjection,Ult3DRenderHandle*}.cs` | Shared geometry types, projection and weapon/environment/ribbon rendering |
| Ultimate render splits | `Common/Visuals/Ult3DRenderHandle.{Sheath,SeamsAndGleams}.cs` | Sheath/hilt layers and seam/gleam geometry |
| Rainblade flower | `Common/Visuals/RainbladeFlowerSystem*.cs`, `Common/RainbladeFlowerTuning.cs` | Target-following five-petal cleave bloom, after-dust drawing and lingering core |
| Dismember | `Common/Visuals/Dismember/{NihilityDismember*,Sever*}.cs` | Actor geometry, bounded capture and module-owned session reset |
| Dismember splits | `Common/Visuals/Dismember/NihilityDismember{.Targets,DrawHook}.cs` | Target filtering and standalone draw-hook lifecycle |
| Combo/dash/clone | `Content/Projectiles/Naught{HeldSwing*,Slash*,Dash*,Clone*,CycleSlash*,ExWave}.cs` | Odachi beats, Flash Step, clones and collector |
| Clone splits | `Content/Projectiles/NaughtClone.{AI,Expiry,PoseVisuals,UpgradeVisuals}.cs` | AI phases, expiry rules, pose trails and upgrade feedback |
| Combo splits | `Content/Projectiles/Naught*` | Swing events/sure-hit, rail hitbox geometry, local debug overlay, clone and collector splits |
| Cross-Rift | `Content/Projectiles/OctoboltCrossRift*.cs` | Rift lifecycle, shard spawning, rendering and replication |
| Cross-Rift splits | `Content/Projectiles/OctoboltCrossRift.{Ambient,Combat,Lightning,ShardMotion}.cs` | Ambient effects, hits, lightning and shard integration |
| Ultimate choreography | `Content/Projectiles/{SlashedDreamUltimate*,UltimateChoreographyDriver,Ultimate*Output,UltimateReplicaTiming}.cs` | Authority, admission/unsheath/replica seams, state machine, poses and finale |
| Ultimate phase splits | `Content/Projectiles/SlashedDreamUltimate.{Rainblade1Phases,Rainblade2Phases,Rainblade3Phases,StygianResurgePhases}.cs` | Extracted rainblade and resurge phase orchestration |
| Ultimate support splits | `Content/Projectiles/SlashedDreamUltimate.{Camera,RainbladeHits,Resurge,Siphon,Stance}.cs` | Camera, shared hit processing, resurge combat, siphon and stance |
| Charm projectiles | `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/CrimsonKnotTransferBeam.cs` | Charm attacks (`Charms/VoidFissure.Targets.cs` isolates target collection); `CrimsonKnotTransferBeam.cs` is a static client-beam VFX helper |
| Shaders | `Content/Shaders/{ShaderLoader.cs,*.fx}` | Shader bindings and effect sources |
| Particles | `Content/Visuals/Particles/{WeepParticle*,*PRT}.cs` | `WeepParticle` replaces `IWeepSpawnSync`; spawn/cache plumbing and `*Prt` types (filenames retain `PRT`) |
| HUD/ledger | `Common/UI/{AcheronChrysosRegistration,AcheronUltOrb*,AcheronLedgerBuilder*,AcheronCharmsCatalog*,AcheronCharmsTab*}.cs` | Non-Heir registration, custom ultimate orb, descriptors and inscriptions |
| Catalog/layout splits | `Common/UI/{AcheronCharmsCatalog.Descriptions,AcheronCharmsTab.Layout}.cs` | Charm descriptions and tab layout |
| Ledger draw splits | `Common/UI/AcheronCharmsTab.Draw.{Inspector,Sockets}.cs`, `Common/UI/NihilityLedger/NihilityLedgerTheme.cs` | Inspector/socket drawing and theme |
| Managed regressions | `Tests/{*.cs,WeepForTheDeparted.HeadlessTests.csproj}`, `Tests/Runner/*` | Source-linked production methods; no game or GPU host |
| Build tooling | `.editorconfig`, `Directory.Build.{props,targets}`, `dotnet-tools.json`, `WeepForTheDeparted.csproj`, `build.txt` | Analyzer policy, formatter manifest, build configuration and hygiene hook |

## Intended Invariants
- `Common/UI/AcheronChrysosRegistration.cs`: `RegisterCharacter(..., isChrysosHeir: false)` excludes Acheron from Cyrene.
- `Common/Players/NaughtPlayer*.cs`: passive combat, Domain and Ultimate honor `IsNaughtActive`; direct weapon actions require `IsNaughtHeld`.
- Removed `Common/Players/NaughtPlayer.Mechanics.Octobolt{,Plan,Volley}.cs`: use `Common/Players/OctoboltVolleyController*.cs`.
- Removed `Common/Visuals/CrimsonKnotRenderHandle.cs`: use `Common/Visuals/WeepWorldRenderHub.cs`; other renderers retain effect-specific drawing.
- `NaughtPlayer.Net.Input.cs`: modal admission neutralizes held intent and rearms only after physical release; the server never queries client UI.
- `NihilityDismemberRender.cs`: unsupported target passes defer capture unchanged; screen pixels are restored after the final binding, before NPC failures propagate.
