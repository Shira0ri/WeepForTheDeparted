using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

public sealed partial class CasterProjectile : GlobalProjectile
{
    [ThreadStatic]
    private static Projectile? evaluatingCanDamageProjectile;

    public override bool? CanDamage(Projectile projectile) =>
        Main.netMode == NetmodeID.SinglePlayer
        || ReferenceEquals(projectile, evaluatingCanDamageProjectile)
            ? null
            : false;

    private static bool CanServerProjectileDamage(Projectile projectile)
    {
        Projectile? previous = evaluatingCanDamageProjectile;
        evaluatingCanDamageProjectile = projectile;
        try
        {
            return ProjectileLoader.CanDamage(projectile) != false;
        }
        finally
        {
            evaluatingCanDamageProjectile = previous;
        }
    }

    public override void PostAI(Projectile projectile)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        if (
            Main.netMode != NetmodeID.Server
            || !projectile.active
            || !projectile.friendly
            || projectile.damage <= 0
            || !CanServerProjectileDamage(projectile)
            || GetCaster(projectile) is not { } player
        )
            return;

        NaughtPlayer naught = player.GetModPlayer<NaughtPlayer>();
        Rectangle damageHitbox = projectile.Hitbox;
        ProjectileLoader.ModifyDamageHitbox(projectile, ref damageHitbox);
        foreach (NPC target in Main.ActiveNPCs)
        {
            if (!projectile.active)
                break;
            if (!CanServerProjectileHit(projectile, player, target, damageHitbox))
                continue;

            ApplyServerProjectileHit(projectile, player, naught, target);
        }
    }

    private static bool CanServerProjectileHit(
        Projectile projectile,
        Player player,
        NPC target,
        Rectangle damageHitbox
    )
    {
        if (
            target.friendly
            || ((target.immortal || target.dontTakeDamage) && target.type != NPCID.TargetDummy)
            || (projectile.usesLocalNPCImmunity && projectile.localNPCImmunity[target.whoAmI] != 0)
            || ProjectileLoader.CanHitNPC(projectile, target) == false
            || NPCLoader.CanBeHitByProjectile(target, projectile) == false
            || PlayerLoader.CanHitNPCWithProj(player, projectile, target) == false
        )
            return false;

        bool colliding = ProjectileLoader.Colliding(projectile, damageHitbox, target.Hitbox)
            ?? damageHitbox.Intersects(target.Hitbox);
        if (!colliding)
            return false;

        return !projectile.ownerHitCheck
            || Collision.CanHit(
                player.position,
                player.width,
                player.height,
                target.position,
                target.width,
                target.height
            );
    }

    private static void ApplyServerProjectileHit(
        Projectile projectile,
        Player player,
        NaughtPlayer naught,
        NPC target
    )
    {
        using var source = Systems.AttributedNpcDebuffSystem.EnterSource(
            player,
            projectile.ModProjectile is Content.Projectiles.Charms.MirageWeftThread
                ? Systems.DebuffRewardSource.MirageWeft
                : Systems.DebuffRewardSource.Normal
        );
        int damage = naught.StrikeNPC(
            target,
            projectile.damage,
            player.direction,
            knockBack: projectile.knockBack,
            damageVariation: true,
            sourceProj: projectile,
            nativeProjectileHit: true
        );
        if (damage <= 0)
            return;

        if (projectile.usesLocalNPCImmunity)
            projectile.localNPCImmunity[target.whoAmI] = projectile.localNPCHitCooldown;
        if (projectile.penetrate > 0 && --projectile.penetrate == 0)
            projectile.Kill();
    }
}
