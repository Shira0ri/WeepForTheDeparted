using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class WeepVisualHost
{
    internal const float FallbackDomainMaxRadius = 2800f;
    internal const byte FallbackUltRainbladeCueId = 9;

    internal delegate bool TryGetWitheredRiverVisualStateDelegate(
        NPC npc,
        out float fade,
        out float flash,
        out float seed
    );

    internal delegate Vector2 ComputeKnotWorldPositionDelegate(NPC npc, out bool isBoss);

    // NPC / Knot callbacks (registered by CrimsonKnotSystem)
    internal static Func<NPC, uint>? GetNpcGeneration { get; set; }
    internal static Action<SpriteBatch, Vector2>? DrawAllKnots { get; set; }
    internal static TryGetWitheredRiverVisualStateDelegate? TryGetWitheredRiverVisualState { get; set; }
    internal static Func<NPC, NPC?>? ResolveKnotAnchor { get; set; }
    internal static Func<NPC, int>? GetKnotStackCount { get; set; }
    internal static ComputeKnotWorldPositionDelegate? ComputeKnotWorldPosition { get; set; }

    // Player / Domain / Net callbacks (registered by WeepNetworkSystem)
    internal static Func<Player, bool>? CanDrawIdleSheath { get; set; }
    internal static Func<Player, float>? GetOctoboltVignetteAlpha { get; set; }
    internal static Func<Player, float>? GetUltCameraVignetteIntensity { get; set; }
    internal static Func<Player, bool>? IsPlayerInUltimate { get; set; }
    internal static Func<Player, bool>? CanPresentPlayer { get; set; }
    internal static Func<Vector2, bool>? ViewportInside { get; set; }
    internal static Func<Vector2, Vector2, bool>? IsNearby { get; set; }
    internal static Func<int, Vector2, bool>? ContainsFull { get; set; }
    internal static Func<int, Vector2, bool>? Contains { get; set; }
    internal static Func<int, bool>? HasActiveUltimateForOwner { get; set; }
    internal static Func<int, bool>? IsUltimateSilencingMusic { get; set; }
    internal static Func<DomainFieldPresentationState>? SelectDomainField { get; set; }
    internal static float DefaultDomainMaxRadius { get; set; } = FallbackDomainMaxRadius;
    internal static byte UltRainbladeCueId { get; set; } = FallbackUltRainbladeCueId;

    internal static uint GetNpcGenerationOrDefault(NPC npc) => GetNpcGeneration?.Invoke(npc) ?? 0u;

    internal static int GetKnotStackCountOrDefault(NPC npc) => GetKnotStackCount?.Invoke(npc) ?? 0;

    internal static NPC ResolveKnotAnchorOrSelf(NPC npc) => ResolveKnotAnchor?.Invoke(npc) ?? npc;

    internal static bool CanDrawIdleSheathOrDefault(Player player) =>
        CanDrawIdleSheath?.Invoke(player) ?? false;

    internal static float GetOctoboltVignetteAlphaOrDefault(Player player) =>
        GetOctoboltVignetteAlpha?.Invoke(player) ?? 0f;

    internal static float GetUltCameraVignetteIntensityOrDefault(Player player) =>
        GetUltCameraVignetteIntensity?.Invoke(player) ?? 0f;

    internal static bool IsPlayerInUltimateOrDefault(Player player) =>
        IsPlayerInUltimate?.Invoke(player) ?? false;

    internal static bool CanPresentPlayerOrDefault(Player player) =>
        CanPresentPlayer?.Invoke(player) ?? false;

    internal static bool ViewportInsideOrDefault(Vector2 worldOrigin) =>
        ViewportInside?.Invoke(worldOrigin) ?? false;

    internal static bool IsNearbyOrDefault(Vector2 worldPos, Vector2 origin) =>
        IsNearby?.Invoke(worldPos, origin) ?? false;

    internal static bool ContainsFullOrDefault(int owner, Vector2 worldPos) =>
        ContainsFull?.Invoke(owner, worldPos) ?? false;

    internal static bool ContainsOrDefault(int owner, Vector2 worldPos) =>
        Contains?.Invoke(owner, worldPos) ?? false;

    internal static bool HasActiveUltimateForOwnerOrDefault(int owner) =>
        HasActiveUltimateForOwner?.Invoke(owner) ?? false;

    internal static bool IsUltimateSilencingMusicOrDefault(int casterSlot) =>
        IsUltimateSilencingMusic?.Invoke(casterSlot) ?? false;

    internal static DomainFieldPresentationState SelectDomainFieldOrDefault() =>
        SelectDomainField?.Invoke()
        ?? new DomainFieldPresentationState(
            IsActive: false,
            SelectedCaster: -1,
            IsPartial: false,
            Phase: 0,
            Wave: 0,
            ActiveMaxRadius: DefaultDomainMaxRadius,
            AudienceOrigin: Vector2.Zero,
            RevealRadius: 0f,
            Progress: 0f,
            WaveOrigin: Vector2.Zero,
            WaveRadius: 0f,
            WaveProgress: 0f,
            WaterlineWorldY: 0f
        );

    internal static void ClearNpcCallbacks()
    {
        GetNpcGeneration = null;
        DrawAllKnots = null;
        TryGetWitheredRiverVisualState = null;
        ResolveKnotAnchor = null;
        GetKnotStackCount = null;
        ComputeKnotWorldPosition = null;
    }

    internal static void ClearPlayerAndDomainCallbacks()
    {
        CanDrawIdleSheath = null;
        GetOctoboltVignetteAlpha = null;
        GetUltCameraVignetteIntensity = null;
        IsPlayerInUltimate = null;
        CanPresentPlayer = null;
        ViewportInside = null;
        IsNearby = null;
        ContainsFull = null;
        Contains = null;
        HasActiveUltimateForOwner = null;
        IsUltimateSilencingMusic = null;
        SelectDomainField = null;
        DefaultDomainMaxRadius = FallbackDomainMaxRadius;
        UltRainbladeCueId = FallbackUltRainbladeCueId;
    }

    internal static void ClearAll()
    {
        ClearNpcCallbacks();
        ClearPlayerAndDomainCallbacks();
    }
}
