# Managed production-method checks

Run from the consumer repository:

```powershell
dotnet run --project Tests/Runner/HeadlessRunner.csproj -c Debug --no-launch-profile /p:BuildMod=false
```

The test library source-links consumer production C# against installed managed tML/FNA references and the existing read-only ChrysosLib DLL. Test-only partials reach actual private methods without shipping test hooks or copied algorithms. The fixture initializes Terraria.Program.SavePath and registers a real CasterProjectile content prototype; it does not load a mod or launch a host.

Coverage includes modal neutralization/physical-release admission; real packet-decoder same-server-tick held release, neutralization and rearm, duplicate heartbeat rejection, stale/excessive-sequence rejection, and no client-UI query from remote admission; lazy spark fallback RNG; backbuffer/MRT/alternate-target capture deferral; load/clear/unload actor reset and repeat calls; authored star initialization and seeded engine-RNG compatibility with historical System.Random; SP held-full versus MP finite domain admission; exact SP cue pitch/volume and unchanged MP defaults; additive/zero-alpha/fading source rims and fractional rectangle geometry; installed native Entity-signature metadata; invalid/negative caster rejection; and actual ultimate and held-swing OnKill owned-state cleanup without a caster.

Domain-rework fixtures also verify full/partial-domain red blade selection and the existing self/allied per-debuff reward cooldown pools.

This is not a running tML host. Target fixtures have uninitialized managed metadata and never access the GPU. Pixel copies, render binding/content restoration after NPC draw exceptions, GPU resource disposal, viewport/scissor restoration, graphics device loss, resize, loaded-mod callback order, native hit invocation, audible output, physical input, actual heartbeat cadence/packet transport, active-owner gameplay dispatch after remote input, SP spawn-failure full-domain behavior, out-of-radius resonance, MP session retirement/disconnect and actual server authority still require user-run integration checks.
