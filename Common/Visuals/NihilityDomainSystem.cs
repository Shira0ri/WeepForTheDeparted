using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

public partial class NihilityDomainSystem : ModSystem
{
    public const string FilterName = "WeepForTheDeparted:NihilityDomain";
    private static Filter? domainFilter;
    private static bool skyRegistered;

    public static bool IsDomainActive { get; private set; }
    public static bool IsPartialDomain { get; private set; }
    public static bool IsFullDomainActive => IsDomainActive && !IsPartialDomain;
    public static float ActiveAudienceMaxRadius =>
        DomainNet.Selected?.ActiveMaxRadius ?? DomainNet.MaxRadius;
    public static float DomainIntensity { get; set; }
    public static float NegativeFlash { get; set; }
    public static float AnomalyPulse { get; set; }
    public static float TimeStopFactor { get; set; } = 1f;
    public static float MusicSilenceFactor { get; set; }
    public static float TargetMusicSilence { get; set; }

    // Wave 1: Domain Activation Reveal & Reverse Closing Wave (projected from DomainNet.Selected)
    public static bool DomainRevealActive { get; set; }
    public static bool DomainClosingActive { get; set; }
    public static Vector2 DomainRevealOrigin { get; set; }
    public static float DomainRevealRadius { get; set; }
    public static float DomainRevealMaxRadius { get; set; } = DomainNet.MaxRadius;
    public static float DomainRevealProgress { get; set; }

    // Wave 2: Ultimate Terrain Darkening (projected from DomainNet.Selected)
    public static bool UltWaveActive { get; set; }
    public static bool UltWaveClosingActive { get; set; }
    public static Vector2 UltWaveOrigin { get; set; }
    public static float UltWaveRadius { get; set; }
    public static float UltWaveMaxRadius { get; set; } = DomainNet.MaxRadius;
    public static float UltWaveProgress { get; set; }
    internal static Vector3 FallbackRed =>
        Vector3.Lerp(
            Vector3.One,
            new Vector3(1.18f, 1f, 1.04f),
            WeepCompatibility.HasNotQuiteNitrate
                ? 0f
                : DomainIntensity * MathHelper.Clamp(DomainRevealRadius / 1200f, 0f, 1f)
        );
    public static float WorldDarkenAmount { get; set; }
    public static float WaterlineWorldY { get; private set; }
    public static bool HasWaterline { get; private set; }

    internal static float ProjectWaterlineUV(
        float waterlineWorldY,
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    )
    {
        if (screenSize.Y <= 0f)
            return NihilityDomainVisualTuning.HorizonY;
        var projected = Vector2.Transform(
            new Vector2(screenSize.X * 0.5f, waterlineWorldY - screenPosition.Y),
            matrix
        );
        return projected.Y / screenSize.Y;
    }

    internal static float ProjectWaterlineUV(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    ) =>
        HasWaterline
            ? ProjectWaterlineUV(WaterlineWorldY, screenPosition, screenSize, matrix)
            : NihilityDomainVisualTuning.HorizonY;

    internal static (Vector2 Center, float Radius) ProjectMask(
        Vector2 worldCenter,
        float radius,
        Vector2 viewOrigin,
        Vector2 targetSize,
        Matrix matrix
    )
    {
        if (
            targetSize.X <= 0f
            || targetSize.Y <= 0f
            || !float.IsFinite(targetSize.X)
            || !float.IsFinite(targetSize.Y)
            || !float.IsFinite(worldCenter.X)
            || !float.IsFinite(worldCenter.Y)
            || !float.IsFinite(viewOrigin.X)
            || !float.IsFinite(viewOrigin.Y)
            || !float.IsFinite(radius)
        )
            return (new Vector2(0.5f, 0.5f), 0f);

        var center = Vector2.Transform(worldCenter - viewOrigin, matrix);
        float scale = Vector2.TransformNormal(Vector2.UnitY, matrix).Length();
        if (!float.IsFinite(scale))
            scale = 1f;
        return (center / targetSize, Math.Max(0f, radius * scale) / targetSize.Y);
    }

    private static int visibleCaster = -1;

    private static void ApplySpectatorField()
    {
        DomainNet.Select();
        bool changed = visibleCaster != DomainNet.SelectedCaster;
        visibleCaster = DomainNet.SelectedCaster;
        if (changed)
            NegativeFlash = AnomalyPulse = 0f;

        if (DomainNet.Selected is not { } field)
        {
            if (IsDomainActive)
                DeactivateDomain();
            TargetMusicSilence = 0f;
            return;
        }

        if (!IsDomainActive && skyRegistered)
            SkyManager.Instance.Activate(BlackHoleSky.Name);
        IsDomainActive = true;
        IsPartialDomain = field.IsPartial;
        UltWaveMaxRadius = field.ActiveMaxRadius;
        DomainIntensity = field.IsPartial && field.Wave == 0 && field.WaveRadius <= 1f ? 0f : 1f;
        DomainRevealActive = field.Phase == 1;
        DomainClosingActive = field.Phase == 3;
        DomainRevealOrigin = field.AudienceOrigin(visibleCaster);
        DomainRevealRadius = field.IsPartial ? field.WaveRadius : field.RevealRadius;
        DomainRevealProgress = field.Progress;
        UltWaveActive = field.Wave == 1;
        UltWaveClosingActive = field.Wave == 3;
        UltWaveOrigin = field.WaveOrigin;
        UltWaveRadius = field.WaveRadius;
        UltWaveProgress = field.WaveProgress;
        WorldDarkenAmount = field.Wave > 0 ? 1f : 0f;
        WaterlineWorldY = field.WaterlineWorldY;
        HasWaterline = true;
        TargetMusicSilence = CasterProjectile.Find<SlashedDreamUltimate>(visibleCaster)
            is { Timer: >= 60 }
            ? 1f
            : 0f;
    }

    public static bool IsPositionInsideDomain(Vector2 worldPos)
    {
        if (!IsDomainActive || DomainRevealRadius <= 16f)
            return false;

        return Vector2.DistanceSquared(worldPos, DomainRevealOrigin)
            <= DomainRevealRadius * DomainRevealRadius;
    }

    public static bool IsPositionInActiveDomain(Vector2 worldPos) =>
        (
            Main.netMode == NetmodeID.SinglePlayer
            && IsFullDomainActive
            && !DomainRevealActive
            && !DomainClosingActive
        ) || IsPositionInsideDomain(worldPos);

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
        UltWaveMaxRadius = DomainRevealMaxRadius;
        DomainClosingActive = false;
        DomainRevealActive = false;
        DomainRevealProgress = 0f;
        DomainRevealRadius = 0f;
        DomainIntensity = 0f;
        WaterlineWorldY = 0f;
        HasWaterline = false;
        TimeStopFactor = 1f;
        TargetMusicSilence = 0f;
        ResetReflectionRipple();

        if (!Main.dedServ && skyRegistered)
            SkyManager.Instance.Deactivate(BlackHoleSky.Name);
    }
}
