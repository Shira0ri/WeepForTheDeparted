<!-- AUTO-GENERATED from arch_rules.json by ArchGuard --gen-map. Do not hand-edit. -->

# WeepForTheDeparted — Subsystem Map

| Zone | Kind | Cycle Policy | Subsystems |
|---|---|---|---|
| Entry & Routing Primitives | `sealed` | `zero` | 3 |
| Balance, Tuning & Config | `tuning` | `zero` | 3 |
| Progression | `sealed` | `zero` | 1 |
| Leaf State Controllers | `sealed` | `zero` | 5 |
| Time Control | `sealed` | `zero` | 1 |
| Visuals & Rendering | `sealed` | `zero` | 23 |
| Shaders | `sealed` | `zero` | 1 |
| Particles | `sealed` | `zero` | 1 |
| UI & Ledger | `sealed` | `zero` | 1 |
| Combat & Kit Peers | `combat-peer` | `exactMembers` | 14 |

## Entry & Routing Primitives

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Mod Entry | `entry` | `WeepForTheDepartedMod.cs` | Mod lifecycle, compatibility init and packet dispatch |
| Routing Primitives | `entry` | `Common/Networking/{WeepProjectileKinds,WeepModRuntime,WeepRoutingTypes,WeepNpcRef,WeepProjectileRef,WeepCueTarget,WeepCueId}.cs` | Runtime handle, NPC generation table and entity/cue leaf primitives |
| Cue Router | `entry` | `Common/Networking/WeepCueRouter*.cs` | Routed feedback dispatch, PresentationCue framing, dedup and delivery |

## Balance, Tuning & Config

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Balance & Config | `tuning` | `Common/Tuning/{WeepBalance,NaughtBalanceProfile,NaughtAttackSpeed,WeepLightConeTuning,WeepCompatibility,WeepTextFormatting}.cs`, `Common/Configs/*.cs` | Balance profiles, attack speed, compatibility, text formatting and configs |
| Presentation Tuning | `tuning` | `Common/Tuning/{CrimsonKnotVisualTuning,RainbladeFlowerTuning,ScreenBreakFinisherTuning,ScreenBreakMeshTuning,WeepOctoboltTuning,WeepSound,WeepPresentationTuning}.cs` | Audio, palette, pose, VFX and post-process tuning |
| Domain Tuning | `tuning` | `Common/Tuning/NihilityDomainTuning.cs` | Domain palette, starfield lensing, wave, attack visual and eligibility parameters |

## Progression

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Progression | `progression` | `Common/Systems/NihilityProgression.cs` | Unlocks, scaled damage and bonus crit |

## Leaf State Controllers

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Leaf State Controllers | `leaf-controllers` | `Common/Players/{NaughtDashState,NaughtCharmRuntime,NaughtInputState,NaughtNetSyncState}.cs`, `Content/Projectiles/Ultimate/UltimateTimeline*.cs` | Pure leaf dash, charm, input, net-sync and ultimate timeline controllers |
| Player Leaf Helpers | `leaf-controllers` | `Common/Players/{UltCameraController,NaughtClientSync,NaughtCombatMath,NaughtDebuffTracker,ThunderCoreBarrageController}.cs` | Pure leaf camera, client-sync, combat-math, debuff-tracker and barrage helpers |
| Ultimate Camera & Strike Planners | `leaf-controllers` | `Content/Projectiles/Ultimate/Ultimate{CameraDirector,StrikePlanner}.cs` | Pure leaf ultimate camera director and strike/damage/cue planners |
| Swing Geometry & Sure-Hit Evaluators | `leaf-controllers` | `Content/Projectiles/Combo/{Beat3HitGeometry,NaughtSureHitEvaluator}.cs` | Pure leaf precision-rail geometry and sure-hit target/debug evaluators |
| Passing Shore Anomaly Planners | `leaf-controllers` | `Common/Tuning/PassingShoreAnomalyTuning.cs`, `Common/Systems/PassingShoreAnomaly{Placement,Timeline}.cs` | Pure leaf outer-ocean anomaly tuning, waterline placement, rite timeline, eligibility, lease and ownership scan |

## Time Control

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Time Stop & Fleeting | `time-control` | `Common/Systems/{NihilityTimeStop*,TimeStopSnapshot}.cs`, `Common/GlobalNPCs/NihilityTimeStopNPC.cs`, `Common/GlobalProjectiles/{NihilityTimeStopProjectile,FleetingStepState,FleetingStepProjectile}.cs` | Time-stop state, adapters and Fleeting leaf |

