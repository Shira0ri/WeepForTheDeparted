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
    private static uint lastCrucibleOverlapFrame = uint.MaxValue;
    private static readonly HashSet<int> crucibleTouchedAnchors = new();
    private static readonly List<NaughtClone> crucibleActiveClones = new();

    public static float GetCrucibleDotMultiplier(int overlapCount) =>
        CrimsonKnotCharmEngine.GetCrucibleDotMultiplier(overlapCount);

    public static void RefreshCrucibleOverlapsIfNeeded()
    {
        if (!WeepNet.Authority || lastCrucibleOverlapFrame == Main.GameUpdateCount)
            return;

        lastCrucibleOverlapFrame = Main.GameUpdateCount;
        int crucibleDebuffType = CrimsonKnotCharmEngine.CrucibleDebuffType;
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

        float radiusSq = WeepBalance.CrucibleRadius * WeepBalance.CrucibleRadius;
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
    ) =>
        CrimsonKnotCharmEngine.ClearCruciblePerFrameState(
            ref data.CrucibleOverlapCount,
            data.crucibleOwners,
            preserveLiveOwners,
            slot => TryGetValidCrucibleOwner(slot, out _, resolveOwner)
        );

    private static void CollectCrucibleClones()
    {
        crucibleActiveClones.Clear();
        int cloneProjType = WeepProjectileKinds.NaughtCloneType;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != cloneProjType || p.ModProjectile is not NaughtClone clone)
                continue;

            Player? owner = clone.Owner;
            if (owner == null || !CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(owner))
                continue;

            NaughtPlayer ownerNaught = owner.GetModPlayer<NaughtPlayer>();
            if (!ownerNaught.HasShadowCrucible)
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
            if (!CrimsonKnotCharmEngine.IsCrucibleOverlapCandidate(npc, clonePos, radiusSq))
                continue;

            NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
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
                WeepBalance.MaxCrucibleClones,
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
    ) =>
        CrimsonKnotCharmEngine.RegisterCrucibleOverlapOwner(
            anchorData.crucibleOwners,
            ref anchorData.CrucibleOwnerWhoAmI,
            ownerWhoAmI,
            slot => TryGetValidCrucibleOwner(slot, out _, resolveOwner)
        );

    private static bool TryGetValidCrucibleOwner(
        int slot,
        out NaughtPlayer? naughtPlayer,
        Func<Player, NaughtPlayer?>? resolveOwner = null
    )
    {
        if (
            (uint)slot < Main.maxPlayers
            && CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(Main.player[slot])
        )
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

    private int FindLowestValidCrucibleOwner() =>
        CrimsonKnotCharmEngine.FindLowestValidCrucibleOwner(crucibleOwners, static slot =>
            TryGetValidCrucibleOwner(slot, out _)
        );

    internal static void HandleCrucibleOwnerDisconnect(NPC npc, CrimsonKnotGlobalNpc data, int slot)
    {
        data.crucibleOwners.Remove(slot);
        if (data.CrucibleOwnerWhoAmI != slot)
            return;
        data.CrucibleOwnerWhoAmI = data.FindLowestValidCrucibleOwner();
        if (data.CrucibleOwnerWhoAmI >= 0)
            return;
        if (WeepNet.Authority)
            ClearCrucibleOnAnchorAndSegments(npc, CrimsonKnotCharmEngine.CrucibleDebuffType);
        else
            data.ClearCrucibleState();
    }

    private void SyncCrucibleState(NPC npc)
    {
        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        int crucibleDebuffType = CrimsonKnotCharmEngine.CrucibleDebuffType;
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
            NaughtBalanceProfile profile = WeepBalance.Active;
            int maxCap = Math.Max(
                1,
                naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleWeaponCapMult)
            );
            int otherDebuffs = CrimsonKnotTargeting.CountUniqueDebuffs(npc, crucibleDebuffType);
            int floorPerDebuff = naughtPlayer.GetNaughtAbilityDamage(
                profile.CrucibleFloorPerDebuff
            );
            CrucibleDisplayedChargeRatio =
                CrimsonKnotCharmEngine.ComputeCrucibleDisplayedChargeRatio(
                    CrucibleAccumulatedDot,
                    otherDebuffs,
                    maxCap,
                    floorPerDebuff,
                    profile.CruciblePopRatio
                );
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

    public static void ClearCrucibleOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
    {
        if (anchor == null)
            return;

        if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            anchorData.ClearCrucibleState();

        CrimsonKnotCharmEngine.ClearCrucibleBuffsOnAnchorAndSegments(anchor, crucibleDebuffType);
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (
            !WeepNet.Authority
            || NihilityTimeStopSystem.IsFrozen
            || npc == null
            || !npc.active
            || npc.friendly
            || npc.isLikeATownNPC
            || (npc.dontTakeDamage && npc.type != NPCID.TargetDummy)
        )
            return;

        RefreshCrucibleOverlapsIfNeeded();

        NPC? targetAnchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (
            targetAnchor != null
            && targetAnchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
            && anchorData.CrucibleOverlapCount > 0
            && npc.lifeRegen < 0
        )
            CrimsonKnotCharmEngine.AmplifyCrucibleLifeRegen(
                npc,
                anchorData.CrucibleOverlapCount,
                ref damage,
                ref anchorData.CrucibleAccumulatedDot
            );
    }

    public static void DetonateShadowCrucibles(NaughtPlayer naughtPlayer)
    {
        if (naughtPlayer == null || !naughtPlayer.HasShadowCrucible || !WeepNet.Authority)
            return;

        int ownerWhoAmI = naughtPlayer.Player.whoAmI;
        NaughtBalanceProfile profile = WeepBalance.Active;
        int crucibleDebuffType = CrimsonKnotCharmEngine.CrucibleDebuffType;
        int maxCap = Math.Max(
            1,
            naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleWeaponCapMult)
        );
        int floorPerDebuff = naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleFloorPerDebuff);
        bool playedAudio = false;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            TryDetonateCrucibleAnchor(
                Main.npc[i],
                naughtPlayer,
                ownerWhoAmI,
                profile,
                crucibleDebuffType,
                maxCap,
                floorPerDebuff,
                ref playedAudio
            );
        }
    }

    private static void TryDetonateCrucibleAnchor(
        NPC npc,
        NaughtPlayer naughtPlayer,
        int ownerWhoAmI,
        NaughtBalanceProfile profile,
        int crucibleDebuffType,
        int maxCap,
        int floorPerDebuff,
        ref bool playedAudio
    )
    {
        if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
            return;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (
            anchor == null
            || anchor.whoAmI != npc.whoAmI
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
        )
            return;

        bool hasDebuff = anchor.HasBuff(crucibleDebuffType);
        if (
            !hasDebuff
            && anchorData.CrucibleAccumulatedDot <= 0f
            && !anchorData.CrucibleExposedThisCycle
        )
            return;

        if (anchorData.CrucibleOwnerWhoAmI >= 0 && anchorData.CrucibleOwnerWhoAmI != ownerWhoAmI)
            return;

        float accumulatedDot = anchorData.CrucibleAccumulatedDot;
        bool wasExposed = hasDebuff || anchorData.CrucibleExposedThisCycle;
        int otherDebuffs = CrimsonKnotTargeting.CountUniqueDebuffs(anchor, crucibleDebuffType);
        if (!wasExposed && accumulatedDot <= 0f)
        {
            ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);
            return;
        }

        int finalBurst = CrimsonKnotCharmEngine.ComputeCrucibleBurstDamage(
            anchor,
            accumulatedDot,
            otherDebuffs,
            profile,
            maxCap,
            floorPerDebuff
        );
        if (finalBurst <= 0)
        {
            ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);
            return;
        }

        NPC? hitTarget = CrimsonKnotCharmEngine.FindCrucibleHitTarget(
            anchor,
            naughtPlayer.Player.MountedCenter,
            Main.screenPosition,
            Main.netMode == NetmodeID.Server
        );
        if (hitTarget == null)
            return;

        ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);
        int dealt = StrikeCrucibleDetonation(naughtPlayer, hitTarget, finalBurst);
        if (dealt > 0)
        {
            if (Main.netMode == NetmodeID.Server)
                WeepCueRouter.EmitTargeted(
                    naughtPlayer,
                    WeepCueId.CrucibleDetonation,
                    hitTarget.Center,
                    WeepCueTarget.FromImpactSize(hitTarget.Size),
                    value: dealt
                );
            else if (!Main.dedServ)
                CrimsonKnotCharmFx.SpawnCrucibleDetonationFx(
                    hitTarget.Center,
                    finalBurst,
                    maxCap,
                    ref playedAudio
                );
        }
    }

    private static int StrikeCrucibleDetonation(
        NaughtPlayer naughtPlayer,
        NPC hitTarget,
        int finalBurst
    ) =>
        naughtPlayer.StrikeNPC(
            hitTarget,
            finalBurst,
            hitDirection: 0,
            crit: false,
            knockBack: 0f,
            damageType: WeepCompatibility.TrueMelee,
            damageVariation: false,
            applyHitModifiers: false,
            allowDamageShare: false,
            modifyHit: static (ref NPC.HitModifiers modifiers) =>
            {
                modifiers.DefenseEffectiveness *= 0f;
            }
        );
}
