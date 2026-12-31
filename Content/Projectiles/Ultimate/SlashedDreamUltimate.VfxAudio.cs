using System;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void PlayWindupSounds() => Cue(WeepCueId.UltWindup);

    private void StartUltMusic() => UltimateFinisherBridge.StartUltMusic(OwnerSlot, CastId);

    private void SyncFinisherAndMusic(bool canPresent, bool syncMusic)
    {
        if (Owner == null || Main.dedServ)
            return;

        int fadeTicks = Math.Max(
            1,
            Math.Min(ScaleUltTicks(UltMusicFadeOutTicks, minTicks: 1), SheathSlideDuration)
        );
        var input = new UltimateFinisherBridge.FinisherMusicSyncInput
        {
            OwnerSlot = OwnerSlot,
            CastId = CastId,
            CanPresent = canPresent,
            SyncMusic = syncMusic,
            Timer = Timer,
            UnsheathDuration = UnsheathDuration,
            IsSheathing = isSheathing,
            SheathTimer = sheathTimer,
            SheathSlideDuration = SheathSlideDuration,
            MusicFadeTicks = fadeTicks,
            FinisherFocal = ResolveFinisherFocal(),
            IsFastUltimate = IsFastUltimateEnabled,
        };
        bool shouldReleaseHiddenCamera = UltimateFinisherBridge.SyncFinisherAndMusic(
            in input,
            ref musicStartedForAudience
        );
        if (shouldReleaseHiddenCamera && !hiddenCameraReleased && Owner.whoAmI == Main.myPlayer)
        {
            hiddenCameraReleased = true;
            Owner.GetModPlayer<NaughtPlayer>().ReleaseUltCamera(immediate: true);
        }
    }
}
