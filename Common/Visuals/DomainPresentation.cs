using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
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
        Vector4 SplitLine,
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
        float WaterlineWorldY = 0f
    );

    private static HoldSnapshot? activeHold;
    private static BreakOverlay activeBreakOverlay;

    internal static bool IsHoldingDomainFull => activeHold.HasValue;

    internal static HoldSnapshot? ActiveHold => activeHold;

    internal static HoldSnapshot BeginBreakHold()
    {
        var snapshot = new HoldSnapshot(
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.UltWaveOrigin,
            NihilityDomainSystem.ActiveAudienceMaxRadius,
            NihilityDomainSystem.UltWaveMaxRadius,
            NihilityDomainSystem.ActiveAudienceMaxRadius,
            NihilityDomainSystem.IsPartialDomain,
            NihilityDomainSystem.HasWaterline,
            NihilityDomainSystem.WaterlineWorldY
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

    internal static DomainPresentationFrame ResolveFrame()
    {
        var live = new LiveSnapshot(
            NihilityDomainSystem.IsDomainActive,
            NihilityDomainSystem.IsPartialDomain,
            NihilityDomainSystem.DomainIntensity,
            NihilityDomainSystem.WorldDarkenAmount,
            NihilityDomainSystem.DomainRevealActive,
            NihilityDomainSystem.DomainClosingActive,
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.DomainRevealRadius,
            NihilityDomainSystem.UltWaveActive,
            NihilityDomainSystem.UltWaveClosingActive,
            NihilityDomainSystem.UltWaveProgress,
            NihilityDomainSystem.UltWaveOrigin,
            NihilityDomainSystem.UltWaveRadius,
            NihilityDomainSystem.ActiveAudienceMaxRadius,
            NihilityDomainSystem.HasWaterline,
            NihilityDomainSystem.WaterlineWorldY
        );
        return ResolveFrame(in live, activeHold);
    }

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
                WaterlineWorldY: held.WaterlineWorldY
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
            WaterlineWorldY: live.WaterlineWorldY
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
            : NihilityDomainSystem.ProjectMask(
                frame.AudienceOrigin,
                frame.AudienceRadius,
                screenPosition,
                screenSize,
                matrix
            );

    internal static void BindBreakShaderParams(Effect effect, Vector2 screenSize)
    {
        bool valid = !Main.gameMenu && screenSize.X > 0f && screenSize.Y > 0f;
        effect
            .Parameters["uSplitLine"]
            ?.SetValue(valid ? activeBreakOverlay.SplitLine : Vector4.Zero);
        effect
            .Parameters["uBreakParams"]
            ?.SetValue(valid ? activeBreakOverlay.BreakWeights : Vector4.Zero);
    }

    internal static void BindBreakMaskTexture(GraphicsDevice device, int slot = 1)
    {
        if (device.IsDisposed)
            return;
        Texture2D? breakMask = activeBreakOverlay.GetMask?.Invoke();
        device.Textures[slot] = breakMask is { IsDisposed: false }
            ? breakMask
            : TextureAssets.MagicPixel?.Value;
        device.SamplerStates[slot] = SamplerState.LinearClamp;
    }

    internal static bool IsPointInBreakTear(Vector2 screenPos, Vector2 screenSize) =>
        !Main.gameMenu
        && (activeBreakOverlay.IsPointInTear?.Invoke(screenPos, screenSize) ?? false);
}
