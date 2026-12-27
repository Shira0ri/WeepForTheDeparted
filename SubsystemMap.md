# WeepForTheDeparted — Subsystem Map
*(Repo-relative pointers; braces expand alternatives and wildcards include partials. Numeric tuning belongs to the balance/tuning owners below.)*

| Subsystem | File(s) | Responsibility |
|---|---|---|
| Mod entry | `WeepForTheDepartedMod.cs` | `WeepForTheDepartedMod`; compatibility lifecycle and packet dispatch |
| Balance & config | `Common/{WeepBalance,NaughtBalanceProfile,NaughtAttackSpeed,WeepLightConeTuning,WeepCompatibility}.cs`, `Common/Configs/*.cs` | Balance, attack speed, compatibility and config |
| Presentation tuning | `Common/{WeepOctoboltTuning,CrimsonKnotVisualTuning,WeepAudioTuning,ScreenBreakFinisherTuning,ScreenBreakMeshTuning}.cs` | Octobolt, knot, audio and screen-break tuning |
| Domain tuning | `Common/{NihilityDomainVisualTuning,DomainStarTuning,DomainWaveTuning}.cs` | Domain palette, starfield lensing and wave timing parameters |
| Sure-hit geometry & debug | `Content/Projectiles/Beat3HitGeometry.cs`, `Common/NaughtSureHitDebugTuning.cs` | Precision rail hitbox geometry and local debug overlay tuning |
| Post-process & mist | `Common/Visuals/{WeepDualFieldDistortionSystem,WeepEntityChainSystem,WeepVolumetricMist}.cs` | Distortion masks, entity render chains and volumetric mist |
| Post-process tuning | `Common/{WeepDistortionTuning,WeepEntityChainTuning,WeepMistTuning}.cs` | Distortion, entity chain and mist parameters |
| Progression | `Common/Systems/NihilityProgression.cs` | Unlocks, scaled damage and bonus crit |
| Items | `Content/Items/{Weapons/Naught,Accessories/AlongThePassingShore,Debug/NihilityDebugItem}.cs` | Weapon input dispatch, Signature Light Cone accessory and debug controls |
| Player state | `Common/Players/{NaughtPlayer*,AcheronLightConePlayer,NihilityDebugPlayer,UltCameraSystem}.cs` | State, combat, Light Cone runtime, domain, input and lifecycle |
| Player splits | `Common/Players/NaughtPlayer.{Mechanics.Ultimate,Net.State,Update.Passives,Visuals.Presentation}.cs` | Ultimate activation, state replication, passive updates and presentation |
| Octobolt controller | `Common/Players/OctoboltVolleyController{,.Plan,.Rewards,.Volley}.cs` | Player-owned volley state, planning, rewards and execution; replaces player Octobolt mechanics partials |
| Knot/debuff state | `Common/GlobalNPCs/CrimsonKnotGlobalNPC*.cs` | `CrimsonKnotGlobalNpc`; debuff attribution, targeting and knot presentation |
| Knot/debuff splits | `Common/GlobalNPCs/CrimsonKnotGlobalNPC.{Charms.Crucible,Debuffs.Queries,Targeting,Visuals.Knots}.cs`, `Common/GlobalNPCs/KnotVisual{Mode,Policy}.cs` | Crucible spread, query helpers, root targeting and presented-ult knot presentation |
| Debuff systems | `Common/Systems/{CrimsonKnotSystem*,AttributedNpcDebuffSystem*,Debuff*,LegacyBladeCompatBridge}.cs` | Knot passes, attributed debuff hook adapters, pure `DebuffRewardPolicy`, and `ChrysosAllySynergy` bridge |
| Buff mirrors | `Content/Buffs/*.cs` | Player mirrors and NPC debuff definitions; NihilityDomainDebuff registers shared DR shred with defense fallback |
| Time stop & snapshots | `Common/Systems/{NihilityTimeStopSystem,TimeStopSnapshot,WeepSnapshotSystem}.cs` | Time-stop state and world snapshots |
| Time stop adapters | `Common/GlobalNPCs/NihilityTimeStopNPC.cs`, `Common/GlobalProjectiles/NihilityTimeStopProjectile.cs` | `NihilityTimeStopNpc` and projectile freeze adapters |
| Fleeting Step | `Common/GlobalProjectiles/FleetingStep{Projectile,System*}.cs` | Projectile state and `Common/GlobalProjectiles/FleetingStepSystem.Net.cs` replication |
| Networking | `Common/Networking/{Weep*,DismemberNet,UltimateNet}.cs` | Authority, feedback and replication |
| Caster/domain splits | `Common/Networking/{CasterProjectile*,DomainNet*}.cs` | `Common/Networking/CasterProjectile.Damage.cs` owns typed damage; `Common/Networking/DomainNet.Update.cs` owns domain updates |
| Finale domain eligibility | `Common/DomainEligibilityParams.cs`, `Common/Players/NaughtPlayer.DomainEligibility.cs` | Attack-owned domain eligibility for the sheathing snap and descendants |
| Cue router & ult audio | `Common/Networking/WeepCueRouter*.cs`, `Common/{WeepSound,WeepAudioTuning}.cs`, `Common/Visuals/UltMusicSystem.cs` | Routed feedback, authored sound parameters, sound definitions and client-singleton ultimate music lifecycle |
| World render hub | `Common/Visuals/{WeepWorldRenderHub,WeepProjectileBucketClassifier,CrimsonKnotDrawAdapter}.cs` | Pass registration/cleanup, client visual lifecycle hub, bucket classification and knot draw adapter |
| Render scopes | `Common/Visuals/{WeepRenderScope*,WeepPrimitiveScope,WeepSpriteBatchScope,Weep2DPrimitives}.cs` | Primitive/SpriteBatch/reflection scopes, quads, lines and circles |
| Screen-break finisher | `Common/Visuals/ScreenBreak{Envelope,FinisherSystem*,TexturePack}.cs` | Phase envelope, capture composition, texture pack, shard presentation and break-overlay push |
| Domain/starfield | `Common/Visuals/{NihilityDomain*,DomainPresentation*,BlackHoleSky,DomainStarSystem*}.cs` | Lifecycle, unified `DomainPresentationFrame` seam, scenery and halo-local star lensing |
| Domain atmosphere | `Common/Visuals/{DomainAtmosphereSystem*,DomainAtmosphereTuning,DomainWaterWakeTuning}.cs` | Client-local atmosphere particles, rain impacts and wake tuning |
| Domain bloom | `Common/Visuals/NihilityDomainBloom.cs` | Domain-masked bloom composition |
| Domain water | `Common/Visuals/Water/*.cs`, `Content/Visuals/Particles/NaughtParticleReflection.cs`, `Content/Shaders/DomainWaterWake.fx` | Unified reflection capture/composite, wakes, waterline, dust/particle mirrors and ult ripples |
| Afterimages/sheath | `Common/Visuals/{NihilityAfterimage*,NaughtSheathLayer,NaughtSheathTuning}.cs` | Player trails, sheath layer and sheath offsets/palette tuning |
| Slash rendering | `Common/Visuals/{NaughtSlash*,INaught*Renderable}.cs` | Pure server-safe arc geometry/presets, GPU arc renderer and inverted renderable pass routing |
| Domain attack visuals | `Common/Visuals/NaughtDomainAttackVisuals.cs`, `Common/NaughtDomainAttackTuning.cs` | Stage palette snapshots; full/partial-domain blade sprites; `Content/Projectiles/OctoboltCrossRift.DomainVisuals.cs` brief finish |
| Octobolt rendering | `Common/Visuals/{OctoboltPortalRenderSystem,OctoboltVfxRenderer*}.cs`, `Common/OctoboltClonePosePreset.cs` | Portal passes, rift geometry, clone pose presets and `Common/Visuals/OctoboltVfxRenderer.{Slash,Lightning}.cs` drawing |
| Ultimate 3D presentation | `Common/Visuals/Ult3D/*.cs` | Per-cast `Ult3DScene` presentation seam, 3D geometry/projection/tuning and weapon/environment/ribbon/sheath/seam rendering |
| Rainblade flower | `Common/Visuals/RainbladeFlowerSystem*.cs`, `Common/RainbladeFlowerTuning.cs` | Target-following five-petal cleave bloom, after-dust drawing and lingering core |
| Dismember | `Common/Visuals/Dismember/{NihilityDismember*,Sever*}.cs` | Actor geometry, tuning, bounded capture and module-owned session reset |
| Dismember splits | `Common/Visuals/Dismember/NihilityDismember{.Targets,DrawHook}.cs` | Target filtering and standalone draw-hook lifecycle |
| Combo/dash/clone | `Content/Projectiles/Naught{HeldSwing*,Slash*,Dash*,Clone*,CycleSlash*,ExWave*}.cs` | Odachi beats, Flash Step, clones, collector and EX wave |
| Clone splits | `Content/Projectiles/NaughtClone.{AI,Expiry,PoseVisuals,UpgradeVisuals}.cs` | AI phases, expiry rules, pose trails and upgrade feedback |
| Combo splits | `Content/Projectiles/Naught*` | Swing events/sure-hit, rail hitbox geometry, local debug overlay, clone and collector splits |
| Cross-Rift | `Content/Projectiles/OctoboltCrossRift*.cs` | Rift lifecycle, shard spawning, rendering and replication |
| Cross-Rift splits | `Content/Projectiles/OctoboltCrossRift.{Ambient,Combat,Lightning,ShardMotion}.cs` | Ambient effects, hits, lightning and shard integration |
| Ultimate choreography | `Content/Projectiles/{SlashedDreamUltimate*,UltimateChoreographyDriver,Ultimate*Output,UltimateReplicaTiming}.cs` | Authority, replica seams, state machine, poses and finale |
| Ultimate phase splits | `Content/Projectiles/SlashedDreamUltimate.{Rainblade1Phases,Rainblade2Phases,Rainblade3Phases,StygianResurgePhases}.cs` | Extracted rainblade and resurge phase orchestration |
| Ultimate support splits | `Content/Projectiles/SlashedDreamUltimate.{Camera,RainbladeHits,Resurge,Siphon,Stance}.cs` | Camera, shared hit processing, resurge combat, siphon and stance |
| Charm projectiles | `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/CrimsonKnotTransferBeam.cs` | Charm projectiles (`VoidFissure` target collection; `CrimsonKnotTransferBeam` client beam VFX) |
| Shaders | `Content/Shaders/ShaderLoader.cs`, `Content/Shaders/*.fx`, `Content/Shaders/Include/*.fxh` | Shader bindings, effect sources, and shared Weep HLSL headers (`WeepDomainBreak.fxh`, `WeepWater.fxh`) |
| Particles | `Content/Visuals/Particles/{WeepParticle*,*PRT}.cs` | `WeepParticle` replaces `IWeepSpawnSync`; spawn/cache plumbing and `*Prt` types (filenames retain `PRT`) |
| HUD/ledger | `Common/UI/{AcheronChrysosRegistration,AcheronUltOrb*,AcheronLedgerBuilder*,AcheronCharmsCatalog*,AcheronCharmsTab*,AcheronCharmDef}.cs` | Non-Heir registration, custom ultimate orb, descriptors and inscriptions |
| Catalog/layout splits | `Common/UI/{AcheronCharmsCatalog.Descriptions,AcheronCharmsTab.Layout}.cs` | Charm descriptions and tab layout |
| Ledger draw splits | `Common/UI/AcheronCharmsTab.Draw.{Inspector,Sockets}.cs`, `Common/UI/NihilityLedger/NihilityLedgerTheme.cs` | Inspector/socket drawing and theme |
| Managed regressions | `Tests/{*.cs,WeepForTheDeparted.HeadlessTests.csproj}`, `Tests/Runner/*` | Source-linked production methods; no game or GPU host |
| Build tooling | `.editorconfig`, `Directory.Build.{props,targets}`, `dotnet-tools.json`, `WeepForTheDeparted.csproj`, `build.txt` | Analyzer policy, formatter manifest, build configuration and hygiene hook |

