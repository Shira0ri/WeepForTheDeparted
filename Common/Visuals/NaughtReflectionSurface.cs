using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed class NaughtReflectionSurface
{
    private bool _hasPosition;
    private bool _hasFooting;
    private Vector2 _previousFeet;
    private float _footingY;

    internal bool IsActive { get; private set; }
    internal float Height { get; private set; }

    internal void Observe(Vector2 feet, bool grounded, bool enabled)
    {
        if (
            _hasPosition
            && Vector2.DistanceSquared(feet, _previousFeet)
                > NihilityDomainVisualTuning.TeleportDistance
                    * NihilityDomainVisualTuning.TeleportDistance
        )
            Reset();

        _previousFeet = feet;
        _hasPosition = true;
        if (grounded)
        {
            _footingY = feet.Y;
            _hasFooting = true;
        }

        if (!enabled)
        {
            IsActive = false;
            return;
        }

        if (!IsActive)
            Height = _hasFooting ? _footingY : feet.Y;
        else if (grounded)
            Height = MathHelper.Lerp(Height, _footingY, NihilityDomainVisualTuning.SurfaceSettle);

        IsActive = true;
    }

    internal void Reset()
    {
        _hasPosition = false;
        _hasFooting = false;
        _previousFeet = default;
        _footingY = 0f;
        Height = 0f;
        IsActive = false;
    }
}