## Visuals & Rendering

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Visual Contracts & Buckets | `visuals` | `Common/Visuals/Contracts/*.cs`, `Common/Visuals/Core/{WeepVisualFrameBuckets,NaughtRenderableContracts}.cs` | Pure leaf renderable interfaces, host callback seam and frame buckets |
| Crimson Knot & Wither Renderers | `visuals` | `Common/Visuals/Knot/CrimsonKnot{Indicator,Sprite}Renderer.cs` | Pure visual renderers for Withered River body shaders, NPC charm indicators and knot sprites |
| Ultimate Choreography & VFX | `visuals` | `Common/Visuals/Ultimate/Ultimate*.cs` | Pure ultimate 3D choreography state, pose evaluators and VFX presentation |
| Swing, Clone & Cross-Rift Presentation | `visuals` | `Common/Visuals/Slash/{NaughtClone*,NaughtHeldSwing*,NaughtSureHitDebugRenderer}.cs`, `Common/Visuals/Octobolt/{OctoboltCrossRift*,OctoboltCycleSlashVisuals}.cs` | Presenters, pose renderers, geometry and VFX for swing, clone and cross-rift |
| Render Scopes & Primitives | `visuals` | `Common/Visuals/Core/{WeepRenderScope*,WeepPrimitiveScope,WeepSpriteBatchScope,Weep2DPrimitives}.cs` | Primitive, SpriteBatch and reflection scopes, quads, lines and circles |
| Domain Presentation | `visuals` | `Common/Visuals/Domain/DomainPresentation*.cs` | Pure leaf domain live/hold snapshot seam, mask/waterline and shader params |
| Passing Shore Anomaly Visuals | `visuals` | `Common/Visuals/Anomaly/*.cs` | Pure leaf anomaly snapshot seam, floating horizon renderer, rain needles and map marker |
| Ultimate 3D Data | `visuals` | `Common/Visuals/Ult3D/{Ult3DScene,Ult3DProjection,Ult3DTypes,UltCoord3D,UltSlashRibbon3D,UltRenderTuning}.cs` | Pure per-cast Ult3DScene seam, 3D geometry, projection and tuning |
| Slash Geometry | `visuals` | `Common/Visuals/Slash/{NaughtSlashArcTypes,NaughtSlashArcGeometry*}.cs` | Server-safe deterministic slash arc geometry and beat presets |
| Afterimages & Sheath | `visuals` | `Common/Visuals/Slash/{NihilityAfterimage*,NaughtSheathLayer,NaughtSheathTuning}.cs` | Player trails, sheath layer and sheath offsets/palette tuning |
| Ultimate 3D Presentation | `visuals` | `Common/Visuals/Ult3D/{Ult3DRender*,Ult3D*Pass}.cs` | Weapon, environment, ribbon, sheath and seam 2.5D rendering |
| Slash Rendering | `visuals` | `Common/Visuals/Slash/{NaughtSlashArcRenderer,NaughtSlashRenderSystem}.cs` | GPU arc renderer consuming swing/mirror renderable seams |
| Octobolt Rendering | `visuals` | `Common/Visuals/Octobolt/{OctoboltPortalRenderSystem,OctoboltVfxRenderer*,OctoboltRenderableContracts}.cs` | Portal passes, rift/cycle-slash buckets and VFX geometry |
| Rainblade Flower | `visuals` | `Common/Visuals/Rainblade/*.cs` | Target-following five-petal cleave bloom and lingering core |
| Domain Atmosphere | `visuals` | `Common/Visuals/Domain/DomainAtmosphere*.cs` | Client-local atmosphere particles and rain impacts |
| Domain Water | `visuals` | `Common/Visuals/Water/*.cs` | Reflection capture/composite, wakes, waterline, tuning and ult ripples |
| Ultimate Music | `visuals` | `Common/Visuals/Ultimate/UltMusicSystem.cs` | Client-singleton ultimate music lifecycle |
| Volumetric Mist | `visuals` | `Common/Visuals/Core/WeepVolumetricMist.cs` | Shared volumetric mist renderer over leaf emitter contracts |
| Domain, Starfield & Bloom | `visuals` | `Common/Visuals/Domain/{NihilityDomain*,BlackHoleSky,DomainStarSystem*,NaughtDomainAttackVisuals}.cs` | Domain scenery, starfield lensing, bloom and stage attack snapshots |
| Dismember | `visuals` | `Common/Visuals/Dismember/*.cs` | Actor geometry, target filtering, draw hook, tuning and capture |
| Screen-Break Finisher | `visuals` | `Common/Visuals/ScreenBreak/*.cs` | Phase envelope, capture composition, shard presentation and overlay push |
| Distortion & Entity Chains | `visuals` | `Common/Visuals/Core/{WeepDualFieldDistortionSystem,WeepEntityChainSystem}.cs` | Dual-field distortion masks and entity shader chains |
| World Render Hub | `visuals` | `Common/Visuals/Core/{WeepWorldRenderHub,WeepProjectileBucketClassifier,CrimsonKnotDrawAdapter}.cs` | Pass registration/cleanup, visual lifecycle root, bucket scan and knot draw |

## Shaders

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Shaders & HLSL | `shaders` | `Content/Shaders/ShaderLoader.cs`, `Content/Shaders/*.fx`, `Content/Shaders/Include/*.fxh` | Shader bindings, effect sources and shared Weep HLSL headers |

## Particles

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Particles | `particles` | `Content/Visuals/Particles/*.cs` | WeepParticle spawn/cache plumbing, reflection tracking and *PRT types |

