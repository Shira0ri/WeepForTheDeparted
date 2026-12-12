# Step: Crimson Domain Shred

## Locked Design
- Full Domain keeps its reveal, nine-second hold, early close, Ultimate extension and eighteen-second cooldown after closing.
- Remove accumulated-damage storage, closing Void Echo damage and automatic aura debuff application.
- Caster-owned direct Naught sword, dash, clone and Ultimate hits inside the full field apply Crimson Nihility; no DoT self-refresh or Marionette propagation.
- One shared NPC debuff; all attackers benefit; multiple casters refresh without stacking strength.
- Base duration is three seconds, refreshed on hit and allowed to linger after closing; Withered River retains its initial boss-duration extension.
- Positive breakable Calamity DR receives ten-percent proportional shred; zero-DR/Vanilla targets receive twenty-percent defense shred; never both.
- Invulnerable, immortal and unbreakable-DR targets retain their protections; fallback participates in the existing shared defense-shred cap.
- Applications and duration-increasing refreshes use ordinary debuff attribution and Dream/Knot rewards: self nine-second and allied eighteen-second per-type cooldown pools.
- Full and partial domains use the existing red blade sprite; partial domain does not apply shred; existing attack-palette snapshots stay unchanged.
- No new per-enemy collection or network packet; NPC buff timers and existing replication own state.
- Full-kit calibration is a separate pass using ClassSetupData exports; no balance simulation or baseline refresh belongs to this step.

## Invariant -> File/Method
- Authoritative post-hit application -> [NaughtPlayer.Domain.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/Players/NaughtPlayer.Domain.cs), `TryApplyDomainShred`.
- Native/custom hit coverage -> [NaughtPlayer.Combat.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/Players/NaughtPlayer.Combat.cs), [NaughtPlayer.Combat.Strike.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/Players/NaughtPlayer.Combat.Strike.cs).
- Dynamic shared registration -> [NihilityDomainDebuff.cs](file:///G:/GitRepos/WeepForTheDeparted/Content/Buffs/NihilityDomainDebuff.cs), `SetStaticDefaults`.
- Shared DR/fallback and bypass composition -> [ChrysosCombatModifierSystem.TargetShred.cs](file:///G:/GitRepos/ChrysosLib/Core/ChrysosCombatModifierSystem.TargetShred.cs).
- Values -> [WeepBalance.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/WeepBalance.cs), [NaughtBalanceProfile.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/NaughtBalanceProfile.cs).
- Normal reward/sync routing -> [AttributedNpcDebuffSystem.Hooks.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/Systems/AttributedNpcDebuffSystem.Hooks.cs), `CommitTrustedDebuff`.
- Blade-only selection -> [NaughtDomainAttackVisuals.cs](file:///G:/GitRepos/WeepForTheDeparted/Common/Visuals/NaughtDomainAttackVisuals.cs), `BladeTexturePath`; projectile-local sprite caching avoids repeated asset requests and a separate texture static.

## Tricky Guards
- `DispatchStrikeOnHit` applies shred only for non-native strikes; native projectiles already reach the ModPlayer callback.
- Target shred compensates incoming-hit damage without mutating Calamity DR; player bypass uses the reduced DR to avoid multiplying both against the original value.

## Verification
- Managed fixtures exercise shred arithmetic, shared fallback/cap/expiry, protected flags, blade field selection and existing reward cooldown pools.
- Both managed suites pass; full-kit simulation and ClassSetupData refresh remain deferred.
- User-run integration remains required for loaded Calamity DR binding, actual native/custom hit dispatch, network transport and blade appearance.
