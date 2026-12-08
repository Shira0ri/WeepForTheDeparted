# Step: Kit Rework & Dual-Cooldown Orb HUD

## Locked Design
- **Flash Step (`RMB`):** 3 charges (`0.25s` recast CD, `5.25s` recast window, `18.0s` base CD counting from last charge used; `FleetingStep`/`MirageWeft` `%` CD applies). Swept dash-through True Melee slashes (`0.75x / 1.00x / 1.35x`, normal debuffs, no extra Dream/Knots). Clones persist during recast; `2.0s` after Charge 3 or recast expiry, all active clones vanish and fire `1 / 2 / 4` Cycle Slashes (`+1` E6, `+1/clone` `NamelessDecoy`) + `+1` Dream & `+1` Knot.
- **Nihility Domain (`C`):** `9.0s` open hold after reveal completes (early `C` close allowed; extended for full Ultimate duration including if cast during closing), `18.0s` CD starts when closing finishes. Inflicts `NihilityDomainDebuff` (excluded from Dream/Knot harvest; counts for E1/Abyss Grip/Crucible) and detonates `12%` of accumulated Naught damage inside Domain as `TrueDamageHelper` True Damage on full close.
- **Ultimate (`V`) Partial Domain:** Castable anywhere at `9/9` Slashed Dream; outside Full Domain, unfolds a circular half-screen (`540px`) radial ripple/sky/terrain-darken mask centered on caster, grants E4 inside the circle, and skips Domain CD, debuff, and Void Echo.
- **Dual-Cooldown Orb HUD (`ChrysosLib`):** Optional `GetSecondaryCooldown` pip renders `RMB` charges/recast/CD on upper-right of orb alongside primary `C` Domain pip and `9s` active ring.
- **Simulation Rebalance:** Vanilla (`14` stages) & Calamity (`22` stages) base damage tables and kit multipliers rebalanced to `~75–82%` LMB / `~108–114%` Full-Kit vs `ClassSetupData`.

## Invariant -> File/Method
- 3-charge state & last-charge `DashCooldown` -> `Common/Players/NaughtPlayer.Mechanics.cs` (`CanCastFlashStep`, `ConsumeDashCharge`, `StartCloneChainFuse`), `NaughtPlayer.Update.cs` (`UpdateCoreCooldowns`)
- Swept dash slash & `AwaitingChainEnd` clone sync -> `Content/Projectiles/NaughtDash.Combat.cs` (`PerformDashThroughSlashes`, `SpawnDashClone`), `NaughtClone.cs` (`AI`)
- `NihilityDomainDebuff` Dream/Withered exclusion -> `Common/Systems/AttributedNpcDebuffSystem.cs` (`ObserveAddBuff`), `CrimsonKnotGlobalNPC.Debuffs.cs` (`NotifyDebuffApplied`)
- Domain Echo accumulation & detonation -> `Common/Players/NaughtPlayer.Domain.cs` (`RecordDomainEchoDamage`, `DetonateDomainEchoAndStartCooldown`)
- Full vs Partial Domain SP/MP state & closing catch -> `Common/Visuals/NihilityDomainSystem.cs` & `.Lifecycle.cs`, `Common/Networking/DomainNet.cs` (`BeginUlt`, `EndUlt`)
- Dual orb pip -> `ChrysosLib/UI/ChrysosHudRegistry.cs`, `ChrysosUltOrbHUD.DrawShader.cs`, `ChrysosUltOrbHUD.DrawWidgets.cs`

## Tricky Lines / Guards
- `SpawnDashClone` runs after `ConsumeDashCharge` and `StartCloneChainFuse(Projectile.whoAmI)` runs right after `SpawnDashClone` when `DashCharges <= 0` so the 3rd clone enters the `2.0s` fuse in lockstep with clones 1–2.
- `RecordDomainEchoDamage` is called in `OnHitNPCWithItem`, `OnHitNPCWithProj`, and `DispatchStrikeOnHit` (`!nativeProjectileHit`) while guarding `!TrueDamageHelper.IsDealingTrueDamage` to prevent double-counting or recursive echo.
- Partial Domain skips `ModifySunLightColor` / `BlackHoleSky.GetCloudAlpha` and forces `DomainIntensity = 0f` until `UltWaveRadius > 1f` to avoid darkening outside the `540px` circle or flashing a center dot before frame `60`.
