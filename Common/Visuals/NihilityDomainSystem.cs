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

public class NihilityDomainShaderData : ScreenShaderData
{
    public NihilityDomainShaderData(Asset<Effect> shader, string passName)
        : base(shader, passName) { }

    public override void Apply()
    {
        Effect effect = Shader;
        if (effect != null)
        {
            var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
            effect.Parameters["uScreenSize"]?.SetValue(screenSize);
            effect.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
            float currentOpacity =
                (NihilityDomainSystem.IsDomainActive || NihilityDomainSystem.DomainClosingActive)
                    ? NihilityDomainSystem.DomainIntensity
                    : 0f;
            effect.Parameters["uOpacity"]?.SetValue(currentOpacity);
            effect.Parameters["uNegativeFlash"]?.SetValue(NihilityDomainSystem.NegativeFlash);
            effect.Parameters["uAnomalyPulse"]?.SetValue(NihilityDomainSystem.AnomalyPulse);
            effect
                .Parameters["uFallbackGrade"]
                ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);

            ApplyDomainMasks(effect, screenSize);
        }

        base.Apply();
    }

    private static void ApplyDomainMasks(Effect effect, Vector2 screenSize)
    {
        bool waveActive =
            NihilityDomainSystem.DomainRevealActive
            || NihilityDomainSystem.DomainClosingActive
            || NihilityDomainSystem.IsPartialDomain;

        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        var (rippleUV, rippleRadiusNorm) = NihilityDomainSystem.ProjectMask(
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.DomainRevealRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        var (audienceUV, audienceRadius) = NihilityDomainSystem.ProjectMask(
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.ActiveAudienceMaxRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        bool multiplayer = Main.netMode == NetmodeID.MultiplayerClient;
        effect.Parameters["uAudienceActive"]?.SetValue(multiplayer ? 1f : 0f);
        effect.Parameters["uAudienceCenter"]?.SetValue(audienceUV);
        effect.Parameters["uAudienceRadius"]?.SetValue(audienceRadius);
        float maskAmbient = 0f;
        if (multiplayer && !DomainNet.ViewportInside(NihilityDomainSystem.DomainRevealOrigin))
            maskAmbient = WeepCompatibility.HasNotQuiteNitrate ? 0.50f : 0.28f;
        effect.Parameters["uMaskAmbient"]?.SetValue(maskAmbient);

        effect.Parameters["uRippleCenter"]?.SetValue(rippleUV);
        effect.Parameters["uRippleRadius"]?.SetValue(rippleRadiusNorm);
        effect.Parameters["uRippleActive"]?.SetValue(waveActive ? 1.0f : 0.0f);

        float resIntensity = NihilityDomainSystem.ResonanceIntensity;
        var (resUV, resRadiusNorm) = NihilityDomainSystem.ProjectResonanceMask(
            NihilityDomainSystem.ResonanceOrigin,
            NihilityDomainSystem.ResonanceWaveRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        effect.Parameters["uPurpleResonance"]?.SetValue(resIntensity);
        effect.Parameters["uResWaveCenter"]?.SetValue(resUV);
        effect.Parameters["uResWaveRadius"]?.SetValue(resRadiusNorm);
        effect
            .Parameters["uResWaveActive"]
            ?.SetValue(NihilityDomainSystem.ResonanceWaveActive ? 1.0f : 0.0f);
    }
}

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

    internal static (Vector2 Center, float Radius) ProjectMask(
        Vector2 worldCenter,
        float radius,
        Vector2 viewOrigin,
        Vector2 targetSize,
        Matrix matrix
    )
    {
        Vector2 center = worldCenter - viewOrigin;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            center = Vector2.Transform(center, matrix);
            radius *= Vector2.TransformNormal(Vector2.UnitY, matrix).Length();
        }
        return (center / targetSize, radius / targetSize.Y);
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
        DomainRevealRadius = field.IsPartial ? field.WaveRadius : field.Radius;
        DomainRevealProgress = field.Progress;
        UltWaveActive = field.Wave == 1;
        UltWaveClosingActive = field.Wave == 3;
        UltWaveOrigin = field.WaveOrigin;
        UltWaveRadius = field.WaveRadius;
        UltWaveProgress = field.WaveProgress;
        WorldDarkenAmount = field.Wave > 0 ? 1f : 0f;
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
        TimeStopFactor = 1f;
        TargetMusicSilence = 0f;
        ResetReflectionRipple();
        ResetPurpleResonance();

        if (!Main.dedServ && skyRegistered)
            SkyManager.Instance.Deactivate(BlackHoleSky.Name);
    }
}
