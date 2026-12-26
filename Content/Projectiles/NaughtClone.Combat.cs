using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone : WeepProjectile
{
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
            if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
                continue;

            bool isDummy = npc.type == NPCID.TargetDummy;
            if (npc.dontTakeDamage && !isDummy)
                continue;

            float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distSq >= maxDistSq)
                continue;

            NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc);
            if (anchor == null || !anchor.active)
                continue;

            if (anchor.dontTakeDamage && anchor.type != NPCID.TargetDummy)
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
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (
                npc.active
                && !npc.friendly
                && (!npc.dontTakeDamage || npc.type == NPCID.TargetDummy)
                && Vector2.Distance(Projectile.Center, npc.Center) < 220f
            )
            {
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

        if (
            hasLiveTarget
            && target != null
            && (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
        )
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

        bool facingRight = dir.X >= 0f;
        float slashAngle = slashStage switch
        {
            0 => facingRight ? -0.35f : MathHelper.Pi + 0.35f,
            1 => facingRight ? 0.35f : MathHelper.Pi - 0.35f,
            _ => facingRight ? 0.05f : MathHelper.Pi - 0.05f,
        };
        int baseFlip = facingRight ? 1 : -1;
        int flipDir = slashStage == 1 ? -baseFlip : baseFlip;

        var colHot = new Vector3(1.0f, 0.94f, 0.98f);
        Vector3 colBright =
            slashStage == 2 ? new Vector3(0.95f, 0.14f, 0.32f) : new Vector3(0.84f, 0.18f, 0.98f);
        var colDeep = new Vector3(0.46f, 0.04f, 0.58f);
        var colDark = new Vector3(0.10f, 0.01f, 0.14f);

        var slash = NaughtSlashVisual.SpawnSlashArc(
            Projectile.GetSource_FromThis(),
            Projectile.Center + slashAngle.ToRotationVector2() * 32f,
            slashAngle,
            175f,
            MathHelper.ToRadians(155f),
            flipDir,
            18,
            colHot,
            colBright,
            colDeep,
            colDark,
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
        SpawnCrossSlashPetals(CasterProjectile.Slot(Projectile), centerPos);

        // Cleanly dissipate participating clone into crimson petals without double-dipping OnCloneCycleComplete
        SuppressCycleOnKill = true;
        SyncDissipating = true;
        syncDissipateTimer = 0;
        Projectile.timeLeft = SyncDissipateDuration;
        Projectile.netUpdate |= Main.netMode == NetmodeID.Server;
    }

    private static void SpawnCrossSlashPetals(int ownerSlot, Vector2 centerPos)
    {
        if (Main.dedServ)
            return;

        for (int p = 0; p < 6; p++)
        {
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                ownerSlot,
                centerPos,
                Main.rand.NextVector2Circular(4f, 4f),
                new Color(238, 26, 56),
                0.90f
            );
        }
    }
}
