using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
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

        Span<int> countsByNpc = stackalloc int[Main.maxNPCs];
        Span<int> targetIds = stackalloc int[Main.maxNPCs];
        int targetCount = CollectMarionetteShareCounts(
            (CrimsonKnotTargeting.ResolveKnotAnchor(sourceNpc) ?? sourceNpc).whoAmI,
            naughtPlayer.Player.whoAmI,
            countsByNpc,
            targetIds
        );
        if (targetCount == 0)
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        for (int i = 0; i < targetCount; i++)
        {
            int targetId = targetIds[i];
            ApplyMarionetteSharedHit(
                naughtPlayer,
                Main.npc[targetId],
                countsByNpc[targetId],
                damageDone,
                isTrueUltimateStrike,
                profile
            );
        }
    }

    internal static int CollectMarionetteShareCounts(
        int sourceAnchorId,
        int ownerWhoAmI,
        Span<int> countsByNpc,
        Span<int> targetIds
    )
    {
        int cloneProjType = WeepProjectileKinds.NaughtCloneType;
        int targetCount = 0;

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
                    (uint)targetId >= (uint)countsByNpc.Length
                    || !target.active
                    || target.friendly
                    || target.isLikeATownNPC
                    || (target.dontTakeDamage && target.type != NPCID.TargetDummy)
                )
                    continue;

                if (countsByNpc[targetId] == 0 && targetCount < targetIds.Length)
                    targetIds[targetCount++] = targetId;
                countsByNpc[targetId]++;
            }
        }

        return targetCount;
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
            CrimsonKnotPresentationBridge.PresentMarionetteSharedHitSparksClient(target.Center);
    }

    private static int CollectMarionetteSurvivorsOnKill(
        NPC npc,
        int deadAnchorId,
        NaughtPlayer? naughtPlayer,
        Span<int> destination
    )
    {
        Span<bool> seen = stackalloc bool[Main.maxNPCs];
        int count = 0;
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
                    && (uint)target.whoAmI < (uint)seen.Length
                    && !seen[target.whoAmI]
                    && count < destination.Length
                )
                {
                    seen[target.whoAmI] = true;
                    destination[count++] = target.whoAmI;
                }
            }
        }
        return count;
    }

    private void TransferMarionetteSurvivorKnots(
        NPC npc,
        NaughtPlayer? naughtPlayer,
        ReadOnlySpan<int> marionetteSurvivors,
        int basekitTargetWhoAmI
    )
    {
        if (naughtPlayer is not { HasShadowMarionette: true } || marionetteSurvivors.IsEmpty)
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
}
