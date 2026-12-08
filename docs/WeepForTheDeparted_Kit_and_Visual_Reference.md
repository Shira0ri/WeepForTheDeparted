# Weep for the Departed (`Naught`) — Kit & Visual Reference

> **Read-on-demand & edit-on-demand only** (excluded from default searches via `.rgignore`). Do not auto-update on routine tuning or refactors.
> **Live numbers & tables:** `Common/WeepBalance.cs`, `Common/NaughtBalanceProfile.cs`, `Common/Configs/WeepConfig.cs`, and `TuningKnobs/index.md`.

---

## 1. Weapon Identity & Controls
- **`Naught` (True Melee Odachi):** Uses Calamity `TrueMeleeDamageClass` when Calamity is loaded, falling back to `Melee` in Vanilla; stage-scaled base damage and bonus crit come from `ChrysosLedgerSystem`.
- **Indefinite Stow Equivalence:** Once drawn, `Naught` stays **active** while held or stowed in the inventory (until removed from inventory or switching to another character weapon). Debuff Dream harvesting, **Still Water Basin**, **E2 (Mute Thunder)**, **Nihility Domain (`[C]`)**, and **Ultimate (`[V]`)** remain usable while stowed (casting Ultimate auto-draws `Naught`). Direct Left-Click combos and Right-Click dashes require actively holding `Naught`.
- **Balance Modes (`WeepConfig`):** `Auto` (detects Calamity), `Calamity`, or `Vanilla`.

---

## 2. Basekit Combat Mechanics
- **4-Beat Flowing Odachi Combo (`LMB`):** Cycles `Horizontal Draw Cut -> Downward Cross-Slash -> Rising Reverse Sweep -> Overhead Helm Splitter`. Each beat sweeps both the blade line (anti-tunneling) and a trailing crescent arc with a shared per-beat target set (no double-hits), and can be dash-canceled on any frame. Basekit swings generate no Slashed Dream or Crimson Knots.
- **Flash Step & Shadow Clones (`RMB`):** Cursor-directed blink with brief non-blinking invulnerability, leaving a stationary **Shadow Clone** at the origin. All active clones synchronize to the first clone's cycle timer and expire simultaneously, paying out Slashed Dream, a Crimson Knot on the highest-priority valid target (`Boss > Normal > Dummy`, tie-broken by current HP), and a localized **Cycle Volley** with dynamic mid-volley re-targeting. Excess clones beyond the cap silently evict the oldest clone without triggering expiry payout.
- **Slashed Dream, Overflow & Crimson Knots:** Inflicting debuffs while `Naught` is active harvests **Slashed Dream** (spilling excess into **Overflow Dream**) and stacks **Crimson Knots** on enemies (shared across players; multi-segment/worm bosses pool stacks onto the primary head/root). Each `Naught` wielder tracks independent **Self** and **Shared Allied** per-debuff cooldown pools. On enemy death, basekit transfers Crimson Knots to the highest-priority valid nearby enemy below max stacks.
- **Nihility Domain (`[C]`) & World Time-Stop:**
  - Toggleable horizon field required to cast Ultimate and trigger Domain-conditional Eidolons; the Domain alone does not alter world speed.
  - **Single-Player Ultimate:** Freezes enemies/bosses (AI, velocity, contact damage, DoT, despawn, and buff timers), non-exempt projectiles, liquid physics, and all `Naught` cooldowns/ICDs while locking the invulnerable caster in place.
  - **Multiplayer Ultimate:** Runs live without freezing the world or non-caster entities; caster stays locked and invulnerable while **true Ultimate strikes** receive multiplayer damage compensation, and nearby spectators within range see Domain/Ultimate presentation.
- **Ultimate — *Slashed Dream Cries in Red* (`[V]`):** Requires full Slashed Dream and an active Nihility Domain:
  1. **Unsheathing:** Locks caster, engages SP time-stop, expands terrain darkening and audio fade, and enters Ready stance.
  2. **Slashing Window:** Executes **Rainblade 1 -> Rainblade 2 -> Rainblade 3 -> Stygian Resurge** (tap `[V]` vs hold `[V]` cadence; auto-advances on timeout). Rainblades 1–2 include a preemptive slash plus main knot-consuming cleave; Rainblade 3 is a single knot-consuming cleave; Stygian Resurge purges all remaining Crimson Knots, queues delayed Resurge hits, and immediately refunds **Overflow Dream** into Slashed Dream.
  3. **Reverse Sheathing & Snap:** Reverses terrain darkening while sliding the blade back into its scabbard, holds tension briefly, triggers **Sheathing Snap** to deliver queued Stygian Resurge hits and reassemble dismembered slices, then releases time-stop and audio.

