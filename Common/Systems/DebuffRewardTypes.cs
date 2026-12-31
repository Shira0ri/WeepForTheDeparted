using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Common.Systems;

internal readonly record struct DebuffApplicationFact(
    bool Authoritative,
    int Inflictor,
    int Before,
    int After,
    int PreviousOwner,
    DebuffRewardSource Source,
    int BarrageId,
    ulong Tick,
    ulong MirageReadyAt,
    int LastThunderBarrage,
    int MirageCooldown,
    bool Sync
);

[StructLayout(LayoutKind.Auto)]
internal readonly record struct DebuffMutation(ulong Lifetime, ulong Sequence);

internal readonly record struct DebuffRecipientFact(
    int Player,
    bool Eligible,
    bool Hostile,
    int Team,
    bool InRange
);

internal readonly record struct DebuffRewardDecision(
    bool Accepted,
    int NewOwner,
    int[] Receivers,
    ulong MirageReadyAt,
    int LastThunderBarrage,
    int KnotDelta,
    bool Sync
);

internal enum DebuffRewardSource
{
    Normal,
    MirageWeft,
    ThunderCore,
}
