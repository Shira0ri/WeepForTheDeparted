# WeepForTheDeparted — Tuning Knobs Pointer
*(Repo-relative pointers; braces expand alternatives and wildcards include partials. Consumers below locate behavior, not duplicate tuning values.)*

## Tuning owners
- **Balance/progression:** `Common/{WeepBalance,NaughtBalanceProfile,WeepLightConeTuning,WeepOctoboltTuning}.cs` own gameplay values; `Common/CrimsonKnotVisualTuning.cs` owns knot presentation timing, dimensions and colors.
- **Sure-hit geometry/debug:** `Common/{Beat3HitTuning,NaughtSureHitDebugTuning}.cs` own rail geometry convention and client overlay presentation.
- **Domain presentation:** [NihilityDomainVisualTuning.cs](../Common/NihilityDomainVisualTuning.cs) owns scenery palette, ring shape, stellar lensing and reflected-water surface, material and illumination parameters.
- **Domain atmosphere and wakes:** `Common/Visuals/DomainAtmosphereTuning.cs`, `Common/Visuals/DomainWaterWakeTuning.cs` own particle and water wake presentation settings.
- **Ultimate presentation:** `Common/Visuals/UltRenderTuning.cs` owns ribbon and seam presentation.
- **Screen-break mesh:** `Common/ScreenBreakMeshTuning.cs` owns shard presentation parameters.
- **Audio:** `Common/WeepAudioTuning.cs` owns authored local cue pitch, volume and escalation; `Common/Networking/WeepCueRouter*.cs` consumes them.
- **Configuration/compatibility:** `Common/Configs/WeepConfig.cs`, `Common/WeepCompatibility.cs`, `Common/Systems/NihilityProgression.cs` select profiles, unlocks and compatibility behavior.
- **Palette/theme:** `Common/UI/NihilityLedger/NihilityLedgerTheme.cs`, `Common/UI/AcheronChrysosRegistration.cs` define ledger/HUD presentation.
- **Shaders:** `Content/Shaders/{ShaderLoader.cs,*.fx}` bind domain, slash, portal, dismember and charm effects; shared slash/flow shaders remain in ChrysosLib.

