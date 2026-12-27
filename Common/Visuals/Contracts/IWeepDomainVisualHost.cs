using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IWeepDomainVisualHost
{
    float DefaultDomainMaxRadius { get; }
    bool CanDrawIdleSheath(Player player);
    float GetOctoboltVignetteAlpha(Player player);
    float GetUltCameraVignetteIntensity(Player player);
    bool IsPlayerInUltimate(Player player);
    bool CanPresentPlayer(Player player);
    bool ViewportInside(Vector2 worldOrigin);
    bool IsNearby(Vector2 worldPos, Vector2 origin);
    bool ContainsFull(int owner, Vector2 worldPos);
    bool Contains(int owner, Vector2 worldPos);
    bool HasActiveUltimateForOwner(int owner);
    bool IsUltimateSilencingMusic(int casterSlot);
    DomainFieldPresentationState SelectDomainField();
}
