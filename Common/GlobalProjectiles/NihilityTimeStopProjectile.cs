using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalProjectiles;

public sealed class NihilityTimeStopProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private TimeStopSnapshot snapshot;

    public bool IsFrozen => snapshot.Active;

    public override bool PreAI(Projectile projectile)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        if (
            Main.netMode != NetmodeID.SinglePlayer
            || projectile.GetGlobalProjectile<FleetingStepProjectile>().Controlled
        )
            return true;

        if (
            NihilityTimeStopSystem.IsFrozen
            && !NihilityTimeStopSystem.IsProjectileExempt(projectile)
        )
        {
            if (!snapshot.Active)
            {
                snapshot = new TimeStopSnapshot
                {
                    Active = true,
                    Position = projectile.position,
                    SavedVelocity = projectile.velocity,
                    Rotation = projectile.rotation,
                    FrameIndex = projectile.frame,
                    SpriteDirection = projectile.spriteDirection,
                };
            }

            projectile.position = snapshot.Position;
            projectile.velocity = Vector2.Zero;
            projectile.rotation = snapshot.Rotation;
            projectile.frame = snapshot.FrameIndex;
            projectile.spriteDirection = snapshot.SpriteDirection;

            if (projectile.timeLeft < int.MaxValue)
                projectile.timeLeft++;

            return false;
        }

        if (snapshot.Active)
        {
            snapshot.Active = false;
            projectile.velocity = snapshot.SavedVelocity;
        }

        return true;
    }

    public override bool ShouldUpdatePosition(Projectile projectile)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return true;

        return !(
            NihilityTimeStopSystem.IsFrozen
            && !NihilityTimeStopSystem.IsProjectileExempt(projectile)
        );
    }
}
