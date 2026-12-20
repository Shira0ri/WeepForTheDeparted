using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class ScreenBreakFinisherTuning
{
    internal const float CollapseStart = 0.78f;
    internal const float HoldLean = 0.14f;
    internal const float HoldSquashStart = 0.94f;
    internal const float HoldSquashEnd = 0.98f;
    internal const float HoldGlowStart = 0.4f;
    internal const float HoldGlowEnd = 1.3f;
    internal const float HoldHandX = -4f;
    internal const float HoldHandY = -4f;
    internal const float HoldHandZ = -4f;
    internal const float HoldBladeX = -0.82f;
    internal const float HoldBladeY = -0.44f;
    internal const float HoldBladeZ = -0.36f;
    internal const float HoldBroadsideZ = 0.25f;
    internal const float CrimsonStart = 0.90f;
    internal const float WoodcutStart = 0.935f;
    internal const float FocalMin = 0.25f;
    internal const float FocalMax = 0.75f;
    internal const float FocalFallback = 0.5f;
    internal const int AftermathTicks = 45;
    internal const int FastAftermathTicks = 22;
    internal const int DomainHoldTicks = 18;
    internal const int FastDomainHoldTicks = 9;
    internal const int StaleTicks = 12;
    internal const int ShardCount = 28;
    internal const float ShardMinSpeed = 4f;
    internal const float ShardMaxSpeed = 17f;
    internal const float ShardDrag = 0.95f;
    internal const float ShardMinSize = 8f;
    internal const float ShardMaxSize = 30f;
    internal const float ShardSpin = 0.07f;
    internal const float SnapshotOutwardSpeed = 18f;
    internal const float SnapshotAngularSpeed = 0.025f;
    internal static readonly Vector3 SnapshotEdgeTint = new(0.85f, 0.18f, 0.24f);
    internal const float ShardBaseOffset = 0.5f;
    internal const float ShardHalfWidth = 0.45f;
    internal const int ShardFillLines = 10;
    internal const float ShardRimWidth = 1.5f;
    internal const int CollapseSpokes = 7;
    internal const int RingSegments = 96;
    internal const float RingRadiusScale = 0.65f;
    internal const float RingWidth = 2f;
    internal const float SpokeWidth = 1.5f;
    internal const float SingularityRadius = 8f;
    internal static readonly Color ForegroundFill = new(210, 220, 235, 105);
    internal static readonly Color ForegroundRim = new(255, 245, 250, 210);
    internal static readonly Color MidgroundFill = new(42, 5, 14, 145);
    internal static readonly Color MidgroundRim = new(170, 25, 55, 200);
    internal static readonly Color Ring = new(255, 190, 210, 230);
    internal static readonly Color Spoke = new(235, 40, 75, 210);
}
