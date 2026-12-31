using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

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

    private void PlayWindupSounds() => Cue(WeepCueId.UltWindup);

    private void StartUltMusic() => UltimateCuePresenter.StartUltMusic(OwnerSlot, CastId);

    private void SyncFinisherAndMusic(bool canPresent, bool syncMusic)
    {
        if (Owner == null || Main.dedServ)
            return;

        int fadeTicks = Math.Max(
            1,
            Math.Min(ScaleUltTicks(UltMusicFadeOutTicks, minTicks: 1), SheathSlideDuration)
        );
        bool shouldReleaseHiddenCamera = cuePresenter.SyncFinisherAndMusic(
            OwnerSlot,
            CastId,
            canPresent,
            syncMusic,
            Timer,
            UnsheathDuration,
            isSheathing,
            sheathTimer,
            SheathSlideDuration,
            fadeTicks,
            UltOrigin,
            IsFastUltimateEnabled
        );
        if (
            shouldReleaseHiddenCamera
            && !cameraDirector.HiddenCameraReleased
            && Owner.whoAmI == Main.myPlayer
        )
        {
            cameraDirector.HiddenCameraReleased = true;
            Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
        }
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

        bool isLocalOwner = Owner.whoAmI == Main.myPlayer;
        NaughtPlayer? np = isLocalOwner ? Owner.GetModPlayer<NaughtPlayer>() : null;
        var req = new UltimateCuePresenter.ImpactRequest(
            Scene: Scene,
            OwnerSlot: Owner.whoAmI,
            IsLocalOwner: isLocalOwner,
            UltOrigin: UltOrigin,
            SafeFrameOrigin: SafeFrameOrigin,
            LockedFacingDir: LockedFacingDir,
            WaterPlaneU: WaterPlaneU,
            Cue: cue,
            Variant: variant,
            Position: position,
            Target: target,
            Generation: generation,
            ImpactSize: impactSize,
            Value: value,
            CameraFeedback: cameraFeedback,
            HiddenCameraReleased: cameraDirector.HiddenCameraReleased,
            AppliedZoom: np?.UltCameraAppliedZoom,
            CameraLocked: np is { UltCameraLocked: true },
            LockedScreenPos: np is { UltCameraLocked: true }
                ? np.UltLockedScreenPos
                : Main.screenPosition
        );
        var host = new UltimateCuePresenter.ImpactHost(
            GetRainbladeFlowerTotalTicks: () =>
                RainbladeFlowerScaledTotalTicks(Owner.GetModPlayer<NaughtPlayer>()),
            ReleaseHiddenCamera: () =>
            {
                cameraDirector.HiddenCameraReleased = true;
                Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
            },
            HoldCamera: () => Owner.GetModPlayer<NaughtPlayer>().HoldUltCamera(),
            AddCameraRecoil: recoil =>
                Owner.GetModPlayer<NaughtPlayer>().AddUltCameraRecoil(recoil),
            PunchCameraZoom: zoom => Owner.GetModPlayer<NaughtPlayer>().PunchUltCameraZoom(zoom)
        );
        cuePresenter.PresentImpact(in req, in host);
    }
}
