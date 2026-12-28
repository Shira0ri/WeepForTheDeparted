using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public void UpdateFromSystem(NPC npc)
    {
        if (npc == null || !npc.active || LastUpdatedFrame == Main.GameUpdateCount)
            return;

        LastUpdatedFrame = Main.GameUpdateCount;
        if (PopTimer > 0)
            PopTimer--;
        if (WitheredRiverFallbackTimer > 0 && !NihilityTimeStopSystem.IsFrozen)
            WitheredRiverFallbackTimer--;

        bool hasWitheredRiver = HasWitheredRiverDebuff(npc);
        WitheredRiverVisualFade = hasWitheredRiver
            ? MathF.Min(WitheredRiverVisualFade + 1f / 14f, 1f)
            : MathF.Max(WitheredRiverVisualFade - 1f / 20f, 0f);
        if (WitheredRiverApplyFlash > 0f)
            WitheredRiverApplyFlash = MathF.Max(WitheredRiverApplyFlash - 1f / 18f, 0f);

        PruneExpiredMarionetteDebuffs(npc);

        if (!Main.dedServ)
        {
            UpdateKnotVisualState(npc);
            SpawnAmbientDebuffDust(npc, hasWitheredRiver);
        }

        if (WeepNet.Authority)
            SyncCrucibleState(npc);
    }

    private void SpawnAmbientDebuffDust(NPC npc, bool hasWitheredRiver)
    {
        if (
            CrimsonKnotStacks > 0
            && CrimsonKnotTargeting.ResolveKnotAnchor(npc)?.whoAmI == npc.whoAmI
            && Main.rand.NextBool(CrimsonKnotVisualTuning.AmbientDustChanceDenominator)
        )
        {
            Vector2 flowerCenter = ComputeAnchorWorldPosition(npc, out bool isBoss);
            CrimsonKnotCharmFx.SpawnAmbientKnotDust(flowerCenter, isBoss, IsUltPresented());
        }

        if (hasWitheredRiver)
            CrimsonKnotCharmFx.SpawnWitheredRiverDust(npc);

        if (HasAbyssGripDebuff(npc) && Main.rand.NextBool(8))
            CrimsonKnotCharmFx.SpawnAbyssGripDust(npc);
    }

    public override void OnHitByProjectile(
        NPC npc,
        Projectile projectile,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (!WeepNet.Authority || damageDone <= 0 || projectile == null)
            return;

        Player? owner = CasterProjectile.GetCaster(projectile);
        if (!WeepProjectileKinds.IsNaughtExWave(projectile.type))
            TryTriggerExFollowUpFromHit(npc, owner, projectile, item: null);

        if (!WeepCompatibility.IsNaughtDamageClass(projectile.DamageType))
            return;

        NaughtPlayer? naughtPlayer = owner is { active: true }
            ? owner.GetModPlayer<NaughtPlayer>()
            : null;
        if (naughtPlayer is { HasShadowMarionette: true, IsPropagatingMarionette: false })
        {
            naughtPlayer.RunMarionetteDamageShare(
                npc,
                damageDone,
                naughtPlayer.IsTrueUltimateStrike(projectile)
            );
        }
    }

    public override void OnHitByItem(
        NPC npc,
        Player player,
        Item item,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (!WeepNet.Authority || damageDone <= 0 || item == null || player == null)
            return;

        TryTriggerExFollowUpFromHit(npc, player, projectile: null, item);

        if (!WeepCompatibility.IsNaughtDamageClass(item.DamageType))
            return;

        NaughtPlayer? naughtPlayer = player.active ? player.GetModPlayer<NaughtPlayer>() : null;
        if (naughtPlayer is { HasShadowMarionette: true, IsPropagatingMarionette: false })
        {
            naughtPlayer.RunMarionetteDamageShare(npc, damageDone, isTrueUltimateStrike: false);
        }
    }

    internal static void TryTriggerExFollowUpFromHit(
        NPC npc,
        Player? attacker,
        Projectile? projectile,
        Item? item
    )
    {
        if (!NaughtPlayer.HasEidolonHorizon || attacker == null || !attacker.active)
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc) ?? npc;
        if (
            !anchor.active
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
            || knotData.CrimsonKnotStacks <= 0
        )
            return;

        CrimsonKnotCharmEngine.ClassifyExFollowUpSource(
            projectile,
            item,
            out bool isMinionOrSentry,
            out bool isNaughtHit
        );

        DomainEligibilityParams eligibility = attacker
            .GetModPlayer<NaughtPlayer>()
            .GetAttackDomainEligibility(projectile);
        foreach (Player p in Main.ActivePlayers)
        {
            if (
                !CrimsonKnotCharmEngine.CanShareExFollowUpWithPlayer(
                    p,
                    attacker,
                    isMinionOrSentry,
                    isNaughtHit,
                    out bool isSamePlayer
                )
            )
                continue;

            p.GetModPlayer<NaughtPlayer>()
                .TryLaunchExFollowUp(
                    anchor,
                    isSamePlayer ? eligibility : DomainEligibilityParams.None
                );
        }
    }

    public static void PropagateMarionetteDamage(
        NaughtPlayer naughtPlayer,
        NPC sourceNpc,
        int damageDone,
        bool isTrueUltimateStrike = false
    )
    {
        if (
            naughtPlayer == null
            || !naughtPlayer.HasShadowMarionette
            || sourceNpc == null
            || !sourceNpc.active
            || damageDone <= 0
        )
            return;

        var shareCounts = CollectMarionetteShareCounts(
            (CrimsonKnotTargeting.ResolveKnotAnchor(sourceNpc) ?? sourceNpc).whoAmI,
            naughtPlayer.Player.whoAmI
        );
        if (shareCounts == null)
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        foreach (var kvp in shareCounts)
            ApplyMarionetteSharedHit(
                naughtPlayer,
                Main.npc[kvp.Key],
                kvp.Value,
                damageDone,
                isTrueUltimateStrike,
                profile
            );
    }

    internal static Dictionary<int, int>? CollectMarionetteShareCounts(
        int sourceAnchorId,
        int ownerWhoAmI
    )
    {
        int cloneProjType = WeepProjectileKinds.NaughtCloneType;
        Dictionary<int, int>? shareCounts = null;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || CasterProjectile.Slot(p) != ownerWhoAmI
                || p.type != cloneProjType
                || p.ModProjectile is not NaughtClone clone
                || !clone.MarionetteTetherNPCs.Contains(WeepNpcRef.Of(sourceAnchorId))
            )
                continue;

            for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
            {
                NPC? target = clone.MarionetteTetherNPCs[t].Resolve();
                if (target == null || target.whoAmI == sourceAnchorId)
                    continue;

                int targetId = target.whoAmI;
                if (
                    !target.active
                    || target.friendly
                    || target.isLikeATownNPC
                    || (target.dontTakeDamage && target.type != NPCID.TargetDummy)
                )
                    continue;

                shareCounts ??= new Dictionary<int, int>();
                shareCounts.TryGetValue(targetId, out int count);
                shareCounts[targetId] = count + 1;
            }
        }

        return shareCounts;
    }

    private static void ApplyMarionetteSharedHit(
        NaughtPlayer naughtPlayer,
        NPC target,
        int cloneCount,
        int damageDone,
        bool isTrueUltimateStrike,
        NaughtBalanceProfile profile
    )
    {
        if (!target.active)
            return;

        int sharedDmg = CrimsonKnotCharmEngine.ComputeMarionetteSharedDamage(
            cloneCount,
            damageDone,
            isTrueUltimateStrike,
            profile
        );
        if (sharedDmg <= 0)
            return;

        naughtPlayer.StrikeNPC(
            target,
            sharedDmg,
            hitDirection: 0,
            crit: false,
            knockBack: 0f,
            damageType: WeepCompatibility.TrueMelee,
            damageVariation: false,
            applyHitModifiers: false,
            allowDamageShare: false
        );

        CrimsonKnotCharmEngine.ApplyMarionetteKnockbackDampen(target);
        WeepCueRouter.Emit(naughtPlayer, WeepCueId.MarionetteSharedHitSpark, target.Center);
        if (!Main.dedServ)
            CrimsonKnotCharmFx.PresentMarionetteSharedHitSparksClient(target.Center);
    }

    public int EvaluateRedOniMilestones(float currentRatio, bool canAward, NaughtPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.EnsureSession();
        return CrimsonKnotCharmEngine.EvaluateRedOniMilestones(
            redOniBySession,
            ref HighestObservedHpRatio,
            currentRatio,
            canAward,
            player.NetworkSession,
            RedOniThresholds
        );
    }

    public static void TriggerMilestoneFeedback(Player player, NPC? bossAnchor, int dreamGain)
    {
        if (player == null || !player.active)
            return;
        if (Main.netMode == NetmodeID.Server)
        {
            if (bossAnchor == null)
                return;
            WeepCueRouter.EmitTargeted(
                player.GetModPlayer<NaughtPlayer>(),
                WeepCueId.RedOniMilestone,
                bossAnchor.Center,
                WeepCueTarget.FromNpc(bossAnchor),
                value: dreamGain
            );
            return;
        }

        CrimsonKnotCharmFx.TriggerMilestoneFeedbackClient(player, bossAnchor, dreamGain);
    }

    public override void OnKill(NPC npc)
    {
        if (!WeepNet.Authority || npc == null)
            return;

        ResetTransientDebuffState();
        AwardKillRedOniMilestones(npc);

        NPC deadAnchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc) ?? npc;
        NaughtPlayer? naughtPlayer =
            contributor?.Player is { active: true, dead: false }
            && contributor.DebuffSession == contributorSession
                ? contributor
                : null;
        HashSet<int> marionetteSurvivors = CollectMarionetteSurvivorsOnKill(
            npc,
            deadAnchor.whoAmI,
            naughtPlayer
        );

        if (CrimsonKnotStacks <= 0)
            return;

        int basekitTargetWhoAmI = TransferKnotsOnKill(npc, naughtPlayer);
        TransferMarionetteSurvivorKnots(
            npc,
            naughtPlayer,
            marionetteSurvivors,
            basekitTargetWhoAmI
        );
        ClearCrimsonKnot();
    }

    private void ResetTransientDebuffState()
    {
        ClearCrucibleState();
        WitheredRiverFallbackTimer = 0;
        WitheredRiverVisualFade = 0f;
        WitheredRiverApplyFlash = 0f;
    }

    private void AwardKillRedOniMilestones(NPC npc)
    {
        if (
            npc.lifeMax <= 5
            || !CrimsonKnotTargeting.IsBossTarget(npc)
            || CrimsonKnotTargeting.IsVanillaEoWSegment(npc)
            || (CrimsonKnotTargeting.ResolveKnotAnchor(npc) ?? npc) != npc
        )
            return;

        foreach (Player player in Main.ActivePlayers)
        {
            var naught = player.GetModPlayer<NaughtPlayer>();
            if (
                player.dead
                || !NaughtPlayer.HasRedOniTrace
                || !naught.HasNaughtInInventory()
                || Vector2.DistanceSquared(player.Center, npc.Center) > 2400f * 2400f
            )
                continue;
            int crossed = EvaluateRedOniMilestones(0f, true, naught);
            if (crossed > 0)
            {
                int gain = crossed * WeepBalance.Active.RedOniMilestoneDream;
                naught.AddSlashedDream(gain);
                TriggerMilestoneFeedback(player, npc, gain);
            }
        }
    }

    private static HashSet<int> CollectMarionetteSurvivorsOnKill(
        NPC npc,
        int deadAnchorId,
        NaughtPlayer? naughtPlayer
    )
    {
        var survivors = new HashSet<int>();
        var deadAnchorRef = new WeepNpcRef(
            (ushort)deadAnchorId,
            Main.npc[deadAnchorId].GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
        );
        var deadNpcRef = new WeepNpcRef(
            (ushort)npc.whoAmI,
            npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
        );
        int cloneProjType = WeepProjectileKinds.NaughtCloneType;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || p.type != cloneProjType
                || p.ModProjectile is not NaughtClone clone
                || !(
                    (npc.whoAmI == deadAnchorId && clone.MarionetteTetherNPCs.Remove(deadAnchorRef))
                    || (npc.whoAmI != deadAnchorId && clone.MarionetteTetherNPCs.Remove(deadNpcRef))
                )
                || clone.Owner != naughtPlayer?.Player
            )
                continue;

            foreach (WeepNpcRef tether in clone.MarionetteTetherNPCs)
            {
                if (
                    tether.Resolve() is { } target
                    && target.whoAmI != deadAnchorId
                    && target.whoAmI != npc.whoAmI
                )
                    survivors.Add(target.whoAmI);
            }
        }
        return survivors;
    }

    private int TransferKnotsOnKill(NPC npc, NaughtPlayer? naughtPlayer)
    {
        if (naughtPlayer != null && naughtPlayer.HasBloodLotus)
        {
            IReadOnlyList<NPC> targets = FindTopHpEnemies(npc.Center, 2, 1800f, npc.whoAmI);
            foreach (var target in targets)
            {
                AddKnot(target, CrimsonKnotStacks, naughtPlayer);
                SendTransfer(naughtPlayer, npc, target);
            }

            NaughtBalanceProfile profile = WeepBalance.Active;
            float dmgMult =
                profile.BloodLotusBaseMult + profile.BloodLotusKnotMult * CrimsonKnotStacks;
            int projIdx = CasterProjectile.Spawn(
                naughtPlayer.Player.GetSource_FromThis(),
                npc.Center,
                Vector2.Zero,
                WeepProjectileKinds.BloodLotusShockwaveType,
                naughtPlayer.GetNaughtAbilityDamage(dmgMult),
                5f,
                naughtPlayer.Player.whoAmI,
                ai0: CrimsonKnotStacks
            );
            if (projIdx >= 0 && projIdx < Main.maxProjectiles)
                Main.projectile[projIdx].CritChance = naughtPlayer.GetNaughtCritChance();
            return -1;
        }

        NPC? singleTarget = NaughtPlayer.FindHighestHpEnemy(
            npc.Center,
            1800f,
            ignoreMaxedKnots: true,
            excludedAnchor: CrimsonKnotTargeting.ResolveKnotAnchor(npc) ?? npc
        );
        if (singleTarget != null && singleTarget.whoAmI != npc.whoAmI)
        {
            AddKnot(singleTarget, CrimsonKnotStacks, naughtPlayer);
            SendTransfer(naughtPlayer, npc, singleTarget);
            return singleTarget.whoAmI;
        }

        return -1;
    }

    private void TransferMarionetteSurvivorKnots(
        NPC npc,
        NaughtPlayer? naughtPlayer,
        HashSet<int> marionetteSurvivors,
        int basekitTargetWhoAmI
    )
    {
        if (naughtPlayer is not { HasShadowMarionette: true } || marionetteSurvivors.Count == 0)
            return;

        foreach (int survivorId in marionetteSurvivors)
        {
            if (survivorId == basekitTargetWhoAmI)
                continue;

            NPC survivor = Main.npc[survivorId];
            if (survivor.active)
            {
                AddKnot(survivor, CrimsonKnotStacks, naughtPlayer);
                SendTransfer(naughtPlayer, npc, survivor);
            }
        }
    }

    private static void SendTransfer(NaughtPlayer? source, NPC origin, NPC target)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            CrimsonKnotTransferBeam.SpawnBeam(
                origin.GetSource_FromThis(),
                origin.Center,
                target.whoAmI
            );
            return;
        }

        if (source == null)
        {
            float bestDistSq = DomainNet.MaxRadius * DomainNet.MaxRadius;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player candidate = Main.player[i];
                if (candidate is not { active: true })
                    continue;
                float distSq = Vector2.DistanceSquared(candidate.Center, origin.Center);
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    source = candidate.GetModPlayer<NaughtPlayer>();
                }
            }
        }
        if (source != null)
            WeepCueRouter.EmitTargeted(
                source,
                WeepCueId.KnotTransferBeam,
                origin.Center,
                WeepCueTarget.FromNpc(target)
            );
    }
}
