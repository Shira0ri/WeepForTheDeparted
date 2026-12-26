using Microsoft.Xna.Framework;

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
