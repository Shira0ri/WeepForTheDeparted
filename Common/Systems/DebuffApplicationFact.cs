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
