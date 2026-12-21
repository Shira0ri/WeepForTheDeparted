using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>Reconstructed counters for a timestamped ultimate snapshot.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct UltimateReplicaTiming(
    int Timer,
    int SwingTimer,
    int SheathTimer,
    int Hitstop
);