## Structural consumer map
- **Entry/tooling:** `WeepForTheDepartedMod.cs` declares `WeepForTheDepartedMod`; `.editorconfig`, `Directory.Build.{props,targets}`, `dotnet-tools.json`, `WeepForTheDeparted.csproj`, `build.txt` own analyzer/formatter/build integration.
- **Items/player:** `Content/Items/{Weapons/Naught,Accessories/AlongThePassingShore,Debug/NihilityDebugItem}.cs`, `Common/Players/{NaughtPlayer*,AcheronLightConePlayer,NihilityDebugPlayer}.cs` consume weapon, Light Cone, passive and domain tuning.
- **Player splits:** `Common/Players/NaughtPlayer.{Mechanics.Ultimate,Net.State,Update.Passives,Visuals.Presentation}.cs` isolate ultimate activation, replicated state, passive ticks and presentation.
- **Volley controller:** `Common/Players/OctoboltVolleyController{,.Plan,.Rewards,.Volley}.cs` is owned by `NaughtPlayer` and consumes volley timing, targeting and reward tuning.
- **Knot state:** `Common/GlobalNPCs/CrimsonKnotGlobalNPC*.cs` declares `CrimsonKnotGlobalNpc`; `Common/Systems/CrimsonKnotSystem*.cs` runs knot passes.
- **Knot/debuff splits:** `Common/GlobalNPCs/CrimsonKnotGlobalNPC.{Charms.Crucible,Debuffs.Queries,Targeting,Visuals.Knots}.cs` separates spread, debuff queries, target roots and drawing; `KnotVisual{Mode,Policy}.cs` selects the presented palette without stack thresholds.
- **Attributed debuffs:** `Common/Systems/AttributedNpcDebuffSystem{,.Native,.Hooks}.cs`, `Content/Buffs/*.cs` implement attribution, native hook adapters and buff mirrors.
- **Time stop:** `Common/Systems/NihilityTimeStopSystem.cs`, `Common/GlobalNPCs/NihilityTimeStopNPC.cs`, `Common/GlobalProjectiles/NihilityTimeStopProjectile.cs` adapt freeze rules; the NPC type is `NihilityTimeStopNpc`.
- **Fleeting Step:** `Common/GlobalProjectiles/FleetingStep{Projectile,System*}.cs`; `FleetingStepSystem.Net.cs` carries replicated state.
- **Replication:** `Common/Networking/{Weep*,CritFeedbackSystem,DismemberNet,UltimateNet}.cs` carries authority and feedback.
- **Caster/domain splits:** `Common/Networking/{CasterProjectile*,DomainNet*}.cs`; `CasterProjectile.Damage.cs` isolates damage and `DomainNet.Update.cs` isolates domain updates.
- **Cue routing:** `Common/Networking/WeepCueRouter*.cs`, `Common/{WeepSound,WeepAudioTuning}.cs` centralize cue playback and sound definitions.
- **World-pass routing:** `Common/Visuals/WeepWorldRenderHub.cs` owns pass registration/cleanup, projectile buckets and knot drawing; no separate CrimsonKnotRenderHandle remains.
- **Render utilities:** `Common/Visuals/{WeepRenderScope,WeepPrimitiveScope,WeepSpriteBatchScope,Weep2DPrimitives}.cs` provide state scopes, quads and basic shapes, not gameplay tuning.
- **Domain/starfield:** `Common/Visuals/{NihilityDomain*,BlackHoleSky,DomainStarSystem*}.cs`; `DomainStarSystem.Render.cs` isolates starfield drawing.
- **Player/Naught water:** [NaughtWaterReflectionSystem.cs](../Common/Visuals/NaughtWaterReflectionSystem.cs) owns selective capture, surface tracking and water composition.
- **Trails/sheath:** `Common/Visuals/{NihilityAfterimage*,NaughtSheathLayer}.cs` consumes afterimage and sheath presentation parameters.
- **Slash profiles:** `Common/Visuals/{NaughtSlashArcRenderer*,NaughtSlashRenderSystem}.cs`; `NaughtSlashArcRenderer.Presets.cs` locates arc profile construction.
- **Domain attacks:** `Common/NaughtDomainAttackTuning.cs` owns crimson palette and brief finale tuning; `Common/Visuals/NaughtDomainAttackVisuals.cs` samples owner fields and selects domain blade sprites separately from attack palettes. Projectile payloads retain stage choices; purple domain reaction removed.
- **Octobolt visuals:** `Common/Visuals/{OctoboltPortalRenderSystem,OctoboltVfxRenderer*}.cs`; `OctoboltVfxRenderer.Slash.cs` owns slash geometry.
- **Ultimate geometry:** `Common/Visuals/{Ult*3D,UltPlayerPose,Ult3DProjection,Ult3DRenderHandle*}.cs` locates projection, geometry types and rendering consumers.
- **Ultimate render splits:** `Common/Visuals/Ult3DRenderHandle.{Sheath,SeamsAndGleams}.cs` isolates sheath/hilt layers and seam/gleam geometry.
- **Dismember:** `Common/Visuals/Dismember/{NihilityDismember*,Sever*}.cs` consumes dismember geometry/render settings; `NihilityDismemberNPC.cs` declares `NihilityDismemberNpc`.
- **Dismember splits:** `Common/Visuals/Dismember/NihilityDismember{.Targets,DrawHook}.cs` isolates target queries and draw-hook lifecycle.
- **Combo/dash/clone:** `Content/Projectiles/Naught{HeldSwing*,Slash*,Dash*,Clone*,CycleSlash*,ExWave}.cs` consumes swing, dash, clone and collector parameters.
- **Clone splits:** `Content/Projectiles/NaughtClone.{AI,Expiry,PoseVisuals,UpgradeVisuals}.cs` isolates phases, expiry and visual feedback.
- **Combo splits:** `Content/Projectiles/{NaughtDash.Clones,NaughtHeldSwing.Events,NaughtCycleSlash.Initialization,NaughtCycleSlash.CollectorVisuals}.cs` isolates clone placement, event dispatch, collector setup and visuals.
- **Cross-Rift:** `Content/Projectiles/OctoboltCrossRift*.cs` consumes rift/shard tuning; `Content/Projectiles/OctoboltCrossRift.{Ambient,Combat,Lightning,ShardMotion}.cs` isolates those responsibilities.
- **Ultimate:** `Content/Projectiles/SlashedDreamUltimate*.cs` consumes choreography, damage, camera and pose tuning.
- **Rainblade flower:** `Common/RainbladeFlowerTuning.cs` owns bloom reveal, breakup, petal-tail, core lifetime and target-scaled geometry.
- **Ultimate phase splits:** `Content/Projectiles/SlashedDreamUltimate.{Rainblade1Phases,Rainblade2Phases,Rainblade3Phases,StygianResurgePhases}.cs` isolates phase orchestration.
- **Ultimate support splits:** `Content/Projectiles/SlashedDreamUltimate.{Camera,RainbladeHits,Resurge,Siphon,Stance}.cs` isolates camera, shared hits, resurge, siphon and stance behavior.
- **Charm projectiles:** `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/CrimsonKnotTransferBeam.cs`; `Content/Projectiles/Charms/VoidFissure.Targets.cs` isolates target collection, and `CrimsonKnotTransferBeam.cs` is a static client-beam VFX helper.
- **Particle plumbing:** `Content/Visuals/Particles/WeepParticle*.cs` owns the particle base, spawn configuration and asset caching.
- **Particles:** `Content/Visuals/Particles/*PRT.cs` locates lifetime/easing consumers; `CrimsonBloomPrt`, `CrimsonPetalPrt`, `DimensionalExplosionPrt` and `VoidSparkPrt` retain `PRT` filenames.
- **Ledger:** `Common/UI/{AcheronLedgerBuilder*,AcheronCharmsCatalog*,AcheronCharmsTab*}.cs` locates descriptors, catalog data and tab behavior.
- **Catalog/layout splits:** `Common/UI/{AcheronCharmsCatalog.Descriptions,AcheronCharmsTab.Layout}.cs` isolates descriptions and layout.
- **Ledger draw splits:** `Common/UI/AcheronCharmsTab.Draw.{Inspector,Sockets}.cs` isolates inspector/socket drawing.

## Retired paths
- `Common/Players/NaughtPlayer.Mechanics.Octobolt{,Plan,Volley}.cs` moved into `Common/Players/OctoboltVolleyController*.cs`; tune the existing balance owners, not copied controller constants.
- `Common/Visuals/CrimsonKnotRenderHandle.cs` was removed; `Common/Visuals/WeepWorldRenderHub.cs` now owns knot drawing and pass registration.
