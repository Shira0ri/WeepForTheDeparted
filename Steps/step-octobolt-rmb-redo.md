# Step: Octobolt RMB Visual Redo & Sequential Collection

## Locked Design
- **Phase A (Dash, F31–F38):** Tilted 4-point cross-glint (`StarGlintTech`, no ring) + cel-stepped razor dash needle & 1–2 angular echoes (`RazorBeamTech`) + arrival cel blade crescent (`CrescentArcTech`). Dash lightning removed.
- **Phase B (Clones, F38–F55):** Tight `1.35px` lavender-white rim + high-contrast deep violet core + single frozen razor blade streak (`CloneFrozenCrescentWidth`) + 4-point starburst pop on collection (`TriggerCollectionConsume`).
- **Phase C (Collector, F57–F67):** Sequential clone consumption inside the 2s fuse (`holdTicks` -> `CollectorIntervalTicks = 9` -> `FinaleTensionTicks = 12` -> Cross-Rift & cycle rewards at ~2.0s). Each cut renders an abstract silhouette midpoint smear (`CollectorSmearFrames = 6`), origin pop, taut razor beam, and final tilted 3D oval ring (`uEllipseY = 0.42f`).
- **Phase D (Cross-Rift, F68–F80):** B&W jagged radial impact + 3-tick caster-only edge vignette (`AfterPlayers`); split-depth purple mini Nihility Domain portal behind enemies (`NPCsOverTiles`, skipped if main Domain active) + foreground cel fracture rim, diamond void shards, orb lensing, and thin jagged `RazorBeamTech` anime lightning.

## Invariant -> File / Method
- `PassScope.BeginDirect(GraphicsDevice)` (`Common/Visuals/OctoboltVfxRenderer.cs`) skips `SpriteBatch.End()/Restore()` inside `ChrysosWorldRenderPass` callbacks (`OctoboltPortalRenderSystem.cs`).
- Exact X-tear alignment shared via `EvalJaggedCrossSdf` (`Content/Shaders/OctoboltRift.fx`) between `MiniDomainPortalTech` and `CrossRiftOverlayTech`.
- Zero double-dip cycle rewards: `lastScheduledCycleId` / `lastConsumedCycleId` + `SuppressCycleOnKill` (`NaughtPlayer.Mechanics.Octobolt.cs`, `NaughtClone.cs`); `FlushPendingOctoboltCycle` flushes on Ultimate cast or new dash chain.
- `IsBeingCollected` packs into `flags` bit 64 (`NaughtClone.Net.cs`, `flags > 127` bound check).

## Tricky Guards
- `OctoboltPortalRenderSystem` gates `MiniDomainPortalTech` on `!NihilityDomainSystem.IsDomainActive || DomainIntensity < RiftDomainSkipThreshold`, passing `uDomainBoost = 1` to `CrossRiftOverlayTech` when inside Domain.
- `OctoboltVignetteTimer` is gated on `Owner.whoAmI == Main.myPlayer && !UltCameraLocked` (`NaughtPlayer.Camera.cs`).
