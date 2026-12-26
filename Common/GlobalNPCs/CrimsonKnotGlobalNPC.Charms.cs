using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public static float GetCrucibleDotMultiplier(int overlapCount)
    {
        if (overlapCount <= 0)
            return 1f;

        var amps = WeepBalance.Active.CrucibleDotAmps;
        int idx = Math.Clamp(overlapCount, 1, amps.Length) - 1;
        return amps[idx];
    }

    public static void RefreshCrucibleOverlapsIfNeeded()
    {
        if (!WeepNet.Authority || lastCrucibleOverlapFrame == Main.GameUpdateCount)
            return;

        lastCrucibleOverlapFrame = Main.GameUpdateCount;
        int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
        CollectCrucibleClones();
        bool hasActiveClones = crucibleActiveClones.Count > 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var kd))
                ClearCruciblePerFrameState(kd, preserveLiveOwners: n.HasBuff(crucibleDebuffType));
        }

        if (!hasActiveClones)
            return;

        float radiusSq = NaughtClone.CrucibleRadius * NaughtClone.CrucibleRadius;
        for (int c = 0; c < crucibleActiveClones.Count; c++)
            AccumulateCrucibleOverlapsForClone(
                crucibleActiveClones[c],
                radiusSq,
                crucibleDebuffType
            );
    }

    internal static void ClearCruciblePerFrameState(
        CrimsonKnotGlobalNpc data,
        bool preserveLiveOwners = false,
        Func<Player, NaughtPlayer?>? resolveOwner = null
    )
    {
        data.CrucibleOverlapCount = 0;
        if (preserveLiveOwners)
            data.PruneInvalidCrucibleOwners(resolveOwner);
        else
            data.crucibleOwners.Clear();
    }

    private static void CollectCrucibleClones()
    {
        crucibleActiveClones.Clear();
        int cloneProjType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != cloneProjType || p.ModProjectile is not NaughtClone clone)
                continue;

            Player? owner = clone.Owner;
            if (owner == null || !IsEligibleCruciblePlayer(owner))
                continue;

            var ownerNaught = owner.GetModPlayer<NaughtPlayer>();
            if (ownerNaught == null || !ownerNaught.HasShadowCrucible)
                continue;

            clone.CrucibleActiveOverlapMax = 0;
            clone.CrucibleHasBurningTarget = false;
            crucibleActiveClones.Add(clone);
        }
    }

    private static void AccumulateCrucibleOverlapsForClone(
        NaughtClone clone,
        float radiusSq,
        int crucibleDebuffType
    )
    {
        if (clone.Owner is not { } owner)
            return;

        Vector2 clonePos = clone.Projectile.Center;
        int ownerWhoAmI = owner.whoAmI;
        int desiredBuffTicks = Math.Max(15, clone.Projectile.timeLeft + 15);
        crucibleTouchedAnchors.Clear();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (
                !npc.active
                || npc.friendly
                || npc.isLikeATownNPC
                || npc.lifeMax <= 5
                || (npc.dontTakeDamage && npc.type != NPCID.TargetDummy)
                || Vector2.DistanceSquared(clonePos, npc.Hitbox.ClosestPointInRect(clonePos))
                    >= radiusSq
            )
                continue;

            NPC? anchor = ResolveKnotAnchor(npc);
            if (
                anchor == null
                || !anchor.active
                || (anchor.dontTakeDamage && anchor.type != NPCID.TargetDummy)
                || !crucibleTouchedAnchors.Add(anchor.whoAmI)
                || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
            )
                continue;

            RegisterCrucibleOverlapOwner(anchorData, ownerWhoAmI);
            anchorData.CrucibleOverlapCount = Math.Min(
                NaughtClone.MaxCrucibleClones,
                anchorData.CrucibleOverlapCount + 1
            );
            anchorData.CrucibleExposedThisCycle = true;

            if (
                Main.netMode != NetmodeID.MultiplayerClient
                && AttributedNpcDebuffSystem.ReadRemaining(anchor, crucibleDebuffType)
                    < clone.Projectile.timeLeft + 2
            )
                AttributedNpcDebuffSystem.Apply(
                    clone.Owner,
                    anchor,
                    crucibleDebuffType,
                    desiredBuffTicks
                );
        }
    }

    internal static void RegisterCrucibleOverlapOwner(
        CrimsonKnotGlobalNpc anchorData,
        int ownerWhoAmI,
        Func<Player, NaughtPlayer?>? resolveOwner = null
    )
    {
        anchorData.crucibleOwners.Add(ownerWhoAmI);
        if (
            anchorData.CrucibleOwnerWhoAmI < 0
            || !TryGetValidCrucibleOwner(anchorData.CrucibleOwnerWhoAmI, out _, resolveOwner)
        )
            anchorData.CrucibleOwnerWhoAmI = ownerWhoAmI;
    }

    internal static bool IsEligibleCruciblePlayer(Player? player) =>
        player is { active: true, dead: false, ghost: false };

    private static bool TryGetValidCrucibleOwner(
        int slot,
        out NaughtPlayer? naughtPlayer,
        Func<Player, NaughtPlayer?>? resolveOwner = null
    )
    {
        if ((uint)slot < Main.maxPlayers && IsEligibleCruciblePlayer(Main.player[slot]))
        {
            Player player = Main.player[slot];
            NaughtPlayer? candidate = null;
            if (resolveOwner != null)
                candidate = resolveOwner(player);
            else if (player.TryGetModPlayer(out NaughtPlayer resolved))
                candidate = resolved;

            if (candidate is { HasShadowCrucible: true })
            {
                naughtPlayer = candidate;
                return true;
            }
        }

        naughtPlayer = null;
        return false;
    }

    private void PruneInvalidCrucibleOwners(Func<Player, NaughtPlayer?>? resolveOwner = null)
    {
        crucibleOwners.RemoveWhere(slot => !TryGetValidCrucibleOwner(slot, out _, resolveOwner));
    }

    private int FindLowestValidCrucibleOwner()
    {
        PruneInvalidCrucibleOwners();
        return crucibleOwners.Count == 0 ? -1 : crucibleOwners.Min();
    }

    private void SyncCrucibleState(NPC npc)
    {
        NPC? anchor = ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
        bool hasDebuff = npc.HasBuff(crucibleDebuffType);

        bool hasValidOwner = TryGetValidCrucibleOwner(
            CrucibleOwnerWhoAmI,
            out NaughtPlayer? naughtPlayer
        );
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            && !hasValidOwner
            && (CrucibleOwnerWhoAmI >= 0 || crucibleOwners.Count > 0)
        )
        {
            CrucibleOwnerWhoAmI = FindLowestValidCrucibleOwner();
            hasValidOwner = TryGetValidCrucibleOwner(CrucibleOwnerWhoAmI, out naughtPlayer);
            if (!hasValidOwner)
            {
                ClearCrucibleOnAnchorAndSegments(npc, crucibleDebuffType);
                return;
            }
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && naughtPlayer == null && hasDebuff)
        {
            ClearCrucibleOnAnchorAndSegments(npc, crucibleDebuffType);
            return;
        }

        if (!hasDebuff && CrucibleOverlapCount == 0)
        {
            ClearCrucibleState();
            return;
        }

        if (hasDebuff && hasValidOwner && naughtPlayer != null)
        {
            var profile = WeepBalance.Active;
            int maxCap = Math.Max(
                1,
                naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleWeaponCapMult)
            );
            int otherDebuffs = NaughtPlayer.CountUniqueDebuffsAcrossTarget(npc, crucibleDebuffType);
            int floorBurst =
                Math.Min(otherDebuffs, 4)
                * naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleFloorPerDebuff);
            float projected = Math.Max(
                CrucibleAccumulatedDot * profile.CruciblePopRatio,
                floorBurst
            );
            CrucibleDisplayedChargeRatio = MathHelper.Clamp(projected / maxCap, 0f, 1f);
        }
    }

    internal void ClearCrucibleState()
    {
        CrucibleAccumulatedDot = 0f;
        CrucibleOverlapCount = 0;
        CrucibleExposedThisCycle = false;
        CrucibleDisplayedChargeRatio = 0f;
        CrucibleOwnerWhoAmI = -1;
        crucibleOwners.Clear();
    }

    internal static void ClearCrucibleBuffsOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
    {
        if (crucibleDebuffType <= 0)
            return;

        int anchorIdx = anchor.FindBuffIndex(crucibleDebuffType);
        if (anchorIdx >= 0)
            anchor.DelBuff(anchorIdx);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (seg.active && seg.realLife == anchor.whoAmI)
            {
                int segIdx = seg.FindBuffIndex(crucibleDebuffType);
                if (segIdx >= 0)
                    seg.DelBuff(segIdx);
            }
        }
    }

    public static void ClearCrucibleOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
    {
        if (anchor == null)
            return;

        if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            anchorData.ClearCrucibleState();

        ClearCrucibleBuffsOnAnchorAndSegments(anchor, crucibleDebuffType);
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (!WeepNet.Authority)
            return;
        if (
            NihilityTimeStopSystem.IsFrozen
            || npc == null
            || !npc.active
            || npc.friendly
            || npc.isLikeATownNPC
        )
            return;

        bool isDummy = npc.type == NPCID.TargetDummy;
        if (npc.dontTakeDamage && !isDummy)
            return;

        RefreshCrucibleOverlapsIfNeeded();

        NPC? targetAnchor = ResolveKnotAnchor(npc);
        if (
            targetAnchor != null
            && targetAnchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
            && anchorData.CrucibleOverlapCount > 0
            && npc.lifeRegen < 0
        )
        {
            float dotMult = GetCrucibleDotMultiplier(anchorData.CrucibleOverlapCount);
            int baseNegRegen = npc.lifeRegen == int.MinValue ? int.MaxValue : -npc.lifeRegen;
            float amplifiedRaw = MathF.Round(baseNegRegen * dotMult);
            int amplifiedNegRegen = !float.IsFinite(amplifiedRaw)
                ? int.MaxValue
                : Math.Max(baseNegRegen, (int)MathF.Min(amplifiedRaw, int.MaxValue));
            npc.lifeRegen = -amplifiedNegRegen;

            if (damage > 0)
            {
                float dmgRaw = MathF.Round(damage * dotMult);
                damage = !float.IsFinite(dmgRaw)
                    ? int.MaxValue
                    : Math.Max(1, (int)MathF.Min(dmgRaw, int.MaxValue));
            }

            anchorData.CrucibleAccumulatedDot += amplifiedNegRegen / 120f;
        }
    }
}
