using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems;

internal struct TimeStopSnapshot
{
    public bool Active;
    public Vector2 Position;
    public Vector2 SavedVelocity;
    public float Rotation;
    public Rectangle FrameRect;
    public int FrameIndex;
    public int Direction;
    public int SpriteDirection;
}
