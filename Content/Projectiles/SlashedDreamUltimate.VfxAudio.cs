using System;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void PlayWindupSounds() => Cue(WeepCueId.UltWindup);

    private void StartUltMusic() => UltimateFinisherBridge.StartUltMusic(OwnerSlot, CastId);

    private void UpdateUltMusic()
    {
        if (Owner == null || Main.dedServ)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (!DomainNet.CanPresent(Owner))
            {
                UltimateFinisherBridge.StopUltMusic(OwnerSlot, CastId);
                musicStartedForAudience = false;
                return;
            }
            if (!musicStartedForAudience && Timer >= UnsheathDuration && !isSheathing)
            {
                musicStartedForAudience = true;
                StartUltMusic();
            }
        }

        int fadeTicks = Math.Max(
            1,
            Math.Min(ScaleUltTicks(UltMusicFadeOutTicks, minTicks: 1), SheathSlideDuration)
        );
        UltimateFinisherBridge.UpdateUltMusic(OwnerSlot, CastId, isSheathing, fadeTicks);
    }

    internal void StopUltMusic() => UltimateFinisherBridge.StopUltMusic(OwnerSlot, CastId);
}
