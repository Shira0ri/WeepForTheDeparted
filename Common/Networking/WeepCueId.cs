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
    DashHit = 35,
}
