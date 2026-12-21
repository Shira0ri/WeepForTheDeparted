namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>Deterministic slashing-window decision before combat side effects.</summary>
internal readonly record struct UltimatePhaseFrameOutput(
    int RemainingSlashingTime,
    int HoldTimer,
    bool AdvanceSlash
);