---

## 3. Visual & Presentation Signatures
- **Odachi & Slash VFX:** Crimson-to-violet shader arcs (`OniCrimsonSlash`), Flow dash ribbon (`OniKamuiFlow`), **EX** spatial crescent waves (`NaughtExWave`), and **Synchronized Execution** cross-slashes (`OniSyncCrossSlash`).
- **Crimson Knot Marks:** Floating blossom emblems shifting from violet (low stacks) to crimson (high stacks), plus crimson death-transfer beams (`CrimsonKnotTransferBeam`).
- **Nihility Domain Atmosphere:** Eclipsing `BlackHoleSky` backdrop, monochrome/crimson `OniWorldGrade` color grading, drifting `DomainStarSystem` starfield, expanding/contracting reveal ripples, and spectator viewport blending.
- **Ultimate 2.5D Choreography (`Ult3DRenderHandle` & `NihilityDismember`):** `SheathFlash` gleam, expanding terrain-darkening wave, 2.5D perspective slash ribbons bracketing the player, Z-sorted clone afterimages (`PlayerCloneRenderer`), live NPC dismemberment slices (`OniDismember`) that drift and snap back on Sheathing Snap, and world music/ambient audio ducking.
- **HUD & Ledger UI (`ChrysosUltOrbHUD` & `ChrysosLedgerUI`):** Draggable shared orb displaying Slashed Dream / Overflow and Domain state; shared Ledger with Traces, Eidolons (`E1–E6 + EX`), and the custom **Inscriptions** tab (`AcheronCharmsTab`).

---

## 4. Nihility Charms (18 Inscriptions)
Three mutually exclusive sockets in the **Inscriptions** tab (**Soul**, **Tide**, **Ruin**). Unlocks are checked per world's defeated bosses; locked Charms stay socketed as `[Locked]`.

### Soul Inscriptions (Slot 0)
- **Mark of the Red Oni *(Pre-Boss)*:** Frontloads a Slashed Dream & Crimson Knot floor once per boss encounter (and on world entry/respawn) and awards Slashed Dream bursts at boss HP milestones with `+N Slashed Dream` combat text.
- **Echo of the Nameless Decoy *(King Slime)*:** Adds extra orbital slashes per expiring clone (capped) and a bonus Crimson Knot on Shadow Clone cycle completion.
- **Fleeting Petal Step *(Eye of Cthulhu)*:** Cuts Flash Step cooldown and rewards dashing through enemies (shared cooldown) with Slashed Dream and a worldwide hostile-projectile freeze that drops frozen projectiles harmlessly on expiry.
- **Mirage Weft *(The Destroyer)*:** Cuts Flash Step cooldown and links active clones to the player via a chronological crimson thread chain dealing True Melee hits, propagating on-hit debuffs, and granting debuff Dream/Knot on a dedicated thread cooldown.
- **Rainleaf Phasing *(Plantera)*:** Triggers translucent void-violet phasing (full invulnerability, movement haste, and Slashed Dream) when dropping below a low-HP threshold or surviving a lethal hit, guarded by a non-removable cooldown debuff.
- **Still Water Basin *(Empress of Light)*:** Charges focus while `Naught` is active without taking unnegated hits, granting **Still Water** bonus True Melee crit chance and crit damage.

### Tide Inscriptions (Slot 1)
- **Grip of the Abyss *(Pre-Boss)*:** Inflicts **Grip of the Abyss** (void-violet/crimson motes) on `Naught` hits, amplifying damage per unique debuff across the target/worm under the shared Vulnerability cap.
- **Blood Lotus Transmission *(Eater of Worlds / Brain of Cthulhu)*:** Upgrades Crimson Knot death transfer to dual inheritance while erupting an expanding **Blood Lotus** shockwave and high-res lotus bloom (time-stop exempt, global per-enemy hit cooldown).
- **Shadow Marionette Tethers *(The Twins)*:** Makes Shadow Clones indefinite (at a reduced cap with a periodic cycle pulse) and links nearby enemies with crimson puppet strings + bind rings to slow/leash non-bosses, 1-hop share non-internal debuffs, cascade death knots, and echo True Melee damage across co-tethered targets.
- **Scourge of the Withered River *(Wall of Flesh)*:** Extends newly applied boss debuffs and inflicts **Withered River** (ashen-crimson seal + buff-immune fallback) so all incoming hits gain proportional DR bypass (or defense pierce on zero-DR targets) within the shared cap.
- **Shadow Crucible *(Golem)*:** Surrounds clones with furnace rings that amplify active enemy DoTs and accumulate charge, detonating stored DoT (or a debuff-count floor) on cycle expiry while ignoring defense.
- **Siphon of the Departed *(Queen Bee)*:** Heals cumulatively per Crimson Knot detonated during Ultimate (capped per cast) and grants post-Ultimate **Siphon Haste** movement/acceleration if any knots were detonated.

