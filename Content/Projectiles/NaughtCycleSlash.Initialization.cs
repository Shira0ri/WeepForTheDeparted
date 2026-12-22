using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash
{
    private void ConfigureSegment(
        NPC target,
        Vector2 startWorld,
        Vector2 waypointOffset,
        Vector2 endWorld,
        byte flags,
        byte travel,
        byte pause,
        byte strike,
        byte pose,
        int linger
    )
    {
        initialized = true;
        domainRed = NaughtDomainAttackVisuals.Capture(
            CasterProjectile.Slot(Projectile),
            startWorld
        );
        targetRef = WeepNpcRef.Of(target.whoAmI);
        anchorWorld = target.Center;
        legFlags = (byte)(flags & 63);
        travelTicks = (byte)Math.Clamp((int)travel, 1, 60);
        dstPosePacked = IsValidPackedPose(pause) ? pause : PackPose(0, 1);
        strikeTick = (byte)Math.Clamp((int)strike, 1, travelTicks);
        srcPosePacked = IsValidPackedPose(pose) ? pose : PackPose(0, 1);
        startOffset = StartWorldFixed ? startWorld : startWorld - anchorWorld;
        midOffset = HasWaypoint ? waypointOffset : Vector2.Zero;
        endOffset = EndWorldFixed ? endWorld : endWorld - anchorWorld;
        lingerDuration = linger;
        seed = (Projectile.identity * 0.6180339887f) % 1f;
        if (seed < 0f)
            seed += 1f;
        Projectile.timeLeft = lingerDuration + 2;
    }

    private void InitializeFallbackSegment()
    {
        NPC? fallback = ResolveTarget();
        Vector2 fallbackCenter = fallback?.Center ?? Projectile.Center;
        anchorWorld = fallbackCenter;
        legFlags = FlagDealsDamage;
        startOffset = new Vector2(-180f, -60f);
        domainRed = NaughtDomainAttackVisuals.Capture(
            CasterProjectile.Slot(Projectile),
            fallbackCenter + startOffset
        );
        midOffset = Vector2.Zero;
        endOffset = new Vector2(180f, 60f);
        seed = (Projectile.identity * 0.6180339887f) % 1f;
        if (seed < 0f)
            seed += 1f;
        initialized = true;
    }
}
