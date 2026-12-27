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
using WeepForTheDeparted.Common.Visuals.Ult3D;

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

    internal static byte EncodeResurgeFacingVariant(int facingDir) =>
        facingDir < 0 ? (byte)1 : (byte)0;

    internal static int DecodeResurgeFacingVariant(byte variant) => variant == 1 ? -1 : 1;

    private void BeginSinglePlayerFracture(Vector2 position, NPC? target)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Owner == null)
            return;
        finisherFocal = position;
        ScreenBreakFinisherSystem.BeginFracture(
            Owner.whoAmI,
            position,
            target == null ? ushort.MaxValue : (ushort)target.whoAmI,
            target?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
            LockedFacingDir
        );
    }

    private void UpdateFinisherProgress()
    {
        if (Owner == null || Main.dedServ)
            return;
        float progress = isSheathing
            ? MathHelper.Clamp(sheathTimer / (float)Math.Max(1, SheathSlideDuration), 0f, 1f)
            : 0f;
        ScreenBreakFinisherSystem.UpdateProgress(
            Owner.whoAmI,
            progress,
            ResolveFinisherFocal(),
            IsFastUltimateEnabled
        );
        TryReleaseHiddenFinisherCamera();
    }

    private void TryReleaseHiddenFinisherCamera()
    {
        if (
            hiddenCameraReleased
            || Owner == null
            || Main.dedServ
            || Owner.whoAmI != Main.myPlayer
            || ScreenBreakFinisherSystem.IsClassicSheathEnabled()
            || !ScreenBreakFinisherSystem.IsCrimsonOpaqueFor(Owner.whoAmI)
        )
            return;
        hiddenCameraReleased = true;
        Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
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
            if (
                !hiddenCameraReleased
                && Owner.whoAmI == Main.myPlayer
                && !ScreenBreakFinisherSystem.IsClassicSheathEnabled()
                && ScreenBreakFinisherSystem.IsPresentingFor(Owner.whoAmI)
            )
            {
                hiddenCameraReleased = true;
                Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
            }
            ScreenBreakFinisherSystem.TriggerDetonation(Owner.whoAmI, ResolveFinisherFocal());
            ShatterPersistentSeams();
            SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 220f, 26, 0.85f, true);
        }
        else if (
            cueId is WeepCueId.UltPreemptiveHit or WeepCueId.UltRainblade or WeepCueId.UltResurge
        )
        {
            BeginCueFracture(cueId, variant, position, target, generation);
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
        if (cue == WeepCueId.UltResurge)
        {
            Owner!.GetModPlayer<NaughtPlayer>().HoldUltCamera();
            return;
        }
        NaughtPlayer naught = Owner!.GetModPlayer<NaughtPlayer>();
        naught.AddUltCameraRecoil(
            new Vector2(LockedFacingDir * (cue == WeepCueId.UltPreemptiveHit ? 4.5f : 14f), 2f)
        );
        float zoomPunch = cue switch
        {
            WeepCueId.UltPreemptiveHit => -0.08f,
            _ => -0.28f,
        };
        naught.PunchUltCameraZoom(zoomPunch);
    }

    private void BeginCueFracture(
        WeepCueId cue,
        byte variant,
        Vector2 position,
        ushort target,
        uint generation
    )
    {
        if (cue != WeepCueId.UltResurge || Owner == null)
            return;
        finisherFocal = position;
        ScreenBreakFinisherSystem.BeginFracture(
            Owner.whoAmI,
            position,
            target,
            generation,
            DecodeResurgeFacingVariant(variant)
        );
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
        if (cue != WeepCueId.UltRainblade)
            return;
        RainbladeFlowerSystem.SpawnFromRainbladeImpact(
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
        float zoom =
            cue == WeepCueId.UltResurge && !Main.dedServ
                ? MathF.Max(Main.GameViewMatrix?.Zoom.X ?? 1f, 0.5f)
                : 1f;
        Vector2 seamCenter;
        float seamAngle;
        if (cue == WeepCueId.UltResurge)
        {
            (seamCenter, seamAngle) = ResolveResurgeImpactSeam(variant, position, ref zoom);
        }
        else
        {
            seamCenter = position;
            seamAngle = angle;
        }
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
                HalfLength = MathF.Max(Main.screenWidth, 960) * halfLengthScale / zoom,
                HalfWidth = halfWidth / zoom,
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
                suppressPetals: cue == WeepCueId.UltRainblade
                    && RainbladeFlowerSystem.ShouldCreate(target)
            );
    }

    private (Vector2 SeamCenter, float SeamAngle) ResolveResurgeImpactSeam(
        byte variant,
        Vector2 position,
        ref float zoom
    )
    {
        int resurgeFacing = DecodeResurgeFacingVariant(variant);
        bool projectFromViewport =
            Owner != null
            && (
                Owner.whoAmI == Main.myPlayer
                || ScreenBreakFinisherSystem.IsPresentingFor(Owner.whoAmI)
            );
        if (!projectFromViewport)
            return (position, ScreenBreakFinisherSystem.GetSeamAngle(resurgeFacing));

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        NaughtPlayer? np =
            Owner!.whoAmI == Main.myPlayer ? Owner.GetModPlayer<NaughtPlayer>() : null;
        Matrix viewTransform = ResolveResurgeViewTransform(np, screenSize, out float resolvedZoom);
        Vector2 screenOrigin = np is { UltCameraLocked: true }
            ? np.UltLockedScreenPos
            : Main.screenPosition;
        zoom = resolvedZoom;
        return ScreenBreakFinisherSystem.GetResurgeSeamWorld(
            screenOrigin,
            screenSize,
            viewTransform,
            resurgeFacing,
            position
        );
    }
}
