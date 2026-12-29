using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtHeldSwingVfx
{
    internal static bool CaptureDomainRed(int ownerSlot, Vector2 origin) =>
        NaughtDomainAttackVisuals.Capture(ownerSlot, origin);

    internal static NaughtSlashArcDef BuildBeatDef(
        int beat,
        float aim,
        int facing,
        float reachPx,
        float seed,
        bool domainRed
    ) =>
        NaughtDomainAttackVisuals.Tint(
            NaughtSlashArcGeometry.BuildBeatDef(beat, aim, facing, reachPx, seed),
            domainRed
        );

    internal static void EnqueueSlashWake(Vector2 center, float aim, float reachPx) =>
        DomainWater.EnqueueSlashWake(
            center,
            aim.ToRotationVector2(),
            DomainWaterWakeTuning.SlashStrength,
            reachPx
        );

    internal static void PlayMelodicSlashSound(Vector2 origin, int beat)
    {
        if (Main.dedServ)
            return;

        (float pitch, float vol) = beat switch
        {
            0 => (-0.06f, 0.72f),
            1 => (0.00f, 0.70f),
            2 => (0.06f, 0.74f),
            _ => (-0.14f, 0.85f),
        };

        SoundEngine.PlaySound(WeepSound.KatanaSwing with { Pitch = pitch, Volume = vol }, origin);
        if (beat == 3)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.88f, Pitch = -0.50f }, origin);
    }

    internal static void AddLingeringSlash(
        in NaughtSlashArcDef def,
        Vector2 center,
        float age,
        float speedMult,
        int ownerSlot,
        int maxRemain
    ) => NaughtSlashRenderSystem.AddLingering(in def, center, age, speedMult, ownerSlot, maxRemain);

    internal static void DrawArcLayer(
        GraphicsDevice device,
        Effect fx,
        in NaughtSlashArcDef def,
        Vector2 center,
        float localTick,
        bool farPass
    )
    {
        if (localTick < 0f || localTick >= def.Life)
            return;
        if (farPass && def.FarDim <= 0f)
            return;

        float nearDepth = def.FarDim > 0f ? 1f : 0f;
        float depthPass = farPass ? -1f : nearDepth;
        NaughtSlashArcRenderer.DrawTwoLayers(device, fx, in def, center, localTick, depthPass);
    }

    internal static void SpawnActiveSlashParticles(
        int owner,
        in NaughtSlashArcDef def,
        int beat,
        bool domainRed,
        float lt,
        Vector2 center,
        float sweepP
    )
    {
        if (Main.dedServ || !Main.rand.NextBool(2))
            return;

        float u = Main.rand.NextFloat(0.15f, MathF.Max(0.20f, sweepP));
        Vector2 sparkPos = NaughtSlashArcGeometry.OuterPointAt(in def, center, u, lt);
        float dirSign = MathF.Sign(def.Flip);
        Vector2 tangent = (sparkPos - center)
            .SafeNormalize(Vector2.UnitX)
            .RotatedBy(dirSign * MathHelper.PiOver2);
        Color sCol = NaughtDomainAttackVisuals.Tint(
            Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60),
            domainRed
        );
        WeepParticles.SpawnNaught<VoidSparkPrt>(
            owner,
            sparkPos,
            tangent * Main.rand.NextFloat(2.2f, 4.8f),
            sCol,
            0.85f
        );

        if (beat == 3 && Main.rand.NextBool(3))
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                sparkPos,
                tangent * Main.rand.NextFloat(1.1f, 2.5f),
                new Color(245, 30, 55, 220),
                0.72f
            );
    }

    internal static void SpawnEchoHitParticles(int owner, Vector2 center, bool domainRed)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 4; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(4.5f, 4.5f);
            Color sCol = NaughtDomainAttackVisuals.Tint(
                Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60),
                domainRed
            );
            WeepParticles.SpawnNaught<VoidSparkPrt>(owner, center, velocity, sCol, 0.72f);
        }
    }

    internal static void PresentSureHitClient(int casterSlot, Vector2 pos)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 8; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(6f, 6f);
            Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(casterSlot, pos, velocity, sCol, 0.90f);
        }
    }

    internal static void SpawnHitParticles(int owner, Vector2 center, bool finisher, bool domainRed)
    {
        if (Main.dedServ)
            return;

        int sparkCount = finisher ? 16 : 8;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(6f, 6f);
            Color sCol = NaughtDomainAttackVisuals.Tint(
                Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60),
                domainRed
            );
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                center,
                velocity,
                sCol,
                finisher ? 1.25f : 0.90f
            );
        }

        if (finisher)
        {
            for (int p = 0; p < 6; p++)
            {
                Vector2 pVel =
                    Main.rand.NextVector2Circular(4f, 4f)
                    - Vector2.UnitY * Main.rand.NextFloat(1f, 2.5f);
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    owner,
                    center,
                    pVel,
                    new Color(245, 30, 55, 220),
                    0.85f
                );
            }
        }
    }

    internal static void TriggerSureHitSwingJuice(Vector2 origin, Vector2 aimDir)
    {
        if (Main.dedServ)
            return;

        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Small,
            origin,
            aimDir,
            traumaCap: 0.25f,
            allowZoom: false
        );
    }

    internal static void TriggerRailExecutionJuice(Vector2 hitPos, Vector2 aimDir)
    {
        if (Main.dedServ)
            return;

        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Medium,
            hitPos,
            aimDir,
            traumaCap: 0.58f,
            allowZoom: false,
            hitStopOverride: 4
        );
    }
}
