using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IWeepKnotVisualHost
{
    bool TryGetNpcGeneration(NPC npc, out uint generation);
    void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPosition);
    bool TryGetWitheredRiverVisualState(NPC npc, out float fade, out float flash, out float seed);
    NPC ResolveKnotAnchor(NPC npc);
    int GetKnotStackCount(NPC npc);
    Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss);
}
