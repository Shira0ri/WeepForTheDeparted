using System;
using System.Collections.Generic;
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
    public static float GetCrucibleDotMultiplier(int overlapCount) =>
        CrimsonKnotCharmEngine.GetCrucibleDotMultiplier(overlapCount);

    public static void RefreshCrucibleOverlapsIfNeeded()
    {
        uint gameUpdateCount = Main.GameUpdateCount;
        bool isAuthority = WeepNet.Authority;
        if (!CrimsonKnotCrucibleController.NeedsOverlapRefresh(isAuthority, gameUpdateCount))
            return;

        var callbacks = new CrimsonKnotCrucibleController.OverlapCallbacks(
            CollectCrucibleClones,
            static (npc, preserveLiveOwners) =>
            {
                if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var kd))
                    ClearCruciblePerFrameState(kd, preserveLiveOwners);
            },
            static (anchor, ownerWhoAmI) =>
            {
                if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
                    return false;
                RegisterCrucibleOverlapOwner(anchorData, ownerWhoAmI);
                anchorData.CrucibleOverlapCount = Math.Min(
                    WeepBalance.MaxCrucibleClones,
                    anchorData.CrucibleOverlapCount + 1
                );
                anchorData.CrucibleExposedThisCycle = true;
                return true;
            },
            AttributedNpcDebuffSystem.ReadRemaining,
            static (owner, anchor, debuffType, ticks) =>
                AttributedNpcDebuffSystem.Apply(owner, anchor, debuffType, ticks)
        );
        CrimsonKnotCrucibleController.RefreshOverlapsIfNeeded(
            isAuthority,
            gameUpdateCount,
            Main.netMode == NetmodeID.MultiplayerClient,
            CrimsonKnotCharmEngine.CrucibleDebuffType,
            in callbacks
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

    private static void CollectCrucibleClones(
        List<CrimsonKnotCrucibleController.CloneSample> output
    )
    {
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
            output.Add(new CrimsonKnotCrucibleController.CloneSample(owner, p.Center, p.timeLeft));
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
            int floorPerDebuff = naughtPlayer.GetNaughtAbilityDamage(
                profile.CrucibleFloorPerDebuff
            );
            CrucibleDisplayedChargeRatio = CrimsonKnotCrucibleController.ComputeChargeRatio(
                npc,
                crucibleDebuffType,
                CrucibleAccumulatedDot,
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
            !CrimsonKnotCrucibleController.IsLifeRegenCandidate(
                npc,
                WeepNet.Authority,
                NihilityTimeStopSystem.IsFrozen
            )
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

        NaughtBalanceProfile profile = WeepBalance.Active;
        int maxCap = Math.Max(
            1,
            naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleWeaponCapMult)
        );
        int floorPerDebuff = naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleFloorPerDebuff);
        bool playedAudio = false;
        var context = new CrimsonKnotCrucibleController.DetonationContext(
            naughtPlayer.Player,
            naughtPlayer.Player.whoAmI,
            profile,
            CrimsonKnotCharmEngine.CrucibleDebuffType,
            maxCap,
            floorPerDebuff,
            Main.netMode == NetmodeID.MultiplayerClient,
            Main.netMode == NetmodeID.Server,
            Main.dedServ,
            static anchor =>
                anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
                    ? new CrimsonKnotCrucibleController.AnchorState(
                        true,
                        anchorData.CrucibleOwnerWhoAmI,
                        anchorData.CrucibleAccumulatedDot,
                        anchorData.CrucibleExposedThisCycle
                    )
                    : default,
            ClearCrucibleOnAnchorAndSegments,
            (hitTarget, finalBurst) =>
                StrikeCrucibleDetonation(naughtPlayer, hitTarget, finalBurst),
            (hitTarget, dealt) =>
                WeepCueRouter.EmitTargeted(
                    naughtPlayer,
                    WeepCueId.CrucibleDetonation,
                    hitTarget.Center,
                    WeepCueTarget.FromImpactSize(hitTarget.Size),
                    value: dealt
                )
        );

        for (int i = 0; i < Main.maxNPCs; i++)
            CrimsonKnotCrucibleController.TryDetonateAnchor(
                Main.npc[i],
                in context,
                ref playedAudio
            );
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
