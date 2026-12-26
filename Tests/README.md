# Managed production-method checks

Run from the consumer repository:

```powershell
dotnet run --project Tests/Runner/HeadlessRunner.csproj -c Debug --nologo
```

Golden JSON snapshots live under `Tests/Snapshots/` (`AcheronCatalog.snapshot.json` for charm slot counts, ordered charm keys/stage gates, and `CharmOrderTable`; `AcheronLedger.snapshot.json` for heir key, ordered trace/mini-trace manifests, eidolon count, and custom stat count). To regenerate snapshots after an intentional change, pass `--update-snapshots` (or `-u`) or set `WEEP_UPDATE_SNAPSHOTS=1`:

```powershell
dotnet run --project Tests/Runner/HeadlessRunner.csproj -c Debug --nologo -- --update-snapshots
```

The test library source-links consumer production C# against installed managed tML/FNA references and the existing read-only ChrysosLib DLL, and copies `ScreenBreakShards.bin`, `ScreenBreakTextures.bin`, and `Localization/en-US_Mods.WeepForTheDeparted.hjson` to the output directory. Test-only partials reach actual private methods without shipping test hooks or copied algorithms. The fixture initializes `Terraria.Program.SavePath` and registers a real `CasterProjectile` content prototype; it does not load a mod or launch a host.

Coverage includes:
- **Contracts & Wave 4–7 regressions (`VerifyPublicReferenceContracts`, `Wave4RegressionTests`–`Wave7RegressionTests`):** public argument guards, session/ref resets, `DomainNet` wave clamps/visual snapshots/blade sprites, `NaughtSlashVisual` round-trips, `NaughtClone` packets, `NaughtExWave` validation and denominator guards, `FleetingStepSystem`/`NihilityTimeStopNpc`/`CrimsonKnotGlobalNpc` resets, `NaughtPlayer` input/timer/session seams, `SlashedDreamUltimate` replica timing, `ProjectMask` SP/MP parity, `Ult3DProjection`, `UltWaterImpulse`, `ScreenBreakEnvelope`/`QueueScreenBreak` guards, `WeepVolumetricMist`, `Ult3DRenderHandle`, `AcheronCharmsCatalog` order parity, `AcheronCharmsTab` layout bounds, `RainbladeFlowerSystem`, `NaughtSlashArcRenderer`/`NaughtSlashRenderSystem`, `OctoboltVfxRenderer` parallax, `NihilityDismember` non-finite/coincident/orthogonal cut guards, UI server resets, and `AcheronLedgerBuilder`/HJSON localization parity.
- **Authority, combat & audio (`NaughtPlayer.*`, `CasterProjectile.*`, `DomainNet.*`, `DismemberNet.*`, `WeepCueRouter.*`, `AcheronLightConeTests`, `NaughtAttackSpeedTests`, `Beat3HitGeometryTests`, `DebuffRewardPolicyTests`, `DomainAttackPayloadTests`):** modal neutralization and remote admission transitions, packet framing/caster validation, authored cue tuning, Light Cone sweet-spot/steerer math, speed curves, Beat3 precision rail geometry, and debuff reward cooldown pools.
- **Visuals & lifecycle (`ScreenBreakFinisherTests`, `UltimateChoreographyTests`, `RainbladeFlowerTests`, `KnotVisualPolicyTests`, `WeepProjectileBucketClassifierTests`, `DomainStarSystem.*`, `DomainWaterWakeSystem.*`, `NihilityDomainSystem.*`, `NihilityAfterimageRenderer.*`, `NihilityDismember*`, `NaughtReflectionTests`, `NaughtDomainAttackVisualTests`):** screen-break lifecycle/timeout/snapshot/mesh resource cleanup, choreography state machine, starfield lensing and wake lifecycle, domain admission, afterimage rims, dismember capture/shard caps/world resets, and particle/dust RNG isolation.

This is not a running tML host. Target fixtures have uninitialized managed metadata and never access the GPU. Pixel copies, render binding/content restoration after NPC draw exceptions, GPU resource disposal, viewport/scissor restoration, graphics device loss, resize, loaded-mod callback order, native hit invocation, audible output, physical input, actual heartbeat cadence/packet transport, active-owner gameplay dispatch after remote input, SP spawn-failure full-domain behavior, out-of-radius resonance, MP session retirement/disconnect and actual server authority still require user-run integration checks.
