using System;
using System.Runtime.InteropServices;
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
    internal static readonly Vector2 BladeHiltUv = new(0.28f, 0.77f);
    internal static readonly Vector2 BladeTipUv = new(0.944f, 0.039f);
    internal static readonly Vector2 DefaultBladeDims = new(180f, 180f);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct HeldBladeLightningState(
        int OwnerSlot,
        bool ActiveDomainRed,
        bool InBurst,
        bool FlipVertically,
        float Opacity,
        float Depth,
        float Rotation,
        float DrawScale,
        Vector2 HandWorld,
        Vector2 TextureDims
    );

    internal static void ResolvePinnedBladeDrawTransform(
        Vector2 textureDims,
        float angle,
        bool flipVertical,
        out Vector2 pivot,
        out float drawRotation,
        out SpriteEffects effects
    )
    {
        pivot = BladeHiltUv * textureDims;
        Vector2 tip = BladeTipUv * textureDims;
        effects = SpriteEffects.None;
        if (flipVertical)
        {
            effects = SpriteEffects.FlipVertically;
            pivot.Y = textureDims.Y - pivot.Y;
            tip.Y = textureDims.Y - tip.Y;
        }

        drawRotation = angle - (tip - pivot).ToRotation();
    }

    internal static void ComputePinnedBladeEndpoints(
        Vector2 handWorld,
        float angle,
        float scale,
        Vector2 textureDims,
        bool flipVertical,
        out Vector2 hiltWorld,
        out Vector2 tipWorld
    )
    {
        Vector2 pivot = BladeHiltUv * textureDims;
        Vector2 tip = BladeTipUv * textureDims;
        if (flipVertical)
        {
            pivot.Y = textureDims.Y - pivot.Y;
            tip.Y = textureDims.Y - tip.Y;
        }

        Vector2 localSpan = tip - pivot;
        float drawRot = angle - localSpan.ToRotation();
        hiltWorld = handWorld;
        tipWorld = handWorld + localSpan.RotatedBy(drawRot) * scale;
    }

    internal static void TickHeldRedBladeLightning(
        in HeldBladeLightningState state,
        ref int cooldown,
        ref bool wasInBurst
    )
    {
        if (Main.dedServ || Main.gamePaused)
            return;

        if (!state.ActiveDomainRed || state.Opacity <= RedBladeLightningTuning.HeldMinOpacity)
        {
            wasInBurst = false;
            cooldown = 0;
            return;
        }

        bool burstOnset = state.InBurst && !wasInBurst;
        wasInBurst = state.InBurst;
        if (cooldown > 0)
            cooldown--;

        if (!burstOnset && cooldown > 0)
            return;

        ComputePinnedBladeEndpoints(
            state.HandWorld,
            state.Rotation,
            state.DrawScale,
            state.TextureDims,
            state.FlipVertically,
            out Vector2 hiltWorld,
            out Vector2 tipWorld
        );
        ChrysosTrailLayer layer = NaughtDomainAttackLightningPolicy.ResolveHeldBladeLayer(
            state.Depth
        );
        var style = NaughtDomainAttackLightningPolicy.CoilStyle.HeldBlade(
            state.FlipVertically ? -1f : 1f
        );
        NaughtDomainAttackLightning.SpawnBladeCoil(
            state.OwnerSlot,
            hiltWorld,
            tipWorld,
            layer,
            in style
        );
        if (burstOnset)
            SpawnRedBladeBurstSparks(state.OwnerSlot, hiltWorld, tipWorld);

        cooldown = Main.rand.Next(
            RedBladeLightningTuning.HeldCoilCooldownMin,
            RedBladeLightningTuning.HeldCoilCooldownMax + 1
        );
    }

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
        float sweepP,
        float speedMult,
        ref bool rimLightningSpawned
    )
    {
        if (Main.dedServ)
            return;

        if (
            domainRed
            && !Main.gamePaused
            && !rimLightningSpawned
            && (
                sweepP >= RedBladeLightningTuning.NormalRimTriggerSweepP
                || lt + speedMult > def.SweepFrames
            )
        )
        {
            rimLightningSpawned = true;
            NaughtDomainAttackLightning.SpawnSlashRimArc(
                owner,
                in def,
                center,
                lt,
                sweepP,
                beat == 3
            );
        }

        if (!Main.rand.NextBool(2))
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

    internal static void PresentSureHitClient(int casterSlot, Vector2 pos, byte beat = 0)
    {
        if (Main.dedServ)
            return;

        Player? caster =
            casterSlot >= 0 && casterSlot < Main.maxPlayers ? Main.player[casterSlot] : null;
        if (caster is { active: false })
            caster = null;
        bool domainRed = NaughtDomainAttackVisuals.Capture(
            casterSlot,
            caster?.MountedCenter ?? pos
        );
        for (int i = 0; i < 8; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(6f, 6f);
            Color sCol = NaughtDomainAttackVisuals.Tint(
                Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60),
                domainRed
            );
            WeepParticles.SpawnNaught<VoidSparkPrt>(casterSlot, pos, velocity, sCol, 0.90f);
        }

        if (domainRed)
        {
            Vector2 aimDir = caster is not null
                ? (pos - caster.MountedCenter).SafeNormalize(new Vector2(caster.direction, 0f))
                : Vector2.UnitX;
            SpawnDomainRedHitBurst(casterSlot, pos, finisher: beat == 3, aimDir);
        }
    }

    internal static void SpawnRedBladeBurstSparks(int owner, Vector2 hiltWorld, Vector2 tipWorld)
    {
        if (Main.dedServ || Main.gamePaused)
            return;

        Vector2 dir = (tipWorld - hiltWorld).SafeNormalize(Vector2.UnitX);
        int count = Main.rand.Next(
            RedBladeLightningTuning.HeldBurstSparkCountMin,
            RedBladeLightningTuning.HeldBurstSparkCountMax + 1
        );
        for (int i = 0; i < count; i++)
        {
            var pos = Vector2.Lerp(hiltWorld, tipWorld, Main.rand.NextFloat(0.45f, 0.96f));
            Vector2 vel =
                dir.RotatedBy(Main.rand.NextFloat(-0.65f, 0.65f))
                * Main.rand.NextFloat(
                    RedBladeLightningTuning.HeldBurstSparkMinSpeed,
                    RedBladeLightningTuning.HeldBurstSparkMaxSpeed
                );
            Color col =
                i % 2 == 0
                    ? RedBladeLightningTuning.SparkHot
                    : RedBladeLightningTuning.SparkCrimson;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                pos,
                vel,
                col,
                RedBladeLightningTuning.HeldBurstSparkScale
            );
        }
    }

    internal static void SpawnHitParticles(
        int owner,
        Vector2 center,
        bool finisher,
        bool domainRed,
        float aimAngle = 0f
    )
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

        if (domainRed)
            SpawnDomainRedHitBurst(owner, center, finisher, aimAngle.ToRotationVector2());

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

    private static void SpawnDomainRedHitBurst(
        int owner,
        Vector2 center,
        bool finisher,
        Vector2 aimDir
    )
    {
        if (Main.dedServ || Main.gamePaused)
            return;

        NaughtDomainAttackLightningPolicy.Policy policy =
            NaughtDomainAttackLightningPolicy.ReadPolicy();
        int baseDirSparks = Main.rand.Next(
            RedBladeLightningTuning.HitDirectionalSparkCountMin,
            RedBladeLightningTuning.HitDirectionalSparkCountMax + 1
        );
        int dirSparkCount = NaughtDomainAttackLightningPolicy.ResolveDirectionalHitSparkCount(
            baseDirSparks,
            in policy
        );
        Vector2 safeDir = aimDir.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < dirSparkCount; i++)
        {
            Vector2 dir = safeDir.RotatedBy(
                Main.rand.NextFloat(
                    -RedBladeLightningTuning.HitDirectionalSparkSpreadRad,
                    RedBladeLightningTuning.HitDirectionalSparkSpreadRad
                )
            );
            Vector2 vel =
                dir
                * Main.rand.NextFloat(
                    RedBladeLightningTuning.HitDirectionalSparkMinSpeed,
                    RedBladeLightningTuning.HitDirectionalSparkMaxSpeed
                );
            Color col =
                (i & 1) == 0
                    ? RedBladeLightningTuning.SparkHot
                    : RedBladeLightningTuning.SparkCrimson;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                center,
                vel,
                col,
                RedBladeLightningTuning.HitDirectionalSparkScale
            );
        }

        if (finisher)
            NaughtDomainAttackLightning.SpawnHitMicroArc(owner, center, safeDir);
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
