# Step — Clean-Room Onikiri-Style Sword Trail & Blade Coupling

## Locked Design
- Clean-room `NaughtSlashArc.fx/.fxc` polar crescent shader (`vs_3_0`/`ps_3_0`) with luminous Nihility violet/magenta/crimson glow, white-hot outer razor line, subtle calligraphic ink wash, dry-brush breaks, and 4-lane split-bristle comet-tail fade; Ult/Cycle/ExWave remain on existing shaders.
- `NaughtHeldSwing` owns its 4-beat `ActiveSlash` list directly using `WeepBalance.Active.ComboBaseReachPx`, `speedMult`, 3D elliptical per-beat shapes, and gather -> burst -> freeze-and-erode timing.
- `NaughtBlade` hilt UV pins to `Owner.GetFrontHandPosition(...)` (plus back arm support in `NaughtPlayer.Visuals`), deriving blade rotation/Z-depth from `NaughtSlashArcRenderer.StaticPointAt`/`DepthAt`, split across `BeforePlayers` and `AfterPlayers` with dense angular burst smears.
- Unified arc-band hitbox (24px GrazePad), lingering world-space fade handoff on release / 6-frame Flash Step cancel, and subtle hit-recoil pulse (no `Owner.fullRotation` lean).

## Invariants
- **Arc & Blade Geometry Sync ->** [NaughtSlashArcRenderer.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Visuals/NaughtSlashArcRenderer.cs) (`BuildBeatDef`, `StaticPointAt`, `SampleBand`, `DepthAt`) + [NaughtHeldSwing.Visuals.cs](file:///g:/GitRepos/WeepForTheDeparted/Content/Projectiles/NaughtHeldSwing.Visuals.cs) (`BladePathRotation`, `UpdateBladePose`)
- **2-Layer Depth-Split Passes ->** [NaughtSlashRenderSystem.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Visuals/NaughtSlashRenderSystem.cs) (`DrawFarPass` before players, `DrawNearSlashPass` + `DrawNearBladePass` after players, `AddLingering`)
- **Clean-Room Shader & Loader ->** [NaughtSlashArc.fx](file:///g:/GitRepos/WeepForTheDeparted/Content/Shaders/NaughtSlashArc.fx) + [ShaderLoader.cs](file:///g:/GitRepos/WeepForTheDeparted/Content/Shaders/ShaderLoader.cs) (`NaughtSlashArcShader`)
- **4-Beat Ownership & Hitbox ->** [NaughtHeldSwing.cs](file:///g:/GitRepos/WeepForTheDeparted/Content/Projectiles/NaughtHeldSwing.cs) + [NaughtHeldSwing.Combat.cs](file:///g:/GitRepos/WeepForTheDeparted/Content/Projectiles/NaughtHeldSwing.Combat.cs) (`ActiveSlashes`, `IsSlashHittingTarget`, `WriteState`/`ReadState`)
- **Supporting Arm & Clone Mirrors ->** [NaughtPlayer.Visuals.cs](file:///g:/GitRepos/WeepForTheDeparted/Common/Players/NaughtPlayer.Visuals.cs) (`TryGetArmPose`) + [NaughtSlashVisual.cs](file:///g:/GitRepos/WeepForTheDeparted/Content/Projectiles/NaughtSlashVisual.cs) (`DrawArc`)

## Key Guards
- `Flip` in `NaughtSlashArcRenderer` uses `+facing` for Beats 0/1/3 and `-facing` for Beat 2 (no double-multiplication with `lockedDirection`).
- `uFarAxis` flips Y with `Flip` when `DepthSign != 0` and `HalfX >= HalfY` (`new Vector2(0f, -d.DepthSign * flipSign)`) so far/near Z-split stays consistent across left/right facing.
