namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>One-frame unsheathing milestone intents.</summary>
internal readonly record struct UltimateUnsheathOutput(
    bool Begin,
    bool PlayDrawCue,
    bool StartWave,
    bool Complete
);
