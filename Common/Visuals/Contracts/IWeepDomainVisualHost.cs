using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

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
