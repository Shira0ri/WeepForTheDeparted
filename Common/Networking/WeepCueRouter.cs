using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

internal enum WeepCueId : byte
{
    DomainOpen = 1,
    DomainClose = 2,
    DomainFinish = 3,
    UltCast = 4,
    UltUnsheath = 5,
    UltReady = 6,
    UltWindup = 7,
    UltPreemptiveHit = 8,
    UltRainblade = 9,
    UltResurge = 10,
    UltSheath = 11,
    UltSheathClick = 12,
    UltSnap = 13,
    CloneSyncSlash = 14,
    CloneSyncRupture = 15,
    KnotTransferBeam = 16,
    RedOniMilestone = 18,
    FleetingStepTrigger = 19,
    DashSprint = 20,
    SlashHit = 22,
    CycleSlashHit = 23,
    ThunderCoreStrike = 24,
    DreamGain = 25,
    CritFeedback = 28,
    UltKatanaVariant = 29,
    PassiveDreamTick = 31,
    CycleSlashWhoosh = 32,
    DomainEchoDetonate = 33,
    OctoboltRiftImpact = 34,
}

internal static class WeepCueRouter
{
    internal static void Emit(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        uint cast = 0,
        byte variant = 0,
        int value = 0,
        ushort target = ushort.MaxValue,
        uint targetGeneration = 0
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            DomainNet.SendCue(
                caster,
                cue,
                position,
                cast,
                variant,
                value,
                target,
                targetGeneration
            );
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            PlayCue(cue, position, variant);
    }

    internal static void PlayCue(WeepCueId cue, Vector2 position, byte variant = 0)
    {
        if (Main.dedServ)
            return;

        if (TryPlayDomainCue(cue, position))
            return;
        if (TryPlayUltimateCue(cue, position, variant))
            return;
        PlayCombatCue(cue, position, variant);
    }

    private static bool TryPlayDomainCue(WeepCueId cue, Vector2 position)
    {
        switch (cue)
        {
            case WeepCueId.DomainOpen:
            case WeepCueId.UltCast:
                PlaySound(SoundID.Item29, -0.3f, 0.95f, position);
                PlaySound(SoundID.Item4, -0.2f, 0.9f, position);
                return true;
            case WeepCueId.DomainClose:
                PlaySound(SoundID.Item29, 0.4f, 0.85f, position);
                return true;
            case WeepCueId.DomainFinish:
                PlaySound(SoundID.Unlock, -0.1f, 0.7f, position);
                PlaySound(SoundID.Item37, 0.35f, 0.65f, position);
                return true;
            case WeepCueId.DomainEchoDetonate:
                PlaySound(SoundID.Item71, -0.35f, 0.75f, position);
                return true;
            default:
                return false;
        }
    }

    private static bool TryPlayUltimateCue(WeepCueId cue, Vector2 position, byte variant)
    {
        switch (cue)
        {
            case WeepCueId.UltUnsheath:
                SoundEngine.PlaySound(WeepSound.AcheronUnsheath, position);
                PlaySound(SoundID.Item37, 0.35f, 1f, position);
                return true;
            case WeepCueId.UltReady:
                PlaySound(SoundID.Item30, 0.35f, 1f, position);
                return true;
            case WeepCueId.UltWindup:
                SoundEngine.PlaySound(WeepSound.AcheronWindup, position);
                PlaySound(SoundID.Item71, -0.25f, 0.65f, position);
                return true;
            case WeepCueId.UltPreemptiveHit:
                PlaySound(WeepSound.KatanaHit, 0.22f + variant * 0.08f, 0.72f, position);
                PlaySound(SoundID.Item71, 0.5f, 0.55f, position);
                return true;
            case WeepCueId.UltRainblade:
                PlayRainbladeCue(position, variant);
                return true;
            case WeepCueId.UltResurge:
                SoundEngine.PlaySound(WeepSound.AcheronResurge, position);
                PlaySound(SoundID.Item14, -0.5f, 1f, position);
                return true;
            case WeepCueId.UltSheath:
                SoundEngine.PlaySound(WeepSound.AcheronSheath, position);
                return true;
            case WeepCueId.UltSheathClick:
                PlaySound(SoundID.Unlock, 0.2f, 0.85f, position);
                PlaySound(SoundID.Item37, 0.45f, 1f, position);
                return true;
            case WeepCueId.UltSnap:
                PlaySound(SoundID.Item71, -0.15f, 1f, position);
                PlaySound(WeepSound.KatanaHitB, -0.2f, 1f, position);
                return true;
            case WeepCueId.UltKatanaVariant:
                PlayKatanaVariantCue(position, variant);
                return true;
            default:
                return false;
        }
    }

    private static void PlayRainbladeCue(Vector2 position, byte variant)
    {
        SoundStyle rainbladeSound = variant switch
        {
            1 => WeepSound.AcheronSlash1,
            2 => WeepSound.AcheronSlash2,
            _ => WeepSound.AcheronSlash3,
        };
        SoundEngine.PlaySound(rainbladeSound, position);
        PlaySound(SoundID.Item37, 0.18f * variant, 0.85f, position);
    }

    private static void PlayKatanaVariantCue(Vector2 position, byte variant)
    {
        SoundStyle katanaSound = variant switch
        {
            0 => WeepSound.KatanaA,
            1 => WeepSound.KatanaB,
            _ => SoundID.Item29,
        };
        SoundEngine.PlaySound(katanaSound, position);
    }

    private static void PlayCombatCue(WeepCueId cue, Vector2 position, byte variant)
    {
        switch (cue)
        {
            case WeepCueId.CloneSyncSlash:
                PlaySound(SoundID.Item71, 0.35f, 0.75f, position);
                break;
            case WeepCueId.CloneSyncRupture:
                PlaySound(WeepSound.KatanaHitB, 0.1f, 0.95f, position);
                break;
            case WeepCueId.FleetingStepTrigger:
                PlaySound(SoundID.Item29, 0.65f, 0.7f, position);
                break;
            case WeepCueId.DashSprint:
                PlaySound(WeepSound.KatanaSprint, 0.05f, 0.85f, position);
                break;
            case WeepCueId.SlashHit:
                if (variant == 3)
                    SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = -0.10f }, position);
                else
                    SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f }, position);
                break;
            case WeepCueId.CycleSlashHit:
                PlaySound(WeepSound.KatanaHit, 0.02f, 0.5f, position);
                break;
            case WeepCueId.ThunderCoreStrike:
                PlaySound(SoundID.Item122, 0.15f, 0.80f, position);
                PlaySound(SoundID.Thunder, 0.35f, 0.42f, position);
                break;
            case WeepCueId.DreamGain:
                PlaySound(SoundID.Item29, 0.5f, 0.95f, position);
                break;
            case WeepCueId.PassiveDreamTick:
                PlaySound(SoundID.Item29, 0.3f, 0.35f, position);
                break;
            case WeepCueId.CycleSlashWhoosh:
                PlaySound(SoundID.Item71, -0.05f + 0.014f * variant, 0.55f, position);
                break;
            case WeepCueId.OctoboltRiftImpact:
                PlaySound(WeepSound.KatanaHitB, -0.10f + 0.06f * variant, 0.85f, position);
                PlaySound(SoundID.Item122, 0.25f, 0.70f, position);
                if (variant >= 3)
                    PlaySound(SoundID.Thunder, 0.45f, 0.35f, position);
                break;
        }
    }

    private static void PlaySound(SoundStyle style, float pitch, float volume, Vector2 position) =>
        SoundEngine.PlaySound(style with { Pitch = pitch, Volume = volume }, position);
}
