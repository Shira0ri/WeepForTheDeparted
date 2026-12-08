# Step — Clean-Room Replacement (ChrysosLib & WeepForTheDeparted)

## Locked Design
- **ChrysosLib Textures & Shaders:** Procedurally regenerated periodic `NoiseSoft01.png` and clamp-safe `SlashBrush01.png`; rewrote `ChrysosFlow.fx` and `ChrysosSlash.fx` clean-room (100% branchless `ps_3_0`, preserving exact `ChrysosShaderBindings` uniforms and `ChrysosVertex2D` layout).
- **WeepForTheDeparted Shaders & Audio:** Deleted `OniWorldGrade`, `OniFinaleBlade`, `OniFinaleWound`, `OniCrimsonSlash`, `OniKamuiFlow`, `OniDismember`, and `OniSyncCrossSlash`; migrated `NaughtDashTrail` (`ChrysosTrailRenderer.DrawFlow`) and `NaughtCycleSlash`/`NaughtExWave`/`Ult3DRenderHandle.Ribbons` (`ChrysosShaderLoader.SlashShader`); replaced `OniDismember` with `NihilityDismember.fx`, renamed `OniSyncCrossSlash` -> `SyncCrossSlash.fx`, made `NaughtSlashArc.fx` branchless, scrubbed CWR-inspiration headers, and synthesized 44.1 kHz clean-room `.ogg` audio for `KatanaA/B/Sprint/Swing`.
- **Clean-Room C# Subsystems:** Rewrote `NihilityDismember*.cs`, `NihilityAfterimageRenderer.cs` (replacing `PlayerCloneRenderer.cs`), `NaughtSlashArcRenderer*.cs`, `NaughtHeldSwing.{Visuals,Render}.cs`, `NihilityTimeStop{System,NPC,Projectile}` (replacing `WorldFreeze*`), and `CrimsonPetalPRT.cs`.

## Invariants
- **Shared Trail Contracts ->** [ChrysosFlow.fx](file:///g:/GitRepos/ChrysosLib/Assets/Shaders/ChrysosFlow.fx) + [ChrysosSlash.fx](file:///g:/GitRepos/ChrysosLib/Assets/Shaders/ChrysosSlash.fx) (preserved `ChrysosShaderBindings` uniforms; `uv.y = 0.5` spine on `Line` mode for Ult 3D ribbons)
- **Dismemberment ->** [NihilityDismember.fx](file:///g:/GitRepos/WeepForTheDeparted/Content/Shaders/NihilityDismember.fx) + [NihilityDismemberNPC.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Visuals/Dismember/NihilityDismemberNPC.cs) (`uMatrix`/`uCutGeom`/`uCutStyle`/`uSnapshotTex`, zero `.ToArray()` per-frame GC)
- **Afterimages & Time Stop ->** [NihilityAfterimageRenderer.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Visuals/NihilityAfterimageRenderer.cs) (`SyncAppearance`/`RenderClone`/`RenderUltGhost`) + [NihilityTimeStopSystem.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Systems/NihilityTimeStopSystem.cs) (`Enter`/`Exit`/`IsFrozen`, `WeepNet` enum IDs `6`/`12` preserved)
- **Odachi Arc & Blade Sync ->** [NaughtSlashArcRenderer.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Visuals/NaughtSlashArcRenderer.cs) + [NaughtHeldSwing.Visuals.cs](file:///g:/GitRepos/WeepForTheDeparted/Content/Projectiles/NaughtHeldSwing.Visuals.cs)

## Key Guards
- `NaughtDashTrail` passes world-space spine points into `ChrysosTrailRenderer.DrawFlow` (never raw `VertexPositionColorTexture`), letting `ChrysosLib` handle width-corrected ribbon extrusion and `JanitorAfterPrimitives`.
- `Ult3DRenderHandle.Ribbons` and `NaughtCycleSlash`/`NaughtExWave` reset `gd.Textures[1] = null` / `SamplerStates[1] = SamplerState.LinearClamp` via `ChrysosRenderState.JanitorAfterPrimitives` after drawing with `ChrysosShaderLoader.SlashShader`.
