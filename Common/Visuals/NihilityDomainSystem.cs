using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

public partial class NihilityDomainSystem : ModSystem
{
    public const string FilterName = "WeepForTheDeparted:NihilityDomain";
    private static Filter? domainFilter;
    private static bool skyRegistered;

    public static bool IsDomainActive { get; private set; }
    public static bool IsPartialDomain { get; private set; }
    public static bool IsFullDomainActive => IsDomainActive && !IsPartialDomain;
    public static float ActiveAudienceMaxRadius => activeAudienceMaxRadius;
    private static float activeAudienceMaxRadius = WeepVisualHost.FallbackDomainMaxRadius;
    public static float DomainIntensity { get; set; }
    public static float NegativeFlash { get; set; }
    public static float AnomalyPulse { get; set; }
    public static float MusicSilenceFactor { get; set; }
    public static float TargetMusicSilence { get; set; }

    // Wave 1: Domain Activation Reveal & Reverse Closing Wave
    public static bool DomainRevealActive { get; set; }
    public static bool DomainClosingActive { get; set; }
    public static Vector2 DomainRevealOrigin { get; set; }
    public static float DomainRevealRadius { get; set; }
    public static float DomainRevealMaxRadius { get; set; } =
        WeepVisualHost.FallbackDomainMaxRadius;
    public static float DomainRevealProgress { get; set; }

    // Wave 2: Ultimate Terrain Darkening
    public static bool UltWaveActive { get; set; }
    public static bool UltWaveClosingActive { get; set; }
    public static Vector2 UltWaveOrigin { get; set; }
    public static float UltWaveRadius { get; set; }
    public static float UltWaveMaxRadius { get; set; } = WeepVisualHost.FallbackDomainMaxRadius;
    public static float UltWaveProgress { get; set; }
    internal static Vector3 FallbackRed => DomainPresentation.FallbackRed;
    public static float WorldDarkenAmount { get; set; }
    public static float WaterlineWorldY { get; private set; }
    public static bool HasWaterline { get; private set; }

    internal static (Vector2 Center, float Radius) ProjectMask(
        Vector2 worldCenter,
        float radius,
        Vector2 viewOrigin,
        Vector2 targetSize,
        Matrix matrix
    ) => DomainPresentation.ProjectMask(worldCenter, radius, viewOrigin, targetSize, matrix);

    private static int visibleCaster = -1;

    private static void ApplySpectatorField()
    {
        DomainFieldPresentationState field = WeepVisualHost.SelectDomainFieldOrDefault();
        bool changed = visibleCaster != field.SelectedCaster;
        visibleCaster = field.SelectedCaster;
        if (changed)
            NegativeFlash = AnomalyPulse = 0f;

        if (!field.IsActive)
        {
            if (IsDomainActive)
                DeactivateDomain();
            else
                PublishLivePresentation();
            TargetMusicSilence = 0f;
            return;
        }

        if (!IsDomainActive && skyRegistered)
            SkyManager.Instance.Activate(BlackHoleSky.Name);
        IsDomainActive = true;
        IsPartialDomain = field.IsPartial;
        activeAudienceMaxRadius = field.ActiveMaxRadius;
        UltWaveMaxRadius = field.ActiveMaxRadius;
        DomainIntensity = field.IsPartial && field.Wave == 0 && field.WaveRadius <= 1f ? 0f : 1f;
        DomainRevealActive = field.Phase == 1;
        DomainClosingActive = field.Phase == 3;
        DomainRevealOrigin = field.AudienceOrigin;
        DomainRevealRadius = field.RevealRadius;
        DomainRevealProgress = field.Progress;
        UltWaveActive = field.Wave == 1;
        UltWaveClosingActive = field.Wave == 3;
        UltWaveOrigin = field.WaveOrigin;
        UltWaveRadius = field.WaveRadius;
        UltWaveProgress = field.WaveProgress;
        WorldDarkenAmount = field.Wave > 0 ? 1f : 0f;
        WaterlineWorldY = field.WaterlineWorldY;
        HasWaterline = true;
        TargetMusicSilence = WeepVisualHost.IsUltimateSilencingMusicOrDefault(visibleCaster)
            ? 1f
            : 0f;
        PublishLivePresentation();
    }

    private static void PublishLivePresentation() =>
        DomainPresentation.PublishLive(
            new DomainPresentation.LiveSnapshot(
                IsDomainActive,
                IsPartialDomain,
                DomainIntensity,
                WorldDarkenAmount,
                DomainRevealActive,
                DomainClosingActive,
                DomainRevealOrigin,
                DomainRevealRadius,
                UltWaveActive,
                UltWaveClosingActive,
                UltWaveProgress,
                UltWaveOrigin,
                UltWaveRadius,
                activeAudienceMaxRadius,
                HasWaterline,
                WaterlineWorldY,
                NegativeFlash,
                AnomalyPulse,
                visibleCaster,
                DomainRevealProgress
            )
        );

    public static bool IsPositionInsideDomain(Vector2 worldPos) =>
        DomainPresentation.IsPositionInsideDomain(
            worldPos,
            IsDomainActive,
            DomainRevealOrigin,
            DomainRevealRadius
        );

    public static bool IsPositionInActiveDomain(Vector2 worldPos) =>
        DomainPresentation.IsPositionInActiveDomain(
            worldPos,
            IsDomainActive,
            IsPartialDomain,
            DomainRevealActive,
            DomainClosingActive,
            DomainRevealOrigin,
            DomainRevealRadius
        );

    public static bool IsPositionInsideFullDomain(Vector2 worldPos) =>
        IsFullDomainActive && IsPositionInsideDomain(worldPos);

    public static void ResetReflectionRipple()
    {
        UltWaveActive = false;
        UltWaveClosingActive = false;
        UltWaveProgress = 0f;
        UltWaveRadius = 0f;
        WorldDarkenAmount = 0f;
    }

    public static void DeactivateDomain()
    {
        IsDomainActive = false;
        IsPartialDomain = false;
        activeAudienceMaxRadius = WeepVisualHost.DefaultDomainMaxRadius;
        UltWaveMaxRadius = DomainRevealMaxRadius;
        DomainClosingActive = false;
        DomainRevealActive = false;
        DomainRevealProgress = 0f;
        DomainRevealRadius = 0f;
        DomainIntensity = 0f;
        WaterlineWorldY = 0f;
        HasWaterline = false;
        TargetMusicSilence = 0f;
        ResetReflectionRipple();
        DomainPresentation.ClearLive();

        if (!Main.dedServ && skyRegistered)
            SkyManager.Instance.Deactivate(BlackHoleSky.Name);
    }
}