## UI & Ledger

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| HUD, Ledger & Charms UI | `ui` | `Common/UI/*.cs`, `Common/UI/NihilityLedger/*.cs` | Non-Heir registration, HUD queries, orb, ledger, charms and theme |

## Combat & Kit Peers

| Subsystem | Zone | Files | Responsibility |
|---|---|---|---|
| Passing Shore Anomaly Acquisition | `combat-peer` | `Common/Systems/PassingShoreAnomaly{Authority,System}.cs`, `Common/Players/PassingShoreAnomaly*.cs` | Single-per-world outer-ocean singularity lock, rite execution, MP sync, lighting tint and map marker |
| Items | `combat-peer` | `Content/Items/{Weapons/Naught,Accessories/AlongThePassingShore,Debug/NihilityDebugItem}.cs` | Weapon input dispatch, Signature Light Cone accessory and debug controls |
| Player State & Combat | `combat-peer` | `Common/Players/{NaughtPlayer*,NaughtArmPoseHook,NaughtStrikeExecutor,NaughtDebuffApplier,AcheronLightConePlayer,NihilityDebugPlayer,UltCameraSystem}.cs` | NaughtPlayer combat/domain/net/input, Light Cone runtime, debug and camera |
| Octobolt Controller | `combat-peer` | `Common/Players/OctoboltVolleyController*.cs` | Player-owned volley state, planning, rewards and execution |
| Knot & Debuff NPC State | `combat-peer` | `Common/GlobalNPCs/CrimsonKnot*.cs` | CrimsonKnotGlobalNpc attribution, targeting, charm engine/fx and knot presentation |
| Debuff & Knot Systems | `combat-peer` | `Common/Systems/{CrimsonKnotSystem*,AttributedNpcDebuffSystem*,Debuff*,LegacyBladeCompatBridge}.cs` | Knot passes, attributed debuff adapters, reward policy and ally bridge |
| Buff Mirrors & Debuffs | `combat-peer` | `Content/Buffs/*.cs` | Player mirrors and NPC debuff definitions including NihilityDomainDebuff |
| Fleeting Step System | `combat-peer` | `Common/GlobalProjectiles/FleetingStepSystem*.cs` | Fleeting Step freeze orchestration and multiplayer state replication |
| Networking & Authority | `combat-peer` | `Common/Networking/{WeepNet,WeepNetPacket,WeepNetworkSystem,WeepProjectile,IWeepCasterProjectile,CasterProjectile*,DomainNet*,DismemberNet,UltimateNet}.cs` | Authority, packets, projectile refs, typed damage and replication |
| World Snapshots | `combat-peer` | `Common/Systems/WeepSnapshotSystem.cs` | Diagnostic snapshot capture across player, knot, domain and time-stop |
| Combo, Dash & Clones | `combat-peer` | `Content/Projectiles/Combo/Naught{Clone*,CycleSlash*,Dash*,ExWave*,HeldSwing*,SlashVisual*}.cs` | Odachi beats, sure-hit, dash, clones, collector and EX wave |
| Octobolt Cross-Rift | `combat-peer` | `Content/Projectiles/Octobolt/OctoboltCrossRift*.cs` | Rift lifecycle, shard spawning, ambient effects, combat and lightning |
| Ultimate Choreography | `combat-peer` | `Content/Projectiles/Ultimate/SlashedDreamUltimate*.cs`, `Content/Projectiles/Ultimate/Ultimate{RainbladeExecutor,FinaleExecutor,CuePresenter,NetCodec}.cs` | Authority, replica seams, rainblade/resurge phases, camera, siphon and finale |
| Charm & Beam Projectiles | `combat-peer` | `Content/Projectiles/Charms/*.cs`, `Content/Projectiles/Shared/CrimsonKnotTransferBeam.cs` | Charm projectiles and client Crimson Knot transfer beam VFX |

## ModSystem Roster

Declared concrete `ModSystem` subclasses: 17 (`exact`).

## Architectural Invariants

- Visuals, Shaders, Particles, UI, Tuning, Entry/Routing, Progression, Leaf Controllers, and Time Control form a 0-cycle DAG (both Tier 1 IL and Tier 2 Roslyn).
- Combat-peer zone locks exactMembers to 25 compiled-IL types, 20 logical types (physical net_cue excluded), and 10 logical subsystems.
- Common/UI is a strict presentation leaf; shared formatting and palette live in WeepTextFormatting and WeepPalette.
- Content/Shaders, Common/Visuals, WeepVisualFrameBuckets, DomainPresentation, Ult3DScene, NaughtSlashArcGeometry, WeepCompatibility, and NaughtBalanceProfile remain leaves.
- WeepVisualHost is the sole visual consumer of IWeepDomainVisualHost; DomainNet never touches Projectiles or GlobalNPCs; WeepNetworkSystem never touches Projectiles.
- UltimateTimeline, NaughtDashState, and NaughtCharmRuntime remain pure leaf controllers.
- ModContent.GetInstance<WeepForTheDepartedMod>() is banned outside WeepForTheDepartedMod; callers use WeepModRuntime.
- All 17 concrete ModSystem subclasses are locked in arch_rules.json (New-System Gate).
