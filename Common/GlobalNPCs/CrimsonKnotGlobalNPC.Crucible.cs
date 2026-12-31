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
                    kd.Crucible.ClearPerFrameState(preserveLiveOwners, static slot =>
                        TryGetValidCrucibleOwner(slot, out _)
                    );
            },
            static (anchor, ownerWhoAmI) =>
            {
                if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
                    return false;
                anchorData.Crucible.RegisterOverlapTouch(ownerWhoAmI, static slot =>
                    TryGetValidCrucibleOwner(slot, out _)
                );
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

    internal static bool TryGetValidCrucibleOwner(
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

    private void SyncCrucibleState(NPC npc) =>
        Crucible.SyncState(
            npc,
            Main.netMode == NetmodeID.MultiplayerClient,
            static slot => TryGetValidCrucibleOwner(slot, out _),
            static ownerSlot =>
            {
                NaughtPlayer naughtPlayer = Main.player[ownerSlot].GetModPlayer<NaughtPlayer>();
                NaughtBalanceProfile profile = WeepBalance.Active;
                return new CrimsonKnotCrucibleController.ChargeParams(
                    Math.Max(1, naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleWeaponCapMult)),
                    naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleFloorPerDebuff),
                    profile.CruciblePopRatio
                );
            },
            ClearCrucibleOnAnchorAndSegments
        );

    public static void ClearCrucibleOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
    {
        if (anchor == null)
            return;

        if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            anchorData.Crucible.ClearState();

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
            && anchorData.Crucible.OverlapCount > 0
            && npc.lifeRegen < 0
        )
            anchorData.Crucible.AmplifyLifeRegen(npc, ref damage);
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
                    ? anchorData.Crucible.ToAnchorState()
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
