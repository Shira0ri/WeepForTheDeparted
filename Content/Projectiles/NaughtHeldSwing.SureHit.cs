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
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private void ExecuteSureHit(ActiveSlash slash)
    {
        if (Owner is not { } owner)
            return;

        bool isLocalOwner = !Main.dedServ && owner.whoAmI == Main.myPlayer;
        if (!WeepNet.Authority && !isLocalOwner)
            return;

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        bool inDomain =
            slash.DomainRed || naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter);
        ExecuteSureHit(owner, slash, inDomain, isLocalOwner);
    }

    private void ExecuteSureHit(Player owner, ActiveSlash slash, bool inDomain, bool isLocalOwner)
    {
        if (!inDomain && slash.Beat != 3)
            return;

        Vector2 aimDir = slash.Aim.ToRotationVector2();
        if (isLocalOwner && !inDomain)
            TriggerSureHitSwingJuice(owner.Center, aimDir);

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        int beatDamage = WeepNet.Authority ? ResolveBeatDamage(naughtPlayer, slash) : 0;
        Vector2 arcDir = slash.Def.Rot.ToRotationVector2();
        float arcHalfAngleCos = ResolveArcHalfAngleCos(in slash.Def);
        int hitCount = 0;
        bool hasPrimary = false;
        bool primaryIsBoss = false;
        float primaryDistSq = float.MaxValue;
        Vector2 primaryHitPos = owner.Center;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (
                !IsSureHitTarget(
                    owner,
                    npc,
                    slash,
                    arcDir,
                    arcHalfAngleCos,
                    inDomain,
                    out float distSq
                )
            )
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

    private static float ResolveArcHalfAngleCos(in NaughtSlashArcDef def)
    {
        float halfSpan = def.Span * 0.5f;
        if (halfSpan >= MathF.PI)
            return -1f;

        float endX = MathF.Cos(halfSpan) * def.HalfX;
        float endY = MathF.Sin(halfSpan) * def.HalfY;
        float len = MathF.Sqrt(endX * endX + endY * endY);
        return len > 0.0001f ? endX / len : 1f;
    }

    private static bool IsSureHitTarget(
        Player owner,
        NPC npc,
        ActiveSlash slash,
        Vector2 arcDir,
        float arcHalfAngleCos,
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

        Vector2 delta = npc.Center - owner.Center;
        if (
            MathF.Abs(delta.X) > WeepBalance.SureHitScreenHalfWidthPx
            || MathF.Abs(delta.Y) > WeepBalance.SureHitScreenHalfHeightPx
        )
            return false;

        distSq = delta.LengthSquared();
        if (inDomain)
            return true;

        if (!Collision.CanHitLine(owner.Center, 1, 1, npc.Center, 1, 1))
            return false;

        if (NaughtPlayer.HasEidolonHorizon)
            return true;

        if (distSq <= 0.0001f)
            return true;

        Vector2 dirToNpc = delta / MathF.Sqrt(distSq);
        return Vector2.Dot(dirToNpc, arcDir) >= arcHalfAngleCos;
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
        float beatMult = slash.Beat == 3 ? 1.30f : 1.10f;
        int step = Math.Clamp(slash.Beat, 0, WeepBalance.Active.ComboBaseReachPx.Length - 1);
        float baseReach = WeepBalance.Active.ComboBaseReachPx[step];
        var sizeScaling = naughtPlayer.GetSizeScaling(baseReach * beatMult);
        float dmgMult =
            (slash.Beat == 3 ? 1.40f : 1.0f)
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
