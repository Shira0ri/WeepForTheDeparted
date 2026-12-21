namespace WeepForTheDeparted.Common.Systems;

internal readonly record struct DebuffRewardDecision(
    bool Accepted,
    int NewOwner,
    int[] Receivers,
    ulong MirageReadyAt,
    int LastThunderBarrage,
    int KnotDelta,
    bool Sync
);