## Intended Invariants
- `Common/UI/AcheronChrysosRegistration.cs`: `RegisterCharacter(..., isChrysosHeir: false)` excludes Acheron from Cyrene.
- `Common/Players/NaughtPlayer*.cs`: passive combat, Domain and Ultimate honor `IsNaughtActive`; direct weapon actions require `IsNaughtHeld`.
- Removed `Common/Players/NaughtPlayer.Mechanics.Octobolt{,Plan,Volley}.cs`: use `Common/Players/OctoboltVolleyController*.cs`.
- Removed `Common/Visuals/CrimsonKnotRenderHandle.cs` and `Common/Visuals/WeepBlendStates.cs`: use `Common/Visuals/WeepWorldRenderHub.cs` (single client lifecycle root for pure-visual modules) and `ChrysosRenderState.PremultipliedAdditive`.
- `Common/Visuals/DomainPresentation.cs`: single resolved `DomainPresentationFrame` and break-overlay seam; `ScreenBreakFinisherSystem` pushes hold/overlay state one-way so Domain modules never depend on ScreenBreak.
- `Common/Visuals/Ult3D/Ult3DScene.cs`: per-cast 3D Ultimate visual buffer/pose seam; `Ult3DRenderHandle`, `UltWaterImpulse`, and `WeepDualFieldDistortionSystem` never reference `SlashedDreamUltimate`.
- `Common/Visuals/NaughtSlashArcGeometry.cs`: server-safe deterministic slash geometry and beat presets; `NaughtSlashRenderSystem` consumes `INaughtSwingRenderable`/`INaughtMirrorRenderable` without importing `CasterProjectile`.
- `Common/Players/NaughtPlayer.Net.Input.cs`: modal admission neutralizes held intent and rearms only after physical release; the server never queries client UI.
- `Common/Visuals/Dismember/NihilityDismemberRender.cs`: unsupported target passes defer capture unchanged; screen pixels are restored after the final binding, before NPC failures propagate.
