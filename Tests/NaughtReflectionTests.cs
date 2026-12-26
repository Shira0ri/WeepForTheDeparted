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
        VerifyLingeringSlashes();
        VerifyParticleReset();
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

    private static void VerifyLingeringSlashes()
    {
        bool prevDedServ = Main.dedServ;
        bool prevPaused = Main.gamePaused;
        Main.dedServ = false;
        Main.gamePaused = false;
        try
        {
            NaughtSlashRenderSystem.ClearAll();
            NaughtSlashArcDef def = NaughtSlashArcRenderer.BuildBeatDef(0, 0f, 1, 100f, 0f);
            NaughtSlashRenderSystem.AddLingering(in def, new Vector2(float.NaN, 0f), 0f, 1f, 0);
            NaughtSlashRenderSystem.AddLingering(
                in def,
                Vector2.Zero,
                float.PositiveInfinity,
                1f,
                0
            );
            NaughtSlashRenderSystem.AddLingering(in def, Vector2.Zero, 0f, float.NaN, 0);
            NaughtSlashRenderSystem.AddLingering(in def, Vector2.Zero, def.Life, 1f, 0);
            Assert(
                NaughtSlashRenderSystem.LingeringCount == 0,
                "Invalid lingering slash was accepted."
            );

            NaughtSlashRenderSystem.AddLingering(
                in def,
                Vector2.Zero,
                0f,
                1f,
                0,
                maxRemainFrames: 2
            );
            Assert(
                NaughtSlashRenderSystem.LingeringCount == 1,
                "Clamped lingering slash was not added."
            );
            NaughtSlashRenderSystem.UpdateLingering();
            Assert(
                NaughtSlashRenderSystem.LingeringCount == 1,
                "Clamped lingering slash expired early."
            );
            NaughtSlashRenderSystem.UpdateLingering();
            Assert(
                NaughtSlashRenderSystem.LingeringCount == 0,
                "Clamped lingering slash did not expire."
            );

            for (int i = 0; i < 30; i++)
                NaughtSlashRenderSystem.AddLingering(in def, Vector2.Zero, 0f, 1f, 0);
            Assert(
                NaughtSlashRenderSystem.LingeringCount == 24,
                "Lingering slash cap exceeded 24."
            );
            NaughtSlashRenderSystem.ClearAll();
            Assert(
                NaughtSlashRenderSystem.LingeringCount == 0,
                "ClearAll retained lingering slashes."
            );
        }
        finally
        {
            NaughtSlashRenderSystem.ClearAll();
            Main.dedServ = prevDedServ;
            Main.gamePaused = prevPaused;
        }
    }

    private static void VerifyParticleReset()
    {
        var spark = new VoidSparkPrt
        {
            Velocity = Vector2.Zero,
            Rotation = 1.25f,
            Lifetime = 10,
            Active = true,
        };
        spark.Update();
        Assert(
            Math.Abs(spark.Rotation - 1.25f) < 0.001f,
            "VoidSparkPrt snapped rotation on zero velocity."
        );

        WeepParticle[] particles =
        [
            new CrimsonBloomPrt().Configure(20, Color.Red),
            new CrimsonPetalPrt().Configure(20, Color.Crimson, 0.9f),
            new DimensionalExplosionPrt().Configure(20, Color.Magenta),
            new VoidSparkPrt().Configure(20, Color.Violet, 2f),
            new RainbladeShredPrt(),
        ];
        foreach (WeepParticle particle in particles)
        {
            particle.Active = true;
            particle.AttributeNaught(2);
            uint genBefore = particle.ReflectionGeneration;
            particle.Reset();
            Assert(
                !particle.Active
                    && particle.NaughtOwner == -1
                    && particle.ReflectionGeneration == genBefore + 1,
                $"{particle.GetType().Name}.Reset left stale attribution."
            );
        }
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
