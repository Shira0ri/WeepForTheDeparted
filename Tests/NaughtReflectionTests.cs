using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Tests;

internal static class NaughtReflectionTests
{
    internal static void Run()
    {
        VerifySurface();
        VerifyParticleReuse();
        VerifyDustReuse();
    }

    private static void VerifySurface()
    {
        var surface = new NaughtReflectionSurface();
        surface.Observe(new Vector2(10f, 20f), grounded: true, enabled: false);
        Assert(!surface.IsActive, "Disabled reflection became active.");
        surface.Observe(new Vector2(10f, 30f), grounded: false, enabled: true);
        Assert(
            surface.IsActive && Math.Abs(surface.Height - 20f) < 0.001f,
            "Activation lost cached footing."
        );
        surface.Observe(new Vector2(10f, 50f), grounded: false, enabled: true);
        Assert(
            Math.Abs(surface.Height - 20f) < 0.001f,
            "Airborne reflection followed jumping feet."
        );
        surface.Observe(new Vector2(10f, 120f), grounded: true, enabled: true);
        float expected = MathHelper.Lerp(20f, 120f, NihilityDomainVisualTuning.SurfaceSettle);
        Assert(Math.Abs(surface.Height - expected) < 0.001f, "Landing did not settle smoothly.");

        surface.Reset();
        surface.Observe(new Vector2(5f, 42f), grounded: false, enabled: true);
        Assert(
            Math.Abs(surface.Height - 42f) < 0.001f,
            "Airborne activation without footing lost current feet."
        );
        surface.Observe(new Vector2(5f, 42f), grounded: true, enabled: false);
        surface.Observe(
            new Vector2(5f + NihilityDomainVisualTuning.TeleportDistance + 1f, 500f),
            false,
            true
        );
        Assert(Math.Abs(surface.Height - 500f) < 0.001f, "Teleport retained stale footing.");
        surface.Reset();
        Assert(!surface.IsActive && surface.Height == 0f, "World/death reset retained a surface.");
    }

    private static void VerifyParticleReuse()
    {
        NaughtParticleReflection.Clear();
        var particle = new TestParticle { Active = true };
        particle.OnConfigured();
        particle.AttributeNaught(0);
        NaughtParticleReflection.Track(particle);
        NaughtParticleReflection.Track(particle);
        Assert(NaughtParticleReflection.Count == 1, "Repeated registration duplicated a particle.");

        particle.Reset();
        particle.Active = true;
        particle.OnConfigured();
        NaughtParticleReflection.Prune();
        Assert(
            particle.NaughtOwner == -1 && NaughtParticleReflection.Count == 0,
            "Pool reuse retained Naught attribution or a stale live reference."
        );

        particle.AttributeNaught(1);
        NaughtParticleReflection.Track(particle);
        particle.Active = false;
        NaughtParticleReflection.Prune();
        Assert(
            NaughtParticleReflection.Count == 0,
            "Expired particle retained a reflection entry."
        );
        NaughtParticleReflection.Track(particle);
        NaughtParticleReflection.Clear();
        Assert(NaughtParticleReflection.Count == 0, "World cleanup retained particles.");
    }

    private static void VerifyDustReuse()
    {
        NaughtDustReflection.Clear();
        var dust = new Dust { active = true, type = DustID.CrimsonTorch };
        NaughtDustReflection.Track(dust, 0);
        NaughtDustReflection.Track(dust, 0);
        Assert(NaughtDustReflection.Count == 1, "Dust registration duplicated a slot.");
        dust.customData = null;
        NaughtDustReflection.Prune();
        Assert(NaughtDustReflection.Count == 0, "Recycled dust slot retained Naught ownership.");
        dust.type = DustID.Smoke;
        NaughtDustReflection.Track(dust, 0);
        Assert(NaughtDustReflection.Count == 0, "Unrelated dust entered reflection registry.");
        dust.type = DustID.Shadowflame;
        NaughtDustReflection.Track(dust, 0);
        NaughtDustReflection.Clear();
        Assert(
            NaughtDustReflection.Count == 0 && dust.customData == null,
            "World cleanup retained a dust token."
        );
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class TestParticle : WeepParticle
    {
        public override void Draw(SpriteBatch sb) { }
    }
}
