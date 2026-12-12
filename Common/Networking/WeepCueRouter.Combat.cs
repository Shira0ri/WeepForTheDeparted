using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class WeepCueRouter
{
    private static SoundStyle GetAuthoredCombatSound(WeepCueId cue, byte variant, float? escalation)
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
}
