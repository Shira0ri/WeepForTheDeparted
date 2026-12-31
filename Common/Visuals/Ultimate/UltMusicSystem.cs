using System;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class UltMusicSystem : ModSystem
{
    private static SlotId activeSlot = SlotId.Invalid;
    private static int activeOwnerSlot = -1;
    private static uint activeCastId;
    private static float currentFade = 1f;

    internal static int ActiveOwnerSlot => activeOwnerSlot;
    internal static uint ActiveCastId => activeCastId;

    internal static bool ShouldClaim(int currentOwner, int candidateOwner)
    {
        if (currentOwner < 0)
            return true;
        if (currentOwner == candidateOwner)
            return true;
        return candidateOwner == Main.myPlayer && currentOwner != Main.myPlayer;
    }

    internal static void StartOrClaim(int ownerSlot, uint castId)
    {
        if (Main.dedServ)
            return;
        if (!ShouldClaim(activeOwnerSlot, ownerSlot))
            return;

        StopAll();
        activeOwnerSlot = ownerSlot;
        activeCastId = castId;
        currentFade = 1f;
        activeSlot = SoundEngine.PlaySound(WeepSound.AcheronUltMusic);
        if (!activeSlot.IsValid)
        {
            activeOwnerSlot = -1;
            activeCastId = 0;
        }
    }

    internal static void Update(int ownerSlot, uint castId, bool isSheathing, int fadeTicks)
    {
        if (Main.dedServ || ownerSlot != activeOwnerSlot || castId != activeCastId)
            return;

        if (!activeSlot.IsValid)
        {
            activeOwnerSlot = -1;
            activeCastId = 0;
            return;
        }

        if (
            !SoundEngine.TryGetActiveSound(activeSlot, out ActiveSound? activeSound)
            || activeSound == null
        )
        {
            activeSlot = SlotId.Invalid;
            activeOwnerSlot = -1;
            activeCastId = 0;
            return;
        }

        if (isSheathing)
        {
            int safeFadeTicks = Math.Max(1, fadeTicks);
            currentFade = Math.Max(0f, currentFade - 1f / safeFadeTicks);
            if (currentFade <= 0f)
            {
                activeSound.Stop();
                activeSlot = SlotId.Invalid;
                activeOwnerSlot = -1;
                activeCastId = 0;
                return;
            }
            activeSound.Volume = WeepSound.AcheronUltMusic.Volume * currentFade;
        }
    }

    internal static void StopForOwner(int ownerSlot, uint castId)
    {
        if (ownerSlot != activeOwnerSlot)
            return;
        if (castId != 0 && activeCastId != 0 && castId != activeCastId)
            return;
        StopAll();
    }

    internal static void StopAll()
    {
        if (
            !Main.dedServ
            && activeSlot.IsValid
            && SoundEngine.TryGetActiveSound(activeSlot, out ActiveSound? activeSound)
            && activeSound != null
        )
        {
            activeSound.Stop();
        }
        activeSlot = SlotId.Invalid;
        activeOwnerSlot = -1;
        activeCastId = 0;
        currentFade = 1f;
    }

    public override void ClearWorld() => StopAll();

    public override void OnWorldLoad() => StopAll();

    public override void OnWorldUnload() => StopAll();

    public override void Unload() => StopAll();
}
