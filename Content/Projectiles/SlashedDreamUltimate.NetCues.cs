using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void Cue(WeepCueId cue, byte variant = 0)
    {
        if (Owner is not { } owner)
            return;
        WeepCueRouter.Emit(owner.GetModPlayer<NaughtPlayer>(), cue, owner.Center, CastId, variant);
    }

    private Vector2 finisherFocal;

    private Vector2 ResolveFinisherFocal() =>
        finisherFocal != Vector2.Zero ? finisherFocal : UltOrigin;

    internal static void ApplyDomainFlashPulse(float anomalyPulse, float negativeFlash)
    {
        NihilityDomainSystem.AnomalyPulse = MathF.Max(
            NihilityDomainSystem.AnomalyPulse,
            anomalyPulse
        );
        NihilityDomainSystem.NegativeFlash = MathF.Max(
            NihilityDomainSystem.NegativeFlash,
            negativeFlash
        );
    }

    private void BeginSinglePlayerFracture(Vector2 position, NPC? target)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Owner == null)
            return;
        finisherFocal = position;
        ScreenBreakFinisherSystem.BeginFracture(
            Owner.whoAmI,
            position,
            target == null ? ushort.MaxValue : (ushort)target.whoAmI,
            target?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0
        );
    }

    private void UpdateFinisherProgress()
    {
        if (Owner == null || Main.dedServ)
            return;
        float progress = isSheathing
            ? MathHelper.Clamp(sheathTimer / (float)SheathSlideDuration, 0f, 1f)
            : 0f;
        ScreenBreakFinisherSystem.UpdateProgress(
            Owner.whoAmI,
            progress,
            ResolveFinisherFocal(),
            IsFastUltimateEnabled
        );
    }

    private void SendImpact(
        WeepCueId cue,
        byte variant,
        Vector2 position,
        NPC? target,
        int value = 0
    )
    {
        if (Main.netMode == NetmodeID.Server && Owner != null)
            WeepCueRouter.Emit(
                Owner.GetModPlayer<NaughtPlayer>(),
                cue,
                position,
                CastId,
                variant,
                value: value,
                target: target == null ? ushort.MaxValue : (ushort)target.whoAmI,
                targetGeneration: target?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
                impactSize: target == null ? Vector2.Zero : new Vector2(target.width, target.height)
            );
    }

    internal void PresentImpact(
        byte cue,
        byte variant,
        Vector2 position,
        ushort target,
        uint generation,
        Vector2 impactSize,
        int value = 0,
        bool cameraFeedback = true
    )
    {
        if (Owner == null || !(DomainNet.CanPresent(Owner) || Owner.whoAmI == Main.myPlayer))
            return;

        var cueId = (WeepCueId)cue;
        float angle = (cueId, variant) switch
        {
            (WeepCueId.UltPreemptiveHit, 1) => MathHelper.ToRadians(
                LockedFacingDir > 0 ? 8f : 172f
            ),
            (WeepCueId.UltPreemptiveHit, 2) => MathHelper.ToRadians(
                LockedFacingDir > 0 ? 26f : 154f
            ),
            (WeepCueId.UltRainblade, 1) => LockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f,
            (WeepCueId.UltRainblade, 2) => MathHelper.ToRadians(-146f),
            (WeepCueId.UltRainblade, 3) => MathHelper.ToRadians(34f),
            (WeepCueId.UltResurge, _) => MathHelper.Pi,
            _ => 0f,
        };

        if (cueId == WeepCueId.UltSnap)
        {
            ScreenBreakFinisherSystem.TriggerDetonation(Owner.whoAmI, ResolveFinisherFocal());
            ShatterPersistentSeams();
            SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 220f, 26, 0.85f, true);
        }
        else if (
            cueId is WeepCueId.UltPreemptiveHit or WeepCueId.UltRainblade or WeepCueId.UltResurge
        )
        {
            BeginCueFracture(cueId, position, target, generation);
            PresentCleaveImpact(cueId, variant, position, target, angle);
            PresentRainbladeFlowerCue(
                cueId,
                variant,
                position,
                target,
                generation,
                impactSize,
                angle,
                value
            );
        }

        float anomalyPulse = cueId switch
        {
            WeepCueId.UltPreemptiveHit => 0.36f,
            WeepCueId.UltSnap => 0.85f,
            _ => 1f,
        };
        float rainbladeFlash = variant == 3 ? 0.50f : 0.38f;
        float negativeFlash = cueId switch
        {
            WeepCueId.UltResurge => 1f,
            WeepCueId.UltRainblade => rainbladeFlash,
            _ => 0f,
        };
        ApplyDomainFlashPulse(anomalyPulse, negativeFlash);
        if (cameraFeedback && Owner.whoAmI == Main.myPlayer)
            PresentImpactCamera(cueId);
    }

    private void PresentImpactCamera(WeepCueId cue)
    {
        NaughtPlayer naught = Owner!.GetModPlayer<NaughtPlayer>();
        naught.AddUltCameraRecoil(
            new Vector2(LockedFacingDir * (cue == WeepCueId.UltPreemptiveHit ? 4.5f : 14f), 2f)
        );
        float zoomPunch = cue switch
        {
            WeepCueId.UltResurge => -0.56f,
            WeepCueId.UltPreemptiveHit => -0.08f,
            _ => -0.28f,
        };
        naught.PunchUltCameraZoom(zoomPunch);
    }

    private void BeginCueFracture(WeepCueId cue, Vector2 position, ushort target, uint generation)
    {
        if (cue != WeepCueId.UltResurge || Owner == null)
            return;
        finisherFocal = position;
        ScreenBreakFinisherSystem.BeginFracture(Owner.whoAmI, position, target, generation);
    }

    private void PresentRainbladeFlowerCue(
        WeepCueId cue,
        byte variant,
        Vector2 position,
        ushort target,
        uint generation,
        Vector2 impactSize,
        float angle,
        int value
    )
    {
        if (Owner == null)
            return;
        float durationScale =
            value > 0
                ? ComputeFlowerDurationScale(value)
                : ComputeFlowerDurationScale(
                    RainbladeFlowerScaledTotalTicks(Owner.GetModPlayer<NaughtPlayer>())
                );
        RainbladeFlowerSystem.SpawnFromImpactCue(
            (byte)cue,
            variant,
            Owner.whoAmI,
            position,
            target,
            generation,
            impactSize,
            angle,
            durationScale
        );
    }

    private void PresentCleaveImpact(
        WeepCueId cue,
        byte variant,
        Vector2 position,
        ushort target,
        float angle
    )
    {
        float halfLengthScale = cue switch
        {
            WeepCueId.UltPreemptiveHit => 0.42f,
            WeepCueId.UltRainblade => 0.72f,
            _ => 0.95f,
        };
        float rainbladeHalfWidth = variant == 3 ? 28f : 18f;
        float halfWidth = cue switch
        {
            WeepCueId.UltPreemptiveHit => 8.5f,
            WeepCueId.UltRainblade => rainbladeHalfWidth,
            _ => 52f,
        };
        bool persistResurgeSeam =
            cue == WeepCueId.UltResurge && ScreenBreakFinisherSystem.IsClassicSheathEnabled();
        Vector2 seamCenter =
            cue == WeepCueId.UltResurge && Main.screenWidth > 0 && Main.screenHeight > 0
                ? Main.screenPosition
                    + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f)
                : position;
        float seamAngle = cue == WeepCueId.UltResurge ? MathHelper.ToRadians(-11.5f) : angle;
        int maxAge = cue switch
        {
            WeepCueId.UltPreemptiveHit => 20,
            WeepCueId.UltRainblade => 44,
            _ => persistResurgeSeam ? 240 : 32,
        };
        ActiveSeams.Add(
            new UltCleaveSeam3D
            {
                WorldCenter = seamCenter,
                Angle = seamAngle,
                HalfLength = Main.screenWidth * halfLengthScale,
                HalfWidth = halfWidth,
                Seed = variant * 0.23f,
                MaxAge = maxAge,
                PersistUntilSnap = persistResurgeSeam,
            }
        );
        if (cue == WeepCueId.UltPreemptiveHit)
            SpawnPreemptiveImpactVisuals(CasterProjectile.Slot(Projectile), position, angle);
        else
            SpawnImpactVisuals(
                CasterProjectile.Slot(Projectile),
                position,
                cue == WeepCueId.UltResurge,
                suppressPetals: RainbladeFlowerSystem.ShouldCreate((byte)cue, target)
            );
    }
}
