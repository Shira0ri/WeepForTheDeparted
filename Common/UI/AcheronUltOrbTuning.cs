using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronUltOrbTuning
{
    internal const int PetalCount = 9;

    // Geometry relative to ChrysosUltOrbHud's nominal OrbRadius
    internal const float RingDiameterToOrbRadius = 2.48f;
    internal const float VortexDiameterToOrbRadius = 0.78f;
    internal const float DomainArcDiameterToOrbRadius = 0.84f;
    internal const float EmblemDiameterToOrbRadius = 0.56f;
    internal const float ConsumeCollapseScaleDip = 0.14f;

    // Timings & framerate-independent blend rates (seconds / per-second)
    internal const float MaxDeltaSeconds = 0.05f;
    internal const float MultiStackFlashStaggerSec = 0.045f;
    internal const float PetalFlashDurationSec = 0.42f;
    internal const float ReadyCrossfadeRate = 8.5f;
    internal const float UltCrossfadeRate = 9.5f;
    internal const float DomainCoreCrossfadeRate = 8.0f;
    internal const float ConsumeBurstDecayRate = 2.8f;

    // VortexCore swirl speeds
    internal const float VortexIdleSwirlSpeed = 1.15f;
    internal const float VortexReadySwirlSpeed = 1.65f;
    internal const float VortexDomainSwirlSpeed = 3.10f;

    // Ready / Ult breathing & energy intensities
    internal const float GlowBreathSpeed = 4.2f;
    internal const float ReadyGlowBreathBase = 0.30f;
    internal const float ReadyGlowBreathAmp = 0.16f;
    internal const float ReadyGlowMaxAlpha = 0.56f;
    internal const float UltGlowBreathBase = 0.68f;
    internal const float UltGlowBreathAmp = 0.32f;
    internal const float UltGlowMaxAlpha = 1.25f;
    internal const float ReadyEnergyBaseIntensity = 0.48f;
    internal const float UltEnergyBaseIntensity = 1.15f;
    internal const float OverflowGlowBoostPerStack = 0.05f;

    // Inner vortex rim Domain duration arc
    internal const float DomainArcLowTimeSec = 2.5f;
    internal const float DomainArcFallbackRadiusRatio = 0.40f;
    internal const int DomainArcFallbackSegments = 32;
    internal const float DomainArcFallbackDotSize = 2.6f;

    // Palette — Charging & 9/9 Ready (deep saturated violet) vs. Domain/Ult (crimson)
    internal static readonly Color RecastLockedPetalTint = new(165, 130, 178, 255);
    internal static readonly Color FlashVioletTint = new(196, 139, 255, 255);
    internal static readonly Color FlashWhiteHot = new(255, 244, 255, 255);

    internal static readonly Color ReadyVioletEnergy = new(126, 28, 245, 255);
    internal static readonly Color ReadyVioletHot = new(184, 78, 255, 255);
    internal static readonly Color ReadyVioletGlowTint = new(146, 38, 255, 255);

    internal static readonly Color UltCrimsonEnergy = new(235, 34, 76, 255);
    internal static readonly Color UltCrimsonHot = new(255, 196, 214, 255);
    internal static readonly Color UltCrimsonGlowTint = new(255, 76, 114, 255);

    internal static readonly Color DomainArcCrimson = new(255, 64, 108, 255);
    internal static readonly Color DomainArcHot = new(255, 224, 236, 255);
    internal static readonly Color DomainArcTrackDark = new(12, 5, 16, 225);

    internal static readonly Color VortexVioletMid = new(148, 86, 238, 255);
    internal static readonly Color VortexVioletRim = new(198, 152, 255, 255);
    internal static readonly Color VortexCrimsonMid = new(212, 24, 62, 255);
    internal static readonly Color VortexCrimsonRim = new(255, 92, 128, 255);

    internal static readonly Color EmblemIdleTint = new(210, 146, 188, 255);
    internal static readonly Color EmblemDomainCrimsonTint = new(255, 86, 118, 255);
    internal const float EmblemIdleAlpha = 0.66f;
    internal const float EmblemDomainAlpha = 0.94f;
    internal const float EmblemPulseAmp = 0.08f;
    internal const float EmblemPulseSpeed = 4.5f;
}
