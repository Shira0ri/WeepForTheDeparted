namespace WeepForTheDeparted.Common.Visuals;

internal static class DomainWaterWakeTuning
{
    internal const int FullDownsample = 2;
    internal const int ReducedDownsample = 4;
    internal const int MaxWakes = 64;
    internal const int Lifetime = 48;
    internal const int RainInterval = 90;
    internal const int StepInterval = 18;
    internal const ulong UltimateSlashInterval = 8;
    internal const float RainStrength = 0.15f;
    internal const float RainRadius = 45f;
    internal const float StepStrength = 0.35f;
    internal const float StepRadius = 65f;
    internal const float LandingStrength = 0.65f;
    internal const float LandingVelocity = 3f;
    internal const float StepSpeed = 1.2f;
    internal const float EllipseSquash = 0.3f;
    internal const float SlashStrength = 1f;
    internal const float SlashLength = 160f;
    internal const float FieldPadding = 80f;
    internal const float SlashExtent = 3f;
}
