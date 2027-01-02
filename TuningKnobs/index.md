# WeepForTheDeparted — Tuning Knobs Pointer
*(Repo-relative pointers; braces expand alternatives and wildcards include partials. Consumers below locate behavior, not duplicate tuning values.)*

## Tuning owners
- **Balance/progression:** `Common/{WeepBalance,NaughtBalanceProfile,NaughtAttackSpeed,WeepLightConeTuning,WeepOctoboltTuning,DomainEligibilityParams}.cs` own gameplay values; `Common/CrimsonKnotVisualTuning.cs` owns knot timing, dimensions and colors.
- **Sure-hit geometry/debug:** `Common/NaughtSureHitDebugTuning.cs` owns client overlay presentation; `Content/Projectiles/Beat3HitGeometry.cs` owns precision rail hitbox geometry.
- **Domain, atmosphere & wakes:** `Common/{NihilityDomainVisualTuning,DomainStarTuning,DomainWaveTuning}.cs`, `Common/Tuning/PassingShoreAnomalyTuning.cs` and `Common/Visuals/{DomainAtmosphereTuning,DomainWaterWakeTuning}.cs` own scenery, lensing, waves, outer-ocean anomaly, atmosphere and wake settings.
- **Ultimate, finisher & post-process:** `Common/Visuals/UltRenderTuning.cs`, `Common/Visuals/NaughtSheathTuning.cs`, `Common/Visuals/Dismember/NihilityDismemberTuning.cs`, `Common/{ScreenBreakMeshTuning,ScreenBreakFinisherTuning,WeepDistortionTuning,WeepEntityChainTuning,WeepMistTuning}.cs` own ribbon, seam, sheath, dismember, shard, distortion, chain and mist settings.
- **Audio & config:** `Common/WeepAudioTuning.cs` owns local cue pitch/volume; `Common/Configs/*.cs`, `Common/WeepCompatibility.cs`, `Common/Systems/NihilityProgression.cs` select profiles, unlocks and compatibility.
- **Palette & shaders:** `Common/UI/NihilityLedger/NihilityLedgerTheme.cs`, `Common/UI/{AcheronChrysosRegistration,AcheronUltOrbTuning}.cs` define ledger/orb presentation; `Content/Shaders/ShaderLoader.cs` and `Content/Shaders/*.fx` bind effects.

