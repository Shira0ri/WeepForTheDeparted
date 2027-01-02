using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

/// <summary>
/// Cohesive audio playback collaborator for WeepCueRouter (Domain, Ultimate, and Combat cues).
/// </summary>
internal static class WeepCueRouterAudio
{
    internal static void Play(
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

    internal static SoundStyle GetAuthoredCombatSound(
        WeepCueId cue,
        byte variant,
        float? escalation
    )
    {
        bool singlePlayer = Main.netMode == NetmodeID.SinglePlayer;
        switch (cue)
        {
            case WeepCueId.CycleSlashWhoosh:
                float pitch =
                    variant == 16
                        ? WeepAudioTuning.CycleTraversalPitch
                        : WeepAudioTuning.CycleWhooshBasePitch
                            + WeepAudioTuning.CycleWhooshEscalationPitch
                                * escalation.GetValueOrDefault();
                float volume =
                    variant == 16
                        ? WeepAudioTuning.CycleTraversalVolume
                        : WeepAudioTuning.CycleWhooshVolume;
                return SoundID.Item71 with
                {
                    Pitch = singlePlayer
                        ? pitch
                        : WeepAudioTuning.MultiplayerCycleWhooshBasePitch
                            + WeepAudioTuning.MultiplayerCycleWhooshVariantPitch * variant,
                    Volume = singlePlayer ? volume : WeepAudioTuning.MultiplayerCycleWhooshVolume,
                };
            case WeepCueId.CycleSlashHit:
                return WeepSound.KatanaHit with
                {
                    Pitch = singlePlayer
                        ? WeepAudioTuning.CycleHitBasePitch
                            + WeepAudioTuning.CycleHitEscalationPitch
                                * escalation.GetValueOrDefault()
                        : WeepAudioTuning.MultiplayerCycleHitPitch,
                    Volume = singlePlayer
                        ? WeepAudioTuning.CycleHitVolume
                        : WeepAudioTuning.MultiplayerCycleHitVolume,
                };
            case WeepCueId.DashHit:
                return WeepSound.KatanaHit with
                {
                    Pitch =
                        WeepAudioTuning.DashHitBasePitch
                        + (singlePlayer ? WeepAudioTuning.DashHitChargePitch * variant : 0f),
                };
            default:
                if (variant > 0)
                {
                    float wavePitch = Math.Clamp(
                        WeepAudioTuning.ThunderChainCrackleBasePitch
                            + WeepAudioTuning.ThunderChainCracklePitchStep * (variant - 1),
                        -1f,
                        1f
                    );
                    return SoundID.Item122 with
                    {
                        Pitch = wavePitch,
                        Volume = WeepAudioTuning.ThunderChainCrackleVolume,
                    };
                }

                float jitter = singlePlayer
                    ? Main.rand.NextFloat(
                        WeepAudioTuning.ThunderStrikePitchJitterMin,
                        WeepAudioTuning.ThunderStrikePitchJitterMax
                    )
                    : 0f;
                return SoundID.Item122 with
                {
                    Pitch = WeepAudioTuning.ThunderStrikeBasePitch + jitter,
                    Volume = WeepAudioTuning.ThunderStrikeVolume,
                };
        }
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
                if (variant == 0)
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
