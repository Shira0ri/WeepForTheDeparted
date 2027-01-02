using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals;

internal static class DomainPresentation
{
    internal readonly record struct HoldSnapshot(
        Vector2 DomainOrigin,
        Vector2 WaveOrigin,
        float DomainRadius,
        float WaveRadius,
        float AudienceRadius,
        bool IsPartial,
        bool HasWaterline = false,
        float WaterlineWorldY = 0f
    );

    internal readonly record struct BreakOverlay(
        Func<Vector2, Vector4>? GetSplitLine,
        Vector4 BreakWeights,
        Func<Texture2D?>? GetMask,
        Func<Vector2, Vector2, bool>? IsPointInTear
    );

    internal readonly record struct LiveSnapshot(
        bool IsDomainActive,
        bool IsPartialDomain,
        float DomainIntensity,
        float WorldDarkenAmount,
        bool DomainRevealActive,
        bool DomainClosingActive,
        Vector2 DomainRevealOrigin,
        float DomainRevealRadius,
        bool UltWaveActive,
        bool UltWaveClosingActive,
        float UltWaveProgress,
        Vector2 UltWaveOrigin,
        float UltWaveRadius,
        float ActiveAudienceMaxRadius,
        bool HasWaterline = false,
        float WaterlineWorldY = 0f,
        float NegativeFlash = 0f,
        float AnomalyPulse = 0f,
        int SelectedCaster = -1,
        float DomainRevealProgress = 0f
    );

    private const float AudienceRangeSquared =
        DomainWaveTuning.MaxDomainRadius * DomainWaveTuning.MaxDomainRadius;

    private static LiveSnapshot EmptyLive() =>
        new() { ActiveAudienceMaxRadius = DomainWaveTuning.MaxDomainRadius, SelectedCaster = -1 };

    private static LiveSnapshot activeLive = EmptyLive();
    private static HoldSnapshot? activeHold;
    private static BreakOverlay activeBreakOverlay;

    internal static bool IsHoldingDomainFull => activeHold.HasValue;

    internal static HoldSnapshot? ActiveHold => activeHold;

    internal static ref readonly LiveSnapshot CurrentLive => ref activeLive;

    internal static Vector3 FallbackRed =>
        Vector3.Lerp(
            Vector3.One,
            new Vector3(1.18f, 1f, 1.04f),
            WeepCompatibility.HasNotQuiteNitrate
                ? 0f
                : activeLive.DomainIntensity
                    * MathHelper.Clamp(activeLive.DomainRevealRadius / 1200f, 0f, 1f)
        );

    internal static void PublishLive(in LiveSnapshot live) => activeLive = live;

    internal static void ClearLive() => activeLive = EmptyLive();

    internal static HoldSnapshot BeginBreakHold()
    {
        var snapshot = new HoldSnapshot(
            activeLive.DomainRevealOrigin,
            activeLive.UltWaveOrigin,
            activeLive.ActiveAudienceMaxRadius,
            activeLive.ActiveAudienceMaxRadius,
            activeLive.ActiveAudienceMaxRadius,
            activeLive.IsPartialDomain,
            activeLive.HasWaterline,
            activeLive.WaterlineWorldY
        );
        activeHold = snapshot;
        return snapshot;
    }

    internal static void EndBreakHold() => activeHold = null;

    internal static void SetBreakOverlay(in BreakOverlay overlay) => activeBreakOverlay = overlay;

    internal static void ClearBreakOverlay() => activeBreakOverlay = default;

    internal static void ClearBreakState()
    {
        activeHold = null;
        activeBreakOverlay = default;
    }

    internal static void ClearAll()
    {
        ClearLive();
        ClearBreakState();
    }

    internal static DomainPresentationFrame ResolveFrame() =>
        ResolveFrame(in activeLive, activeHold);

