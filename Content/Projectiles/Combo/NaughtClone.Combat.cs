using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed partial class NaughtClone : WeepProjectile
{
    internal override bool OnBossFightStartClear()
    {
        SuppressCycleOnKill = true;
        return true;
    }

    private void PruneInactiveMarionetteTethers()
    {
        for (int i = MarionetteTetherNPCs.Count - 1; i >= 0; i--)
        {
            if (MarionetteTetherNPCs[i].Resolve() == null)
            {
                MarionetteTetherNPCs.RemoveAt(i);
            }
        }
    }

    private void RefreshMarionetteTethers()
    {
        MarionetteTetherNPCs.Clear();
        marionetteCandidateDistSq.Clear();
        marionetteSortedCandidates.Clear();

        float maxDistSq = MarionetteTetherRange * MarionetteTetherRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                continue;

            float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distSq >= maxDistSq)
                continue;

            NPC? anchor = ChrysosTargeting.ResolveTargetAnchor(npc);
            if (anchor == null || !ChrysosTargeting.IsEnemyTarget(anchor))
                continue;

            if (
                !marionetteCandidateDistSq.TryGetValue(anchor.whoAmI, out float existingDistSq)
                || distSq < existingDistSq
            )
            {
                marionetteCandidateDistSq[anchor.whoAmI] = distSq;
            }
        }

        foreach (var kvp in marionetteCandidateDistSq)
        {
            marionetteSortedCandidates.Add((kvp.Key, kvp.Value));
        }

        marionetteSortedCandidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));

        int limit = Math.Min(MaxMarionetteTethersPerClone, marionetteSortedCandidates.Count);
        for (int i = 0; i < limit; i++)
        {
            MarionetteTetherNPCs.Add(WeepNpcRef.Of(marionetteSortedCandidates[i].AnchorId));
        }
    }

    public void PerformMirrorRainblade(int slashStage, Vector2 dir, float damageScale = 1f)
    {
        var naughtPlayer = Owner?.GetModPlayer<NaughtPlayer>();
        if (
            !WeepNet.Authority
            || Owner == null
            || !Owner.active
            || naughtPlayer == null
            || !naughtPlayer.HasSynchronizedExecution
        )
            return;

        int damage = Math.Max(
            1,
            naughtPlayer.GetNaughtAbilityDamage(
                WeepBalance.Active.SyncMirrorRainbladeMult * damageScale
            )
        );
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

        WeepCueRouter.Emit(
            naughtPlayer,
            WeepCueId.CloneSyncSlash,
            Projectile.Center,
            variant: (byte)slashStage
        );

        SpawnMirrorRainbladeArc(slashStage, dir);

        int hitDir = Math.Sign(dir.X);
        var targets = new System.Collections.Generic.List<NPC>(16);
        ChrysosTargeting.CollectBlastTargets(
            Projectile.Center,
            220f,
            targets,
            out _,
            requireDamageable: true
        );
        for (int i = 0; i < targets.Count; i++)
        {
            NPC npc = targets[i];
            if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                continue;

            naughtPlayer.StrikeNPC(
                npc,
                damage,
                hitDir,
                crit: null,
                knockBack: 4f,
                sourceProj: Projectile,
                isUltimate: true
            );
        }
    }

    public void PerformSheathingCrossSlash(
        NPC? target,
        Vector2? fallbackCenter = null,
        float damageScale = 1f,
        bool emitRuptureFlash = false,
        DomainEligibilityParams domainEligibility = DomainEligibilityParams.None
    )
    {
        var naughtPlayer = Owner?.GetModPlayer<NaughtPlayer>();
        if (
            !WeepNet.Authority
            || Owner == null
            || !Owner.active
            || naughtPlayer == null
            || !naughtPlayer.HasSynchronizedExecution
        )
            return;

        bool hasLiveTarget = target is { active: true, life: > 0 };
        Vector2 centerPos;
        if (hasLiveTarget && target != null)
            centerPos = target.Center;
        else if (fallbackCenter.HasValue)
            centerPos = fallbackCenter.Value;
        else
            return;

        Vector2 dashDir = (centerPos - Projectile.Center).SafeNormalize(
            new Vector2(Owner.direction, 0f)
        );

        float halfSize =
            hasLiveTarget && target != null ? MathF.Max(target.width, target.height) * 0.5f : 24f;
        float exitOffset = MathHelper.Clamp(halfSize + 56f, 64f, 240f);

        syncCrossSlashStart = Projectile.Center;
        syncCrossSlashTargetCenter = centerPos;
        syncCrossSlashEnd = centerPos + dashDir * exitOffset;
        Projectile.Center = syncCrossSlashEnd;

        syncCrossSlashTimer = SyncCrossSlashDuration;
        syncEmitRuptureFlash = emitRuptureFlash;
        syncShaderSeed = (Projectile.identity % 17) * 0.19f;

        WeepCueRouter.Emit(naughtPlayer, WeepCueId.CloneSyncRupture, centerPos);

        if (hasLiveTarget && ChrysosTargeting.IsDamageableEnemyTarget(target))
            StrikeSheathingCrossSlashTarget(
                naughtPlayer,
                target,
                dashDir,
                damageScale,
                domainEligibility
            );

        FinishSheathingCrossSlash(centerPos);
    }

    private void SpawnMirrorRainbladeArc(int slashStage, Vector2 dir)
    {
        if (Owner == null)
            return;

        NaughtCloneVfx.MirrorRainbladeArcSpec spec = NaughtCloneVfx.BuildMirrorRainbladeArcSpec(
            slashStage,
            dir
        );
        var slash = NaughtSlashVisual.SpawnSlashArc(
            Projectile.GetSource_FromThis(),
            Projectile.Center + spec.SlashAngle.ToRotationVector2() * 32f,
            spec.SlashAngle,
            175f,
            MathHelper.ToRadians(155f),
            spec.FlipDir,
            18,
            spec.ColHot,
            spec.ColBright,
            spec.ColDeep,
            spec.ColDark,
            damage: 0,
            knockback: 0f,
            parentWhoAmI: -1,
            owner: Owner.whoAmI
        );

        if (slash != null)
        {
            slash.AnchorToOwner = false;
            slash.VisualOnly = true;
            slash.Projectile.friendly = false;
            if (DomainRed)
                slash.SetDomainRed(true);
        }
    }

    private void StrikeSheathingCrossSlashTarget(
        NaughtPlayer naughtPlayer,
        NPC target,
        Vector2 dashDir,
        float damageScale,
        DomainEligibilityParams domainEligibility
    )
    {
        int damage = Math.Max(
            1,
            naughtPlayer.GetNaughtAbilityDamage(WeepBalance.Active.SyncCrossSlashMult * damageScale)
        );
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        naughtPlayer.StrikeNPC(
            target,
            damage,
            Math.Sign(dashDir.X),
            crit: true,
            knockBack: 8f,
            sourceProj: Projectile,
            isUltimate: true,
            domainEligibility: domainEligibility
        );
    }

    private void FinishSheathingCrossSlash(Vector2 centerPos)
    {
        NaughtCloneVfx.SpawnCrossSlashReleaseVfx(
            CasterProjectile.Slot(Projectile),
            centerPos,
            syncCrossSlashEnd - syncCrossSlashStart,
            DomainRed
        );

        SuppressCycleOnKill = true;
        SyncDissipating = true;
        syncDissipateTimer = 0;
        Projectile.timeLeft = SyncDissipateDuration;
        Projectile.netUpdate |= Main.netMode == NetmodeID.Server;
    }
}
