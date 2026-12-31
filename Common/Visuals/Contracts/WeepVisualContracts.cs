using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct CrimsonKnotVisualSnapshot(
    int WhoAmI,
    Vector2 Center,
    int Width,
    int Height,
    bool IsBoss,
    int KnotStacks,
    KnotVisualMode KnotMode,
    int StackPulseTimer,
    int PrimaryFlashTimer,
    bool HasWitheredRiver,
    float WitheredRiverFade,
    float WitheredRiverFlash,
    int MarionetteTetherCount,
    bool HasCrucible,
    int CrucibleOverlapCount,
    float CrucibleDisplayedChargeRatio
);

internal readonly record struct DomainFieldPresentationState(
    bool IsActive,
    int SelectedCaster,
    bool IsPartial,
    byte Phase,
    byte Wave,
    float ActiveMaxRadius,
    Vector2 AudienceOrigin,
    float RevealRadius,
    float Progress,
    Vector2 WaveOrigin,
    float WaveRadius,
    float WaveProgress,
    float WaterlineWorldY,
    bool IsUltimateSilencingMusic = false
);

internal interface IDistortionEmitter
{
    bool TryGetDistortionRing(out Vector2 worldCenter, out float radius);
}

internal interface IDomainWaterReflectable
{
    int RenderOwnerSlot { get; }
    bool DrawWaterReflection(ref Color lightColor);
}

internal interface IUltSceneProvider
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    Player? RenderOwner { get; }
    Ult3DScene Scene { get; }
    void SyncScene();
}

internal interface IVolumetricMistEmitter
{
    bool TryGetVolumetricMistRegion(out Vector2 worldCenter, out float worldRadius);
}

internal interface IWeepDomainVisualHost
{
    DomainFieldPresentationState SelectDomainField();
    LocalPlayerVignetteState GetLocalPlayerVignettes();
    bool IsLocalPlayerInUltimate();
    bool CanDrawIdleSheath(Player player);
    bool CanPresentPlayer(Player player);
    bool CanCaptureDomainAttack(int owner, Vector2 worldPos);
    bool Contains(int owner, Vector2 worldPos);
}

internal interface IWeepKnotVisualHost
{
    bool TryGetNpcGeneration(NPC npc, out uint generation);
    void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPosition);
    bool TryGetWitheredRiverVisualState(NPC npc, out float fade, out float flash, out float seed);
    NPC ResolveKnotAnchor(NPC npc);
    int GetKnotStackCount(NPC npc);
    Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss);
}

internal enum KnotVisualMode : byte
{
    Purple,
    Red,
    PrimarySlash,
}

[StructLayout(LayoutKind.Auto)]
internal readonly record struct LocalPlayerVignetteState(
    float OctoboltAlpha,
    float UltCameraIntensity
);