## Structural consumer map
- **Entry/tooling:** `WeepForTheDepartedMod.cs` declares `WeepForTheDepartedMod`; `.editorconfig`, `Directory.Build.{props,targets}`, `dotnet-tools.json`, `WeepForTheDeparted.csproj`, `build.txt` own analyzer/formatter/build integration.
- **Items/player:** `Content/Items/{Weapons/Naught,Accessories/AlongThePassingShore,Debug/NihilityDebugItem}.cs`, `Common/Players/{NaughtPlayer*,AcheronLightConePlayer,NihilityDebugPlayer,PassingShoreAnomaly*,UltCameraSystem}.cs`, `Common/Systems/PassingShoreAnomaly*.cs`, `Common/Visuals/Anomaly/*.cs` consume weapon, Light Cone, passive, anomaly acquisition, camera and domain tuning.
- **Player & volley splits:** `Common/Players/NaughtPlayer.{Mechanics.Ultimate,Net.State,Update.Passives,Visuals.Presentation}.cs` isolate ultimate, state, passives and visuals; `Common/Players/OctoboltVolleyController{,.Plan,.Rewards,.Volley}.cs` owns volley execution.
- **Knot & debuff state:** `Common/GlobalNPCs/CrimsonKnotGlobalNPC*.cs`, `Common/GlobalNPCs/KnotVisual{Mode,Policy}.cs`, `Common/Systems/{CrimsonKnotSystem*,AttributedNpcDebuffSystem*,Debuff*}.cs`, `Content/Buffs/*.cs` implement attribution, policies, buff mirrors and knot drawing.
- **Time stop & snapshots:** `Common/Systems/{NihilityTimeStopSystem,TimeStopSnapshot,WeepSnapshotSystem}.cs`, `Common/GlobalNPCs/NihilityTimeStopNPC.cs`, `Common/GlobalProjectiles/NihilityTimeStopProjectile.cs` adapt freeze rules and snapshots.
- **Fleeting Step:** `Common/GlobalProjectiles/FleetingStep{Projectile,System*}.cs`; `Common/GlobalProjectiles/FleetingStepSystem.Net.cs` carries replicated state.
- **Replication & cues:** `Common/Networking/{Weep*,DismemberNet,UltimateNet,CasterProjectile*,DomainNet*,WeepCueRouter*}.cs`, `Common/{WeepSound,WeepAudioTuning}.cs` own packets, authority, domain updates and cue playback.
- **World-pass & render utilities:** `Common/Visuals/{WeepWorldRenderHub,WeepProjectileBucketClassifier,CrimsonKnotDrawAdapter,WeepRenderScope*,WeepPrimitiveScope,WeepSpriteBatchScope,Weep2DPrimitives,WeepBlendStates}.cs` own pass routing, blend presets, state scopes and basic shapes.
- **Post-process & mist:** `Common/Visuals/{WeepDualFieldDistortionSystem,WeepEntityChainSystem,WeepVolumetricMist}.cs` consume distortion, entity chain and mist tuning.
- **Domain/starfield:** `Common/Visuals/{NihilityDomain*,BlackHoleSky,DomainStarSystem*,DomainAtmosphereSystem*,DomainWaterWakeSystem}.cs`; `Common/Visuals/DomainStarSystem.Render.cs` isolates starfield drawing.
- **Player/Naught water:** `Common/Visuals/{NaughtWaterReflectionSystem*,NaughtDustReflection}.cs`, `Content/Visuals/Particles/NaughtParticleReflection.cs` own selective capture, surface tracking, dust/particle reflections and water composition.
- **Trails/sheath & slash:** `Common/Visuals/{NihilityAfterimage*,NaughtSheathLayer,NaughtSheathTuning,NaughtSlashArcRenderer*,NaughtSlashArcDef,NaughtSlashBandSample,NaughtSlashRenderSystem}.cs` consume afterimage, sheath and arc profile parameters.
- **Domain attacks:** `Common/NaughtDomainAttackTuning.cs`, `Common/Visuals/NaughtDomainAttackVisuals.cs` own crimson palette, owner field sampling and domain blade sprites; projectile payloads retain stage choices.
- **Octobolt visuals:** `Common/Visuals/{OctoboltPortalRenderSystem,OctoboltVfxRenderer*}.cs`, `Common/OctoboltClonePosePreset.cs`; `Common/Visuals/OctoboltVfxRenderer.Slash.cs` owns slash geometry.
- **Ultimate geometry & render splits:** `Common/Visuals/{Ult*3D,UltPlayerPose,Ult3DProjection,Ult3DRenderHandle*,UltWaterImpulse}.cs` locate projection, impulses, sheath/hilt layers and seam/gleam rendering.
- **Screen-break runtime:** `Common/Visuals/ScreenBreak{Envelope,FinisherSystem*,TexturePack}.cs` consumes finisher phase envelope, capture and shard presentation tuning.
- **Dismember:** `Common/Visuals/Dismember/{NihilityDismember*,Sever*}.cs` consumes dismember geometry/render settings, target queries and draw-hook lifecycle.
- **Combo/dash/clone:** `Content/Projectiles/Naught{HeldSwing*,Slash*,Dash*,Clone*,CycleSlash*,ExWave*}.cs` consumes swing, dash, clone, collector and EX wave parameters.
- **Cross-Rift:** `Content/Projectiles/OctoboltCrossRift*.cs` consumes rift/shard tuning across `Ambient`, `Combat`, `Lightning` and `ShardMotion` splits.
- **Ultimate & Rainblade flower:** `Content/Projectiles/{SlashedDreamUltimate*,UltimateChoreographyDriver,Ultimate*Output,UltimateReplicaTiming}.cs`, `Common/RainbladeFlowerTuning.cs`, `Common/Visuals/RainbladeFlowerSystem*.cs` consume choreography, phase/support splits and cleave bloom geometry.
- **Charm projectiles:** `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/CrimsonKnotTransferBeam.cs`; `Content/Projectiles/Charms/VoidFissure.Targets.cs` isolates target collection, and `CrimsonKnotTransferBeam` is a static client-beam VFX helper.
- **Particles:** `Content/Visuals/Particles/{WeepParticle*,*PRT}.cs` owns particle base, spawn configuration, asset caching and lifetime/easing consumers (`*Prt` types retain `PRT` filenames).
- **Ledger:** `Common/UI/{AcheronLedgerBuilder*,AcheronCharmsCatalog*,AcheronCharmsTab*,AcheronCharmDef,AcheronUltOrbRenderer*}.cs` locates descriptors, catalog data, orb rendering, layout and inspector/socket drawing.

## Retired paths
- `Common/Players/NaughtPlayer.Mechanics.Octobolt{,Plan,Volley}.cs` moved into `Common/Players/OctoboltVolleyController*.cs`; tune the existing balance owners, not copied controller constants.
- `Common/Visuals/CrimsonKnotRenderHandle.cs` was removed; `Common/Visuals/WeepWorldRenderHub.cs` now owns knot drawing and pass registration.
