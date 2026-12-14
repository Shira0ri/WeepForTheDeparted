using System;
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
        CollectCrucibleClones();
        if (crucibleActiveClones.Count == 0)
            return;

        float radiusSq = NaughtClone.CrucibleRadius * NaughtClone.CrucibleRadius;
        int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
        for (int c = 0; c < crucibleActiveClones.Count; c++)
            AccumulateCrucibleOverlapsForClone(
                crucibleActiveClones[c],
                radiusSq,
                crucibleDebuffType
            );
    }

    private static void CollectCrucibleClones()
    {
        crucibleActiveClones.Clear();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var kd))
                kd.CrucibleOverlapCount = 0;
        }

        int cloneProjType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != cloneProjType || p.ModProjectile is not NaughtClone clone)
                continue;

            Player? owner = clone.Owner;
            if (owner == null || !owner.active || owner.dead)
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

            if (
                anchorData.CrucibleOverlapCount == 0
                || ownerWhoAmI < anchorData.CrucibleOwnerWhoAmI
            )
                anchorData.CrucibleOwnerWhoAmI = ownerWhoAmI;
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

    private void SyncCrucibleState(NPC npc)
    {
        NPC? anchor = ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
        bool hasDebuff = npc.HasBuff(crucibleDebuffType);

        NaughtPlayer? naughtPlayer =
            (uint)CrucibleOwnerWhoAmI < Main.maxPlayers
            && Main.player[CrucibleOwnerWhoAmI] is { active: true } owner
                ? owner.GetModPlayer<NaughtPlayer>()
                : null;
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            && naughtPlayer != null
            && !naughtPlayer.HasShadowCrucible
        )
        {
            ClearCrucibleOnAnchorAndSegments(npc, crucibleDebuffType);
            return;
        }

        if (!hasDebuff && CrucibleOverlapCount == 0)
        {
            CrucibleAccumulatedDot = 0f;
            CrucibleExposedThisCycle = false;
            CrucibleDisplayedChargeRatio = 0f;
            CrucibleOwnerWhoAmI = -1;
            return;
        }

        if (hasDebuff && naughtPlayer != null && naughtPlayer.HasShadowCrucible)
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

    public static void ClearCrucibleOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
    {
        if (anchor == null)
            return;

        if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
        {
            anchorData.CrucibleAccumulatedDot = 0f;
            anchorData.CrucibleOverlapCount = 0;
            anchorData.CrucibleExposedThisCycle = false;
            anchorData.CrucibleDisplayedChargeRatio = 0f;
            anchorData.CrucibleOwnerWhoAmI = -1;
        }

        int anchorIdx = anchor.FindBuffIndex(crucibleDebuffType);
        if (anchorIdx >= 0)
        {
            anchor.DelBuff(anchorIdx);
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (seg.active && seg.realLife == anchor.whoAmI)
            {
                int segIdx = seg.FindBuffIndex(crucibleDebuffType);
                if (segIdx >= 0)
                {
                    seg.DelBuff(segIdx);
                }
            }
        }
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
            int baseNegRegen = -npc.lifeRegen;
            int amplifiedNegRegen = Math.Max(
                baseNegRegen,
                (int)MathF.Round(baseNegRegen * dotMult)
            );
            npc.lifeRegen = -amplifiedNegRegen;

            if (damage > 0)
            {
                damage = Math.Max(1, (int)MathF.Round(damage * dotMult));
            }

            anchorData.CrucibleAccumulatedDot += amplifiedNegRegen / 120f;
        }
    }
}
