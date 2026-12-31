using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal readonly record struct DomainPresentationFrame(
    bool IsHeldByBreak,
    bool IsDomainActive,
    bool IsPartial,
    float DomainIntensity,
    float WorldDarkenAmount,
    bool DomainRevealActive,
    bool DomainClosingActive,
    Vector2 RevealOrigin,
    float RevealRadius,
    bool RevealMaskActive,
    Vector2 WaveOrigin,
    float WaveRadius,
    bool WaveMaskActive,
    Vector2 AudienceOrigin,
    float AudienceRadius,
    bool HasWaterline = false,
    float WaterlineWorldY = 0f,
    float NegativeFlash = 0f,
    float AnomalyPulse = 0f,
    int SelectedCaster = -1,
    float DomainRevealProgress = 0f
)
{
    internal float RevealOpacity
    {
        get
        {
            if (IsHeldByBreak)
                return 1f;
            return IsDomainActive ? DomainIntensity : 0f;
        }
    }

    internal float FilterOpacity
    {
        get
        {
            if (IsHeldByBreak)
                return 1f;
            return (IsDomainActive || DomainClosingActive) ? DomainIntensity : 0f;
        }
    }

    internal float OverTilesOpacity => IsHeldByBreak ? 1f : WorldDarkenAmount;

    internal bool HasBeforeTilesLayer =>
        IsHeldByBreak
        || (IsDomainActive && DomainIntensity > NihilityDomainVisualTuning.VisibilityThreshold);

    internal bool HasOverTilesLayer => IsHeldByBreak || WorldDarkenAmount > 0.005f;

    internal bool HasAmbientDarkening =>
        !IsPartial
        && (IsHeldByBreak || ((IsDomainActive || DomainClosingActive) && DomainIntensity > 0.005f));
}
