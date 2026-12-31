using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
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
        WeepCueRouter.EmitCast(
            owner.GetModPlayer<NaughtPlayer>(),
            cue,
            owner.Center,
            CastId,
            variant
        );
    }

    private Vector2 finisherFocal;

    private Vector2 ResolveFinisherFocal() =>
        finisherFocal != Vector2.Zero ? finisherFocal : UltOrigin;

    internal static void ApplyDomainFlashPulse(float anomalyPulse, float negativeFlash) =>
        UltimateFinisherBridge.ApplyDomainFlashPulse(anomalyPulse, negativeFlash);

    internal static byte EncodeResurgeFacingVariant(int facingDir) =>
        facingDir < 0 ? (byte)1 : (byte)0;

    internal static int DecodeResurgeFacingVariant(byte variant) => variant == 1 ? -1 : 1;

    private void SendImpact(
        WeepCueId cue,
        byte variant,
        Vector2 position,
        NPC? target,
        int value = 0
    )
    {
        if (Main.netMode == NetmodeID.Server && Owner != null)
            WeepCueRouter.EmitTargeted(
                Owner.GetModPlayer<NaughtPlayer>(),
                cue,
                position,
                WeepCueTarget.FromNpc(target, includeSize: true),
                variant: variant,
                value: value,
                cast: CastId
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
        float angle = UltimateStrikePlanner.ResolveImpactCueAngle(cueId, variant, LockedFacingDir);

        if (cueId == WeepCueId.UltSnap)
        {
            bool releaseHiddenCamera = UltimateFinisherBridge.PresentFinisherDetonation(
                Scene,
                Owner.whoAmI,
                ResolveFinisherFocal(),
                SafeFrameOrigin,
                LockedFacingDir,
                WaterPlaneU,
                triggerScreenBreakDetonation: true
            );
            if (releaseHiddenCamera && !hiddenCameraReleased && Owner.whoAmI == Main.myPlayer)
            {
                hiddenCameraReleased = true;
                Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
            }
        }
        else if (cueId == WeepCueId.UltPreemptiveHit)
        {
            PresentPreemptiveCueImpact(variant, position, angle);
        }
        else if (cueId == WeepCueId.UltRainblade)
        {
            float durationScale =
                value > 0
                    ? ComputeFlowerDurationScale(value)
                    : ComputeFlowerDurationScale(
                        RainbladeFlowerScaledTotalTicks(Owner.GetModPlayer<NaughtPlayer>())
                    );
            UltimateFinisherBridge.PresentRainbladeImpact(
                new UltimateFinisherBridge.RainbladeImpactEvent
                {
                    Scene = Scene,
                    OwnerSlot = Owner.whoAmI,
                    Variant = variant,
                    Position = position,
                    Angle = angle,
                    Target = target,
                    TargetGeneration = generation,
                    TargetSize = impactSize,
                    FlowerDurationScale = durationScale,
                }
            );
        }
        else if (cueId == WeepCueId.UltResurge)
        {
            PresentResurgeCueImpact(variant, position, target, generation);
        }

        var (anomalyPulse, negativeFlash) = UltimateStrikePlanner.ResolveImpactCuePulses(
            cueId,
            variant
        );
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
        float zoomPunch = cue == WeepCueId.UltPreemptiveHit ? -0.08f : -0.28f;
        naught.PunchUltCameraZoom(zoomPunch);
    }

    private void PresentPreemptiveCueImpact(byte variant, Vector2 position, float angle)
    {
        UltimateChoreoState.AddSeam(
            Scene,
            position,
            angle,
            MathF.Max(Main.screenWidth, 960) * 0.42f,
            8.5f,
            variant * 0.23f,
            20,
            persistUntilSnap: false
        );
        UltimateVfxPresenter.SpawnPreemptiveImpactVisuals(
            CasterProjectile.Slot(Projectile),
            position,
            angle
        );
    }

    private void PresentResurgeCueImpact(
        byte variant,
        Vector2 position,
        ushort target,
        uint generation
    )
    {
        if (Owner == null)
            return;

        finisherFocal = position;
        int resurgeFacing = DecodeResurgeFacingVariant(variant);
        bool isLocalOwner = Owner.whoAmI == Main.myPlayer;
        NaughtPlayer? np = isLocalOwner ? Owner.GetModPlayer<NaughtPlayer>() : null;
        Vector2 screenOrigin = np is { UltCameraLocked: true }
            ? np.UltLockedScreenPos
            : Main.screenPosition;
        UltimateFinisherBridge.PresentResurgeImpact(
            new UltimateFinisherBridge.ResurgeImpactEvent
            {
                Scene = Scene,
                OwnerSlot = Owner.whoAmI,
                FocalPosition = position,
                ImpactPosition = position,
                ScreenOrigin = screenOrigin,
                ScreenSize = new Vector2(Main.screenWidth, Main.screenHeight),
                AppliedZoom = np?.UltCameraAppliedZoom,
                SeamSeed = variant * 0.23f,
                Target = target,
                TargetGeneration = generation,
                FacingDir = resurgeFacing,
                BeginFracture = true,
                ProjectFromViewport = isLocalOwner,
                ProjectWhenPresenting = true,
            }
        );
    }
}
