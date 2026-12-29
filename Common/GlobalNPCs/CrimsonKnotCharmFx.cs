using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class CrimsonKnotCharmFx
{
    private static Vector2 SampleHaloParticle(
        float flowerRadius,
        float minRadiusScale,
        float maxRadiusScale,
        out Vector2 radial
    ) =>
        KnotVisualPolicy.ComputeHaloOffset(
            Main.rand.NextFloat(MathHelper.TwoPi),
            flowerRadius,
            minRadiusScale,
            maxRadiusScale,
            Main.rand.NextFloat(),
            out radial
        );

    internal static void SpawnKnotGainParticles(
        Vector2 flowerCenter,
        bool isBoss,
        int stacks,
        int naughtOwner,
        bool ultPresented
    )
    {
        float flowerRadius = KnotVisualPolicy.ComputeVisualRadius(isBoss);
        int sparkCount =
            CrimsonKnotVisualTuning.GainSparkBaseCount
            + stacks * CrimsonKnotVisualTuning.GainSparkPerStackCount;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 offset = SampleHaloParticle(
                flowerRadius,
                CrimsonKnotVisualTuning.GainSparkMinRadiusScale,
                CrimsonKnotVisualTuning.GainSparkMaxRadiusScale,
                out Vector2 radial
            );
            Vector2 vel =
                radial
                * Main.rand.NextFloat(
                    CrimsonKnotVisualTuning.GainSparkSpeedMin,
                    CrimsonKnotVisualTuning.GainSparkSpeedMax
                );
            Color col = KnotVisualPolicy.ResolveGainSparkColor(ultPresented, Main.rand.NextBool());
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                naughtOwner,
                flowerCenter + offset,
                vel,
                col,
                CrimsonKnotVisualTuning.GainSparkScale
            );
        }

        if (stacks < CrimsonKnotVisualTuning.GainPetalMinStacks)
            return;

        for (int p = 0; p < CrimsonKnotVisualTuning.GainPetalCount; p++)
        {
            Vector2 offset = SampleHaloParticle(
                flowerRadius,
                CrimsonKnotVisualTuning.GainPetalMinRadiusScale,
                CrimsonKnotVisualTuning.GainPetalMaxRadiusScale,
                out Vector2 radial
            );
            Vector2 pVel =
                radial
                    * Main.rand.NextFloat(
                        CrimsonKnotVisualTuning.GainPetalOutwardSpeedMin,
                        CrimsonKnotVisualTuning.GainPetalOutwardSpeedMax
                    )
                - Vector2.UnitY * CrimsonKnotVisualTuning.GainPetalUpwardBias;
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                naughtOwner,
                flowerCenter + offset,
                pVel,
                KnotVisualPolicy.ResolveGainPetalColor(ultPresented),
                CrimsonKnotVisualTuning.GainPetalScale
            );
        }
    }

    internal static void SpawnAmbientKnotDust(Vector2 flowerCenter, bool isBoss, bool ultPresented)
    {
        float flowerRadius = KnotVisualPolicy.ComputeVisualRadius(isBoss);
        Vector2 offset = SampleHaloParticle(
            flowerRadius,
            CrimsonKnotVisualTuning.AmbientDustMinRadiusScale,
            CrimsonKnotVisualTuning.AmbientDustMaxRadiusScale,
            out Vector2 radial
        );
        Vector2 vel =
            radial
                * Main.rand.NextFloat(
                    CrimsonKnotVisualTuning.AmbientDustOutwardSpeedMin,
                    CrimsonKnotVisualTuning.AmbientDustOutwardSpeedMax
                )
            - Vector2.UnitY
                * Main.rand.NextFloat(
                    CrimsonKnotVisualTuning.AmbientDustUpwardSpeedMin,
                    CrimsonKnotVisualTuning.AmbientDustUpwardSpeedMax
                );
        var d = Dust.NewDustPerfect(
            flowerCenter + offset,
            ultPresented ? DustID.CrimsonTorch : DustID.Shadowflame,
            vel,
            CrimsonKnotVisualTuning.AmbientDustAlpha,
            KnotVisualPolicy.ResolveAmbientDustColor(ultPresented),
            CrimsonKnotVisualTuning.AmbientDustScale
        );
        d.noGravity = true;
    }

    internal static void SpawnWitheredRiverDust(NPC npc)
    {
        if (Main.rand.NextBool(4))
        {
            Vector2 dustPos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            bool crimsonMote = Main.rand.NextBool(3);
            var d = Dust.NewDustPerfect(
                dustPos,
                crimsonMote ? DustID.CrimsonTorch : DustID.Ash,
                new Vector2(Main.rand.NextFloat(-0.55f, 0.55f), Main.rand.NextFloat(0.35f, 1.15f)),
                120,
                crimsonMote ? new Color(195, 38, 62) : new Color(185, 168, 174),
                crimsonMote ? 0.95f : 1.05f
            );
            d.noGravity = true;
        }

        if (Main.rand.NextBool(12))
        {
            Vector2 sparkPos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            var sparkVel = new Vector2(
                Main.rand.NextFloat(-0.6f, 0.6f),
                Main.rand.NextFloat(0.5f, 1.4f)
            );
            Color sparkCol = Main.rand.NextBool(3)
                ? new Color(215, 195, 200)
                : new Color(210, 32, 60);
            WeepParticles.Spawn<VoidSparkPrt>(sparkPos, sparkVel, sparkCol, 0.55f);
        }
    }

    internal static void SpawnAbyssGripDust(NPC npc)
    {
        Vector2 dustPos =
            npc.position
            + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
        bool violetMote = Main.rand.NextBool(3);
        var d = Dust.NewDustPerfect(
            dustPos,
            violetMote ? DustID.Shadowflame : DustID.CrimsonTorch,
            new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-0.55f, 0.25f)),
            130,
            violetMote ? new Color(185, 75, 255) : new Color(235, 35, 75),
            violetMote ? 0.90f : 0.80f
        );
        d.noGravity = true;
    }

    internal static void SpawnCrucibleDetonationFx(
        Vector2 fxPos,
        int finalBurst,
        int maxCap,
        ref bool playedAudio
    )
    {
        float intensity = MathHelper.Clamp(finalBurst / (float)maxCap, 0.25f, 1f);
        var explosionTint = Color.Lerp(new Color(195, 55, 255), new Color(255, 45, 95), intensity);
        WeepParticles
            .Spawn<DimensionalExplosionPrt>(
                fxPos,
                Vector2.Zero,
                Color.White,
                0.85f + 0.45f * intensity
            )
            ?.Configure(22, explosionTint);

        int sparkCount = 8 + (int)MathF.Round(8f * intensity);
        for (int s = 0; s < sparkCount; s++)
        {
            float ang = MathHelper.TwoPi * s / sparkCount + Main.rand.NextFloat(-0.2f, 0.2f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(3.5f, 7.5f);
            Color col = s % 2 == 0 ? new Color(205, 60, 255) : new Color(255, 45, 90);
            WeepParticles.Spawn<VoidSparkPrt>(fxPos, vel, col, 0.85f + 0.25f * intensity);
        }

        int petalCount = 3 + (int)MathF.Round(3f * intensity);
        for (int p = 0; p < petalCount; p++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(4.2f, 4.2f) - Vector2.UnitY * 1.2f;
            WeepParticles.Spawn<CrimsonPetalPrt>(fxPos, pVel, new Color(245, 30, 55, 225), 0.85f);
        }

        if (!playedAudio)
        {
            playedAudio = true;
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.22f, Volume = 0.72f }, fxPos);
        }
    }

    internal static void PresentCrucibleDetonationClient(Vector2 pos, Vector2 size, int dealt)
    {
        if (Main.dedServ || dealt <= 0)
            return;

        bool playedAudio = false;
        float sizeScale = MathHelper.Clamp(MathF.Max(size.X, size.Y) / 160f, 0.35f, 1f);
        int maxCap = Math.Max(1, (int)MathF.Round(dealt / sizeScale));
        SpawnCrucibleDetonationFx(pos, dealt, maxCap, ref playedAudio);
    }

    internal static void PresentMarionetteSharedHitSparksClient(Vector2 position)
    {
        if (Main.dedServ)
            return;

        for (int s = 0; s < 3; s++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f);
            WeepParticles.Spawn<VoidSparkPrt>(position, vel, new Color(245, 30, 65), 0.72f);
        }
    }

    internal static void TriggerMilestoneFeedbackClient(
        Player player,
        NPC? bossAnchor,
        int dreamGain
    )
    {
        if (Main.dedServ || player == null || !player.active)
            return;

        PlayPlayerMilestoneFeedback(player, dreamGain);
        if (bossAnchor != null && bossAnchor.active)
            SpawnBossMilestoneFx(bossAnchor);
    }

    private static void PlayPlayerMilestoneFeedback(Player player, int dreamGain)
    {
        SoundEngine.PlaySound(
            SoundID.Item4 with
            {
                Pitch = 0.45f,
                Volume = 0.85f,
            },
            player.MountedCenter
        );
        SoundEngine.PlaySound(
            WeepSound.KatanaHitB with
            {
                Pitch = 0.25f,
                Volume = 0.65f,
            },
            player.MountedCenter
        );

        WeepParticles
            .Spawn<CrimsonBloomPrt>(player.MountedCenter, Vector2.Zero, Color.White, 0.55f)
            ?.Configure(26, new Color(255, 70, 95));
        for (int i = 0; i < 10; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(4.5f, 4.5f);
            Color col = i % 2 == 0 ? new Color(255, 195, 70) : new Color(255, 45, 80);
            WeepParticles.Spawn<VoidSparkPrt>(player.MountedCenter, vel, col, 0.9f);
        }

        CombatText.NewText(
            player.Hitbox,
            new Color(255, 195, 75),
            $"+{dreamGain} Slashed Dream",
            dramatic: true
        );
    }

    private static void SpawnBossMilestoneFx(NPC bossAnchor)
    {
        NPC visualTarget = CrimsonKnotTargeting.FindBestVisibleSegment(
            bossAnchor,
            Main.screenPosition
        ) ?? bossAnchor;
        Vector2 bossPos = visualTarget.Center;

        WeepParticles
            .Spawn<DimensionalExplosionPrt>(bossPos, Vector2.Zero, Color.White, 1.1f)
            ?.Configure(22, new Color(255, 65, 95));
        WeepParticles
            .Spawn<CrimsonBloomPrt>(bossPos, Vector2.Zero, Color.White, 0.85f)
            ?.Configure(28, new Color(255, 45, 75));

        for (int i = 0; i < 8; i++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(5f, 5f);
            WeepParticles.Spawn<CrimsonPetalPrt>(bossPos, pVel, new Color(245, 30, 55, 230), 0.9f);
        }
    }

    internal static void SpawnAmbientDebuffDust(
        NPC npc,
        bool hasWitheredRiver,
        bool hasAbyssGrip,
        int crimsonKnotStacks,
        bool isUltPresented
    )
    {
        if (
            crimsonKnotStacks > 0
            && CrimsonKnotTargeting.ResolveKnotAnchor(npc)?.whoAmI == npc.whoAmI
            && Main.rand.NextBool(CrimsonKnotVisualTuning.AmbientDustChanceDenominator)
        )
        {
            Vector2 flowerCenter = ComputeAnchorWorldPosition(npc, out bool isBoss);
            SpawnAmbientKnotDust(flowerCenter, isBoss, isUltPresented);
        }

        if (hasWitheredRiver)
            SpawnWitheredRiverDust(npc);

        if (hasAbyssGrip && Main.rand.NextBool(8))
            SpawnAbyssGripDust(npc);
    }

    internal static Vector2 ComputeAnchorWorldPosition(NPC anchor, out bool isBoss)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (Main.dedServ || Main.screenWidth <= 0 || Main.screenHeight <= 0)
        {
            isBoss = CrimsonKnotTargeting.IsKnotBoss(anchor);
            return CrimsonKnotSpriteRenderer.ComputeUnclampedWorldPosition(
                anchor.Center,
                anchor.height
            );
        }

        Vector2 screenPos = Main.screenPosition;
        NPC drawTarget = CrimsonKnotTargeting.ResolveIndicatorDrawTarget(
            anchor,
            screenPos,
            CrimsonKnotSpriteRenderer.BuildKnotScreenRect(screenPos)
        );
        isBoss = CrimsonKnotTargeting.IsKnotBoss(drawTarget);
        return CrimsonKnotSpriteRenderer.ComputeKnotDrawPosition(
                drawTarget.Center,
                drawTarget.height,
                isBoss,
                screenPos
            ) + screenPos;
    }
}