    internal static DomainPresentationFrame ResolveFrame(in LiveSnapshot live, HoldSnapshot? hold)
    {
        if (hold is { } held)
        {
            return new DomainPresentationFrame(
                IsHeldByBreak: true,
                IsDomainActive: true,
                IsPartial: held.IsPartial,
                DomainIntensity: 1f,
                WorldDarkenAmount: 1f,
                DomainRevealActive: false,
                DomainClosingActive: false,
                RevealOrigin: held.DomainOrigin,
                RevealRadius: held.DomainRadius,
                RevealMaskActive: held.IsPartial,
                WaveOrigin: held.WaveOrigin,
                WaveRadius: held.WaveRadius,
                WaveMaskActive: held.IsPartial,
                AudienceOrigin: held.DomainOrigin,
                AudienceRadius: held.AudienceRadius,
                HasWaterline: held.HasWaterline,
                WaterlineWorldY: held.WaterlineWorldY,
                NegativeFlash: live.NegativeFlash,
                AnomalyPulse: live.AnomalyPulse,
                SelectedCaster: live.SelectedCaster,
                DomainRevealProgress: live.DomainRevealProgress
            );
        }

        bool revealMaskActive =
            live.DomainRevealActive || live.DomainClosingActive || live.IsPartialDomain;
        bool waveMaskActive =
            live.IsPartialDomain
            || (live.UltWaveActive && live.UltWaveProgress < 0.98f)
            || live.UltWaveClosingActive;

        return new DomainPresentationFrame(
            IsHeldByBreak: false,
            IsDomainActive: live.IsDomainActive,
            IsPartial: live.IsPartialDomain,
            DomainIntensity: live.DomainIntensity,
            WorldDarkenAmount: live.WorldDarkenAmount,
            DomainRevealActive: live.DomainRevealActive,
            DomainClosingActive: live.DomainClosingActive,
            RevealOrigin: live.DomainRevealOrigin,
            RevealRadius: live.DomainRevealRadius,
            RevealMaskActive: revealMaskActive,
            WaveOrigin: live.UltWaveOrigin,
            WaveRadius: live.UltWaveRadius,
            WaveMaskActive: waveMaskActive,
            AudienceOrigin: live.DomainRevealOrigin,
            AudienceRadius: live.ActiveAudienceMaxRadius,
            HasWaterline: live.HasWaterline,
            WaterlineWorldY: live.WaterlineWorldY,
            NegativeFlash: live.NegativeFlash,
            AnomalyPulse: live.AnomalyPulse,
            SelectedCaster: live.SelectedCaster,
            DomainRevealProgress: live.DomainRevealProgress
        );
    }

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
        in DomainPresentationFrame frame,
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    ) =>
        frame.HasWaterline
            ? ProjectWaterlineUV(frame.WaterlineWorldY, screenPosition, screenSize, matrix)
            : NihilityDomainVisualTuning.HorizonY;

    internal static float ProjectWaterlineUV(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    )
    {
        DomainPresentationFrame frame = ResolveFrame();
        return ProjectWaterlineUV(in frame, screenPosition, screenSize, matrix);
    }

    internal static bool IsPositionInsideDomain(Vector2 worldPos) =>
        IsPositionInsideDomain(
            worldPos,
            activeLive.IsDomainActive,
            activeLive.DomainRevealOrigin,
            activeLive.DomainRevealRadius
        );

    internal static bool IsPositionInsideDomain(
        Vector2 worldPos,
        bool isDomainActive,
        Vector2 revealOrigin,
        float revealRadius
    )
    {
        if (!isDomainActive || revealRadius <= 16f)
            return false;

        return Vector2.DistanceSquared(worldPos, revealOrigin) <= revealRadius * revealRadius;
    }

    internal static bool IsPositionInActiveDomain(Vector2 worldPos) =>
        IsPositionInActiveDomain(
            worldPos,
            activeLive.IsDomainActive,
            activeLive.IsPartialDomain,
            activeLive.DomainRevealActive,
            activeLive.DomainClosingActive,
            activeLive.DomainRevealOrigin,
            activeLive.DomainRevealRadius
        );

    internal static bool IsPositionInActiveDomain(
        Vector2 worldPos,
        bool isDomainActive,
        bool isPartialDomain,
        bool domainRevealActive,
        bool domainClosingActive,
        Vector2 revealOrigin,
        float revealRadius
    ) =>
        (
            Main.netMode == NetmodeID.SinglePlayer
            && isDomainActive
            && !isPartialDomain
            && !domainRevealActive
            && !domainClosingActive
        ) || IsPositionInsideDomain(worldPos, isDomainActive, revealOrigin, revealRadius);

    internal static bool IsPositionInsideFullDomain(Vector2 worldPos) =>
        activeLive.IsDomainActive
        && !activeLive.IsPartialDomain
        && IsPositionInsideDomain(worldPos);

    internal static bool IsNearbyAudience(Vector2 worldPos, Vector2 origin) =>
        Vector2.DistanceSquared(worldPos, origin) <= AudienceRangeSquared;

    internal static bool IsViewportInsideAudience(Vector2 worldOrigin)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return true;
        if (Main.GameViewMatrix is not { } viewMatrix)
            return false;

        return IsViewportInsideAudience(
            worldOrigin,
            Main.netMode,
            Main.screenPosition,
            Main.screenWidth,
            Main.screenHeight,
            viewMatrix.TransformationMatrix
        );
    }

    internal static bool IsViewportInsideAudience(
        Vector2 worldOrigin,
        int netMode,
        Vector2 screenPosition,
        int screenWidth,
        int screenHeight,
        Matrix transform
    )
    {
        if (netMode == NetmodeID.SinglePlayer)
            return true;

        float determinant = transform.Determinant();
        if (!float.IsFinite(determinant) || MathF.Abs(determinant) < 1e-6f)
            return false;

        var inverse = Matrix.Invert(transform);
        return IsNearbyAudience(
                screenPosition + Vector2.Transform(Vector2.Zero, inverse),
                worldOrigin
            )
            && IsNearbyAudience(
                screenPosition + Vector2.Transform(new Vector2(screenWidth, 0), inverse),
                worldOrigin
            )
            && IsNearbyAudience(
                screenPosition + Vector2.Transform(new Vector2(0, screenHeight), inverse),
                worldOrigin
            )
            && IsNearbyAudience(
                screenPosition + Vector2.Transform(new Vector2(screenWidth, screenHeight), inverse),
                worldOrigin
            );
    }

    internal static (Vector2 Center, float Radius)? ProjectAudienceMask(
        in DomainPresentationFrame frame,
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    ) =>
        Main.netMode != NetmodeID.MultiplayerClient
            ? null
            : ProjectMask(
                frame.AudienceOrigin,
                frame.AudienceRadius,
                screenPosition,
                screenSize,
                matrix
            );

    internal static void BindSharedDomainParams(
        Effect effect,
        Vector2 screenSize,
        in DomainPresentationFrame frame
    )
    {
        BindBreakShaderParams(effect, screenSize);
        effect.Parameters["uScreenSize"]?.SetValue(screenSize);
        effect.Parameters["uOpacity"]?.SetValue(frame.FilterOpacity);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        var (rippleUV, rippleRadiusNorm) = ProjectMask(
            frame.RevealOrigin,
            frame.RevealRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        var (audienceUV, audienceRadius) = ProjectMask(
            frame.AudienceOrigin,
            frame.AudienceRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        bool multiplayer = Main.netMode == NetmodeID.MultiplayerClient;
        effect.Parameters["uAudienceActive"]?.SetValue(multiplayer ? 1f : 0f);
        effect.Parameters["uAudienceCenter"]?.SetValue(audienceUV);
        effect.Parameters["uAudienceRadius"]?.SetValue(audienceRadius);
        effect.Parameters["uRippleCenter"]?.SetValue(rippleUV);
        effect.Parameters["uRippleRadius"]?.SetValue(rippleRadiusNorm);
        effect.Parameters["uRippleActive"]?.SetValue(frame.RevealMaskActive ? 1.0f : 0.0f);
    }

    internal static Vector4 GetActiveBreakSplitLine(Vector2 screenSize) =>
        !Main.gameMenu
        && screenSize.X > 0f
        && screenSize.Y > 0f
        && activeBreakOverlay.GetSplitLine is { } getSplitLine
            ? getSplitLine(screenSize)
            : Vector4.Zero;

    internal static void BindBreakShaderParams(Effect effect, Vector2 screenSize)
    {
        bool valid = !Main.gameMenu && screenSize.X > 0f && screenSize.Y > 0f;
        effect
            .Parameters["uSplitLine"]
            ?.SetValue(valid ? GetActiveBreakSplitLine(screenSize) : Vector4.Zero);
        effect
            .Parameters["uBreakParams"]
            ?.SetValue(valid ? activeBreakOverlay.BreakWeights : Vector4.Zero);
    }

    internal static void BindBreakMaskTexture(GraphicsDevice device, int slot = 1)
    {
        if (device.IsDisposed)
            return;
        Texture2D? breakMask = activeBreakOverlay.GetMask?.Invoke();
        device.Textures[slot] = breakMask is { IsDisposed: false } ? breakMask : null;
        device.SamplerStates[slot] = SamplerState.LinearClamp;
    }

    internal static bool IsPointInBreakTear(Vector2 screenPos, Vector2 screenSize) =>
        !Main.gameMenu
        && (activeBreakOverlay.IsPointInTear?.Invoke(screenPos, screenSize) ?? false);
}
