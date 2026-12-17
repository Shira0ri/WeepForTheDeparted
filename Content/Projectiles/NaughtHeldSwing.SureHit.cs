using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private const float SureHitRangeSq = WeepBalance.SureHitRangePx * WeepBalance.SureHitRangePx;
    private const float SureHitDomainRangeSq =
        WeepBalance.SureHitDomainRangePx * WeepBalance.SureHitDomainRangePx;
    private const float SureHitPointBlankGraceSq =
        WeepBalance.SureHitPointBlankGracePx * WeepBalance.SureHitPointBlankGracePx;

    private void ExecuteSureHit(ActiveSlash slash, Beat3HitWedge? liveWedge)
    {
        if (Owner is not { } owner)
            return;

        bool isLocalOwner = !Main.dedServ && owner.whoAmI == Main.myPlayer;
        if (!WeepNet.Authority && !isLocalOwner)
            return;

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        bool inDomain =
            slash.DomainRed || naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter);
        ExecuteSureHit(owner, slash, inDomain, isLocalOwner, liveWedge);
    }

    private void ExecuteSureHit(
        Player owner,
        ActiveSlash slash,
        bool inDomain,
        bool isLocalOwner,
        Beat3HitWedge? liveWedge
    )
    {
        if (!inDomain && (slash.Beat != 3 || liveWedge is null))
            return;

        Vector2 aimDir = isLocalOwner && !inDomain ? slash.Aim.ToRotationVector2() : default;
        if (isLocalOwner && !inDomain && !slash.SureHitJuiceTriggered)
        {
            slash.SureHitJuiceTriggered = true;
            TriggerSureHitSwingJuice(owner.Center, aimDir);
        }

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        int beatDamage = WeepNet.Authority ? ResolveBeatDamage(naughtPlayer, slash) : 0;
        int hitCount = 0;
        bool hasPrimary = false;
        bool primaryIsBoss = false;
        float primaryDistSq = float.MaxValue;
        Vector2 primaryHitPos = owner.Center;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsSureHitTarget(owner, npc, slash, liveWedge, inDomain, out float distSq))
                continue;

            if (WeepNet.Authority)
                ApplySureHitStrike(owner, slash, npc, beatDamage, hitCount);

            bool isBetterPrimary =
                !hasPrimary
                || (npc.boss && !primaryIsBoss)
                || (npc.boss == primaryIsBoss && distSq < primaryDistSq);
            if (isBetterPrimary)
            {
                hasPrimary = true;
                primaryIsBoss = npc.boss;
                primaryDistSq = distSq;
                primaryHitPos = npc.Center;
            }

            hitCount++;
        }

        if (hitCount > 0 && isLocalOwner && !inDomain)
            TriggerSureHitJuice(primaryHitPos, aimDir);
    }

    private static bool IsSureHitTarget(
        Player owner,
        NPC npc,
        ActiveSlash slash,
        Beat3HitWedge? liveWedge,
        bool inDomain,
        out float distSq
    )
    {
        distSq = float.MaxValue;
        bool isDummy = npc.type == NPCID.TargetDummy;
        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.lifeMax <= 5)
            return false;

        if (npc.immortal && !isDummy)
            return false;

        if (slash.HitTargets.Contains(npc.whoAmI))
            return false;

        float maxRangeSq = inDomain ? SureHitDomainRangeSq : SureHitRangeSq;
        Vector2 targetPoint = npc.Hitbox.ClosestPointInRect(owner.Center);
        Vector2 delta = targetPoint - owner.Center;
        distSq = delta.LengthSquared();
        if (distSq > maxRangeSq)
            return false;

        if (inDomain)
            return true;

        if (liveWedge is not { } wedge)
            return false;

        if (!Collision.CanHitLine(owner.Center, 1, 1, targetPoint, 1, 1))
            return false;

        if (distSq <= SureHitPointBlankGraceSq)
            return true;

        Vector2 dirToTarget = delta / MathF.Sqrt(distSq);
        return Beat3HitGeometry.IsDirectionInWedge(dirToTarget, in wedge);
    }

    internal bool IsExecutingSureHit { get; private set; }

    private void ApplySureHitStrike(
        Player owner,
        ActiveSlash slash,
        NPC npc,
        int beatDamage,
        int targetIndex
    )
    {
        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;
        NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(Projectile.DamageType, hitDir);
        IsExecutingSureHit = true;
        try
        {
            ProjectileLoader.ModifyHitNPC(Projectile, npc, ref modifiers);
            PlayerLoader.ModifyHitNPCWithProj(owner, Projectile, npc, ref modifiers);
            NPCLoader.ModifyHitByProjectile(npc, Projectile, ref modifiers);

            bool crit = Main.rand.Next(100) < Projectile.CritChance;
            var hit = modifiers.ToHitInfo(
                beatDamage,
                crit,
                Projectile.knockBack,
                damageVariation: true,
                owner.luck
            );

            Projectile.localNPCImmunity[npc.whoAmI] = Projectile.localNPCHitCooldown;
            int damageDone = npc.StrikeNPC(hit);

            NPCLoader.OnHitByProjectile(npc, Projectile, hit, damageDone);
            PlayerLoader.OnHitNPCWithProj(owner, Projectile, npc, hit, damageDone);
            HandleBeatStrikeOnHit(slash, npc, hit, damageDone);
            ProjectileLoader.OnHitNPC(Projectile, npc, hit, damageDone);

            if (Main.netMode != NetmodeID.SinglePlayer)
                NetMessage.SendStrikeNPC(npc, in hit);
        }
        finally
        {
            IsExecutingSureHit = false;
        }

        float beatTicks = (slash.Beat == 3 ? 20f : 14f) / MathF.Max(0.1f, speedMult);
        int miniCutDuration = Math.Clamp(
            (int)(beatTicks * 2.6f),
            WeepBalance.SureHitMiniCutMinTicks,
            WeepBalance.SureHitMiniCutMaxTicks
        );
        float diagonalSign = ((slash.Beat + targetIndex) & 1) == 0 ? 1f : -1f;
        float fanOffset = ((targetIndex / 2) % 3 - 1) * 0.14f;
        float cutAngle = slash.Aim + diagonalSign * 0.62f + fanOffset;
        DismemberNet.TriggerMiniCut(
            owner,
            npc,
            cutAngle,
            miniCutDuration,
            WeepBalance.SureHitMiniCutHoldTicks
        );
    }

    private int ResolveBeatDamage(NaughtPlayer naughtPlayer, ActiveSlash slash)
    {
        if (ActiveSlashes.Count > 0 && ReferenceEquals(ActiveSlashes[^1], slash))
            return Projectile.damage;

        var swingScaling = naughtPlayer.GetLmbSwingScaling();
        float beatMult =
            slash.Beat == 3
                ? WeepBalance.SureHitBeat3ReachMult
                : WeepBalance.SureHitOtherBeatReachMult;
        int step = Math.Clamp(slash.Beat, 0, WeepBalance.Active.ComboBaseReachPx.Length - 1);
        float baseReach = WeepBalance.Active.ComboBaseReachPx[step];
        var sizeScaling = naughtPlayer.GetSizeScaling(baseReach * beatMult);
        float dmgMult =
            (slash.Beat == 3 ? WeepBalance.SureHitNonFinalBeat3DamageMult : 1.0f)
            * swingScaling.OvercapDamageMult
            * sizeScaling.OvercapDamageMult;
        return naughtPlayer.GetNaughtDamage(dmgMult);
    }

    private static void TriggerSureHitSwingJuice(Vector2 origin, Vector2 aimDir) =>
        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Small,
            origin,
            aimDir,
            traumaCap: 0.25f,
            allowZoom: false
        );

    private static void TriggerSureHitJuice(Vector2 primaryHitPos, Vector2 aimDir)
    {
        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Medium,
            primaryHitPos,
            aimDir,
            traumaCap: 0.45f,
            allowZoom: false,
            hitStopOverride: 3
        );
    }
}