### Ruin Inscriptions (Slot 2)
- **Thunder Core *(Pre-Boss)*:** Queues a staggered sky lightning barrage at Sheathing Snap (inflicting Electrified, true Ultimate strike, guaranteed crit, capped Dream/Knot gain) and grants a post-Ultimate weapon damage buff.
- **Severance of Karma *(Skeletron Prime)*:** Grants true Ultimate strikes defense penetration, boosts Stygian Resurge damage, and adds proportional Boss DR bypass / defense pierce (scaled down on **E6**-inherited strikes).
- **Rift of the Void Horizon *(Queen Slime)*:** Manifests gravitational void portals on active clones at Sheathing Snap (or a fallback portal that drifts toward bosses in Calamity), pulling and slowing non-bosses while pulsing true Ultimate damage + Slow.
- **Bladesong of the Endless Rain *(Skeletron)*:** Accelerates Rainblades 1–3 and spawns homing **Blood Blossom Needles** per Rainblade-detonated knot (prioritizing alternate targets, capped hits per enemy).
- **Synchronized Execution *(Lunatic Cultist)*:** Freezes non-indefinite clone expiry during Ultimate so clones mirror all three Rainblades and converge in a guaranteed-crit **Sheathing Cross-Slash** at the snap before dissipating in petals without normal cycle payout.
- **Emancipator's Severed Will *(Duke Fishron)*:** Refunds Slashed Dream based on total knots detonated during Ultimate and grants a post-Ultimate **Emancipator's Will** crit chance surge paused during time-stop.

---

## 5. Eidolons (`E1–E6 + EX`)
Unlocked per world by milestone bosses and always active once unlocked:
- **`E1` Silenced Sky *(Wall of Flesh)*:** Bonus True Melee crit chance against debuffed enemies (pooled across worm segments).
- **`E2` Mute Thunder *(1st Mech Boss)*:** Passively generates Slashed Dream in combat while `Naught` is active (held or stowed).
- **`E3` Frosty Strands *(All 3 Mech Bosses)*:** Boosts Rainblades 1–3 scaling and increases odachi combo reach and blade scale.
- **`E4` Shrine in Flame *(Plantera)*:** Enemies inside **Nihility Domain** take increased Ultimate damage.
- **`E5` Strewn Petals *(Golem)*:** Boosts Stygian Resurge and Cycle Volley damage scaling and raises the **Overflow Dream** cap.
- **`E6` Apocalypse, the Emancipator *(Lunatic Cultist)*:** Odachi combos, Cycle Slashes, and **EX** waves inherit Ultimate status (full **E4**, scaled **Severance of Karma** DR bypass/pierce, no true-Ultimate defense pen) and base Cycle Volley gains an extra slash.
- **`EX` Horizon's Severance *(Moon Lord)*:** Further increases odachi combo reach and blade scale, and launches crimson spatial crescent waves on every combo beat (sharing per-beat anti-double-hit with the blade).

---

## 6. Cross-Mechanic Rules
- **DR Bypass & Vulnerability Caps:** **Withered River** and **Severance of Karma** stack additively under `ChrysosDamageBypassSystem`'s shared bypass cap (respecting Calamity unbreakable DR, with defense-pierce fallback on zero-DR targets); **Grip of the Abyss** participates in `ChrysosVulnerabilitySystem`'s shared Vulnerability cap.
- **Ultimate Strike Classification:** *True Ultimate strikes* (Rainblades, Stygian Resurge, Thunder Core bolts, Blood Blossom Needles, Void Fissures, Synchronized Execution mirrors & cross-slash) receive full **E4** and **Severance of Karma** scaling; **E6**-inherited combo/cycle/EX hits receive full **E4** and scaled Severance DR bypass only; Blood Lotus, Mirage Weft, Shadow Crucible, and Shadow Marionette echoes do not count as Ultimate strikes.
- **Forge Domain Cooperation:** **Balefire Bind** from Forge Domain contacts credits the Forge caster and triggers normal debuff Dream/Knot rewards even on buff-immune enemies.
- **Key Exclusions & Overlap Guards:** **Rainleaf Phasing** movement speed overrides **Siphon Haste** without stacking; **Synchronized Execution** suppresses normal cycle payouts and **Shadow Crucible** detonation on dissipated clones (after **Void Horizon** portals anchor on their pre-dash positions); **Blood Lotus** and **Void Fissure** enforce global per-enemy hit cooldowns across overlapping instances.
