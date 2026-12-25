using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalProjectiles;

public sealed class FleetingStepProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    internal uint Generation,
        Revision,
        SnapshotTick;
    internal byte Phase;
    internal Vector2 Position,
        Velocity;
    internal int Lifetime;
    internal float Rotation;
    internal short Frame;
    internal sbyte Direction;
    internal bool Controlled => Phase is 1 or 2;

    public override void SetDefaults(Projectile entity)
    {
        Generation = 0;
        Revision = 0;
        SnapshotTick = 0;
        Phase = 0;
        Position = Vector2.Zero;
        Velocity = Vector2.Zero;
        Lifetime = 0;
        Rotation = 0f;
        Frame = 0;
        Direction = 0;
    }

    internal void Apply(Projectile projectile)
    {
        projectile.position = Position;
        projectile.rotation = Rotation;
        projectile.frame = Frame;
        projectile.spriteDirection = Direction;
        projectile.velocity = Controlled ? Vector2.Zero : Velocity;
        projectile.timeLeft = Math.Max(1, Lifetime);
        if (Phase == 3)
            projectile.active = false;
    }

    public override bool PreAI(Projectile projectile)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        if (
            Phase == 0
            && projectile.hostile
            && WeepNet.Authority
            && FleetingStepSystem.Frozen
            && !NihilityTimeStopSystem.IsFrozen
            && !projectile.GetGlobalProjectile<NihilityTimeStopProjectile>().IsFrozen
        )
            FleetingStepSystem.Enroll(projectile, this);

        if (!Controlled)
            return true;

        Apply(projectile);
        if (projectile.timeLeft < int.MaxValue)
            projectile.timeLeft++;
        return false;
    }

    public override bool ShouldUpdatePosition(Projectile projectile) => !Controlled;

    public override bool CanHitPlayer(Projectile projectile, Player target) => !Controlled;

    public override bool? CanDamage(Projectile projectile) => Controlled ? false : null;

    public override bool PreDraw(Projectile projectile, ref Color lightColor)
    {
        if (Phase == 1)
            lightColor = Color.Lerp(lightColor, new Color(255, 115, 165), 0.45f);
        return true;
    }
}
