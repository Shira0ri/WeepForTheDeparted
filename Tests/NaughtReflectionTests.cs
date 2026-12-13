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
        VerifyWaterlineProjection();
        VerifyParticleReuse();
        VerifyDustReuse();
    }

    private static void VerifyWaterlineProjection()
    {
        var size = new Vector2(1920f, 1080f);
        float fallback = NihilityDomainSystem.ProjectWaterlineUV(
            Vector2.Zero,
            size,
            Matrix.Identity
        );
        Assert(
            Math.Abs(fallback - NihilityDomainVisualTuning.HorizonY) < 0.001f,
            "Inactive domain did not fall back to canonical HorizonY."
        );

        float atCenter = NihilityDomainSystem.ProjectWaterlineUV(
            540f,
            Vector2.Zero,
            size,
            Matrix.Identity
        );
        Assert(
            Math.Abs(atCenter - 0.5f) < 0.001f,
            "Mid-screen waterline did not project to 0.5 UV."
        );

        float offBottom = NihilityDomainSystem.ProjectWaterlineUV(
            540f,
            new Vector2(0f, -800f),
            size,
            Matrix.Identity
        );
        Assert(
            offBottom > 1.0f,
            "Flying above world waterline did not scroll waterline off bottom."
        );

        float offTop = NihilityDomainSystem.ProjectWaterlineUV(
            540f,
            new Vector2(0f, 900f),
            size,
            Matrix.Identity
        );
        Assert(offTop < 0.0f, "Dropping below world waterline did not scroll waterline off top.");

        Matrix zoom =
            Matrix.CreateTranslation(-size.X * 0.5f, -size.Y * 0.5f, 0f)
            * Matrix.CreateScale(1.5f, 1.5f, 1f)
            * Matrix.CreateTranslation(size.X * 0.5f, size.Y * 0.5f, 0f);
        float zoomed = NihilityDomainSystem.ProjectWaterlineUV(540f, Vector2.Zero, size, zoom);
        Assert(
            Math.Abs(zoomed - 0.5f) < 0.001f,
            "Zoom transform shifted center-projected waterline."
        );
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
