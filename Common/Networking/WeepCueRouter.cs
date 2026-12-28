using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class WeepCueRouter
{
    private static Action<IEntitySource, Vector2, int>? transferBeamSpawner;

    internal static void RegisterTransferBeamSpawner(
        Action<IEntitySource, Vector2, int>? spawner
    ) => transferBeamSpawner = spawner;

    internal static void EmitTransferBeam(NaughtPlayer caster, Vector2 origin, NPC target)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            transferBeamSpawner?.Invoke(caster.Player.GetSource_FromThis(), origin, target.whoAmI);
        else
            EmitTargeted(caster, WeepCueId.KnotTransferBeam, origin, WeepCueTarget.FromNpc(target));
    }

    internal static void Emit(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        byte variant = 0,
        int value = 0,
        float? escalation = null
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendCue(caster, cue, position, cast: 0, variant, value, WeepCueTarget.None);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            PlayCue(cue, position, variant, escalation);
    }

    internal static void EmitCast(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        uint cast,
        byte variant = 0
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendCue(caster, cue, position, cast, variant, value: 0, WeepCueTarget.None);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            PlayCue(cue, position, variant);
    }

    internal static void EmitTargeted(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        WeepCueTarget target,
        byte variant = 0,
        int value = 0,
        uint cast = 0
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendCue(caster, cue, position, cast, variant, value, target);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            PlayCue(cue, position, variant);
    }

    internal static void PlayCue(
        WeepCueId cue,
        Vector2 position,
        byte variant = 0,
        float? escalation = null
    )
    {
        if (Main.dedServ)
            return;

        if (TryPlayDomainCue(cue, position))
            return;
        if (TryPlayUltimateCue(cue, position, variant))
            return;
        PlayCombatCue(cue, position, variant, escalation);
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
                if (ScreenBreakFinisherSystem.IsClassicSheathEnabled())
                    SoundEngine.PlaySound(WeepSound.AcheronSheath, position);
                else
                {
                    PlaySound(SoundID.Shatter, 0f, 1f, position);
                    PlaySound(SoundID.Item27, 0f, 1f, position);
                }
                return true;
            case WeepCueId.UltSheathClick:
                if (ScreenBreakFinisherSystem.IsClassicSheathEnabled())
                {
                    PlaySound(SoundID.Unlock, 0.2f, 0.85f, position);
                    PlaySound(SoundID.Item37, 0.45f, 1f, position);
                }
                else
                {
                    PlaySound(SoundID.Item27, 0f, 1f, position);
                    PlaySound(SoundID.Item29, 0f, 1f, position);
                }
                return true;
            case WeepCueId.UltSnap:
                PlaySound(SoundID.Item71, -0.15f, 1f, position);
                PlaySound(WeepSound.KatanaHitB, -0.2f, 1f, position);
                return true;
            case WeepCueId.UltKatanaVariant:
                PlayKatanaVariantCue(position, variant);
                return true;
            case WeepCueId.UltRainblade3Audio:
                PlaySound(SoundID.Item30, 0.45f, 0.75f, position);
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

    private static void PlayCombatCue(
        WeepCueId cue,
        Vector2 position,
        byte variant,
        float? escalation
    )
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
            case WeepCueId.CycleSlashWhoosh:
            case WeepCueId.DashHit:
                SoundEngine.PlaySound(GetAuthoredCombatSound(cue, variant, escalation), position);
                break;
            case WeepCueId.ThunderCoreStrike:
                SoundEngine.PlaySound(GetAuthoredCombatSound(cue, variant, escalation), position);
                PlaySound(SoundID.Thunder, 0.35f, 0.42f, position);
                break;
            case WeepCueId.DreamGain:
                PlaySound(SoundID.Item29, 0.5f, 0.95f, position);
                break;
            case WeepCueId.PassiveDreamTick:
                PlaySound(SoundID.Item29, 0.3f, 0.35f, position);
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
