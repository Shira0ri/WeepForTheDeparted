using System;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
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
        if (shouldReleaseHiddenCamera && !hiddenCameraReleased && Owner.whoAmI == Main.myPlayer)
        {
            hiddenCameraReleased = true;
            Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
        }
    }
}
