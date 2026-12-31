using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal sealed class CrimsonKnotMarionetteController
{
    internal delegate bool CloneTetherReader(
        Projectile projectile,
        out int ownerSlot,
        out Player? owner,
        out List<WeepNpcRef> tethers
    );

    internal readonly record struct SharedHitCallbacks(
        Action<NPC, int> StrikeTarget,
        Action<Vector2> EmitHitSpark
    );

    internal readonly HashSet<int> SharedDebuffs = new();
    internal int TetherCount;
    internal Vector2 TetherAnchorSum = Vector2.Zero;

    internal void Reset()
    {
        SharedDebuffs.Clear();
        ClearTetherAccumulation();
    }

    internal void ClearTetherAccumulation()
    {
        TetherCount = 0;
        TetherAnchorSum = Vector2.Zero;
    }

    internal void PruneExpiredDebuffs(NPC npc)
    {
        if (SharedDebuffs.Count == 0 || npc == null || !npc.active)
            return;

        SharedDebuffs.RemoveWhere(type => !npc.HasBuff(type));
    }

    internal static void PropagateDamage(
        NPC sourceNpc,
        int ownerWhoAmI,
        int damageDone,
        bool isTrueUltimateStrike,
        CloneTetherReader readClone,
        in SharedHitCallbacks callbacks
    )
    {
        Span<int> countsByNpc = stackalloc int[Main.maxNPCs];
        Span<int> targetIds = stackalloc int[Main.maxNPCs];
        int targetCount = CollectShareCounts(
            (CrimsonKnotTargeting.ResolveKnotAnchor(sourceNpc) ?? sourceNpc).whoAmI,
            ownerWhoAmI,
            countsByNpc,
            targetIds,
            readClone
        );
        if (targetCount == 0)
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        for (int i = 0; i < targetCount; i++)
        {
            int targetId = targetIds[i];
            ApplySharedHit(
                Main.npc[targetId],
                countsByNpc[targetId],
                damageDone,
                isTrueUltimateStrike,
                profile,
                in callbacks
            );
        }
    }

    internal static int CollectShareCounts(
        int sourceAnchorId,
        int ownerWhoAmI,
        Span<int> countsByNpc,
        Span<int> targetIds,
        CloneTetherReader readClone
    )
    {
        int targetCount = 0;
        var sourceAnchorRef = WeepNpcRef.Of(sourceAnchorId);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || !readClone(p, out int cloneOwnerSlot, out _, out List<WeepNpcRef> tethers)
                || cloneOwnerSlot != ownerWhoAmI
                || !tethers.Contains(sourceAnchorRef)
            )
                continue;

            for (int t = 0; t < tethers.Count; t++)
            {
                NPC? target = tethers[t].Resolve();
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

    private static void ApplySharedHit(
        NPC target,
        int cloneCount,
        int damageDone,
        bool isTrueUltimateStrike,
        NaughtBalanceProfile profile,
        in SharedHitCallbacks callbacks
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

        callbacks.StrikeTarget(target, sharedDmg);
        CrimsonKnotCharmEngine.ApplyMarionetteKnockbackDampen(target);
        callbacks.EmitHitSpark(target.Center);
        if (!Main.dedServ)
            CrimsonKnotPresentationBridge.PresentMarionetteSharedHitSparksClient(target.Center);
    }

    internal static int CollectSurvivorsOnKill(
        NPC npc,
        int deadAnchorId,
        uint deadNpcGeneration,
        uint deadAnchorGeneration,
        Player? owner,
        Span<int> destination,
        CloneTetherReader readClone
    )
    {
        Span<bool> seen = stackalloc bool[Main.maxNPCs];
        int count = 0;
        var deadAnchorRef = new WeepNpcRef((ushort)deadAnchorId, deadAnchorGeneration);
        var deadNpcRef = new WeepNpcRef((ushort)npc.whoAmI, deadNpcGeneration);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || !readClone(p, out _, out Player? cloneOwner, out List<WeepNpcRef> tethers)
                || !(
                    (npc.whoAmI == deadAnchorId && tethers.Remove(deadAnchorRef))
                    || (npc.whoAmI != deadAnchorId && tethers.Remove(deadNpcRef))
                )
                || cloneOwner != owner
            )
                continue;

            foreach (WeepNpcRef tether in tethers)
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

    internal static void TransferSurvivorKnots(
        ReadOnlySpan<int> marionetteSurvivors,
        int basekitTargetWhoAmI,
        Action<NPC> transferToSurvivor
    )
    {
        if (marionetteSurvivors.IsEmpty)
            return;

        foreach (int survivorId in marionetteSurvivors)
        {
            if (survivorId == basekitTargetWhoAmI)
                continue;

            NPC survivor = Main.npc[survivorId];
            if (survivor.active)
                transferToSurvivor(survivor);
        }
    }
}
