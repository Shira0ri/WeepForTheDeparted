using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal sealed class CrimsonKnotCrucibleController
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ChargeParams(int MaxCap, int FloorPerDebuff, float PopRatio);

    internal int OverlapCount;
    internal int OwnerWhoAmI = -1;
    internal float AccumulatedDot;
    internal bool ExposedThisCycle;
    internal float DisplayedChargeRatio;
    internal readonly HashSet<int> Owners = new();

    internal void ClearState()
    {
        AccumulatedDot = 0f;
        OverlapCount = 0;
        ExposedThisCycle = false;
        DisplayedChargeRatio = 0f;
        OwnerWhoAmI = -1;
        Owners.Clear();
    }

    internal void ClearPerFrameState(bool preserveLiveOwners, Func<int, bool> isValidOwner) =>
        CrimsonKnotCharmEngine.ClearCruciblePerFrameState(
            ref OverlapCount,
            Owners,
            preserveLiveOwners,
            isValidOwner
        );

    internal void RegisterOverlapOwner(int ownerWhoAmI, Func<int, bool> isValidOwner) =>
        CrimsonKnotCharmEngine.RegisterCrucibleOverlapOwner(
            Owners,
            ref OwnerWhoAmI,
            ownerWhoAmI,
            isValidOwner
        );

    internal void RegisterOverlapTouch(int ownerWhoAmI, Func<int, bool> isValidOwner)
    {
        RegisterOverlapOwner(ownerWhoAmI, isValidOwner);
        OverlapCount = Math.Min(WeepBalance.MaxCrucibleClones, OverlapCount + 1);
        ExposedThisCycle = true;
    }

    internal int FindLowestValidOwner(Func<int, bool> isValidOwner) =>
        CrimsonKnotCharmEngine.FindLowestValidCrucibleOwner(Owners, isValidOwner);

    internal void HandleOwnerDisconnect(
        NPC npc,
        int slot,
        bool isAuthority,
        Func<int, bool> isValidOwner,
        Action<NPC, int> clearAnchorAndSegments
    )
    {
        Owners.Remove(slot);
        if (OwnerWhoAmI != slot)
            return;
        OwnerWhoAmI = FindLowestValidOwner(isValidOwner);
        if (OwnerWhoAmI >= 0)
            return;
        if (isAuthority)
            clearAnchorAndSegments(npc, CrimsonKnotCharmEngine.CrucibleDebuffType);
        else
            ClearState();
    }

    internal void SyncState(
        NPC npc,
        bool isClient,
        Func<int, bool> isValidOwner,
        Func<int, ChargeParams> readChargeParams,
        Action<NPC, int> clearAnchorAndSegments
    )
    {
        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        int crucibleDebuffType = CrimsonKnotCharmEngine.CrucibleDebuffType;
        bool hasDebuff = npc.HasBuff(crucibleDebuffType);
        bool hasValidOwner = isValidOwner(OwnerWhoAmI);

        if (!isClient && !hasValidOwner && (OwnerWhoAmI >= 0 || Owners.Count > 0))
        {
            OwnerWhoAmI = FindLowestValidOwner(isValidOwner);
            hasValidOwner = isValidOwner(OwnerWhoAmI);
            if (!hasValidOwner)
            {
                clearAnchorAndSegments(npc, crucibleDebuffType);
                return;
            }
        }

        if (!isClient && !hasValidOwner && hasDebuff)
        {
            clearAnchorAndSegments(npc, crucibleDebuffType);
            return;
        }

        if (!hasDebuff && OverlapCount == 0)
        {
            ClearState();
            return;
        }

        if (hasDebuff && hasValidOwner)
        {
            ChargeParams charge = readChargeParams(OwnerWhoAmI);
            DisplayedChargeRatio = ComputeChargeRatio(
                npc,
                crucibleDebuffType,
                AccumulatedDot,
                charge.MaxCap,
                charge.FloorPerDebuff,
                charge.PopRatio
            );
        }
    }

    internal AnchorState ToAnchorState() =>
        new(true, OwnerWhoAmI, AccumulatedDot, ExposedThisCycle);

    internal void AmplifyLifeRegen(NPC npc, ref int damage) =>
        CrimsonKnotCharmEngine.AmplifyCrucibleLifeRegen(
            npc,
            OverlapCount,
            ref damage,
            ref AccumulatedDot
        );

    internal readonly record struct CloneSample(Player Owner, Vector2 Center, int TimeLeft);

    internal readonly record struct AnchorState(
        bool Eligible,
        int OwnerWhoAmI,
        float AccumulatedDot,
        bool ExposedThisCycle
    );

    internal readonly record struct OverlapCallbacks(
        Action<List<CloneSample>> CollectClones,
        Action<NPC, bool> ClearPerFrameState,
        Func<NPC, int, bool> OnAnchorTouched,
        Func<NPC, int, int> ReadRemainingDebuff,
        Action<Player, NPC, int, int> ApplyDebuff
    );

    internal readonly record struct DetonationContext(
        Player OwnerPlayer,
        int OwnerWhoAmI,
        NaughtBalanceProfile Profile,
        int CrucibleDebuffType,
        int MaxCap,
        int FloorPerDebuff,
        bool IsClient,
        bool IsServer,
        bool IsDedServ,
        Func<NPC, AnchorState> InspectAnchor,
        Action<NPC, int> ClearAnchor,
        Func<NPC, int, int> StrikeTarget,
        Action<NPC, int> EmitServerCue
    );

    private static uint lastCrucibleOverlapFrame = uint.MaxValue;
    private static readonly HashSet<int> crucibleTouchedAnchors = new();
    private static readonly List<CloneSample> activeClones = new();

    internal static void ResetStatics()
    {
        lastCrucibleOverlapFrame = uint.MaxValue;
        crucibleTouchedAnchors.Clear();
        activeClones.Clear();
    }

    internal static bool NeedsOverlapRefresh(bool isAuthority, uint gameUpdateCount) =>
        isAuthority && lastCrucibleOverlapFrame != gameUpdateCount;

    internal static void RefreshOverlapsIfNeeded(
        bool isAuthority,
        uint gameUpdateCount,
        bool isClient,
        int crucibleDebuffType,
        in OverlapCallbacks callbacks
    )
    {
        if (!NeedsOverlapRefresh(isAuthority, gameUpdateCount))
            return;

        lastCrucibleOverlapFrame = gameUpdateCount;
        activeClones.Clear();
        callbacks.CollectClones(activeClones);
        bool hasActiveClones = activeClones.Count > 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active)
                callbacks.ClearPerFrameState(n, n.HasBuff(crucibleDebuffType));
        }

        if (!hasActiveClones)
            return;

        float radiusSq = WeepBalance.CrucibleRadius * WeepBalance.CrucibleRadius;
        for (int c = 0; c < activeClones.Count; c++)
            AccumulateOverlapsForClone(
                activeClones[c],
                radiusSq,
                crucibleDebuffType,
                isClient,
                in callbacks
            );
    }

    private static void AccumulateOverlapsForClone(
        in CloneSample clone,
        float radiusSq,
        int crucibleDebuffType,
        bool isClient,
        in OverlapCallbacks callbacks
    )
    {
        int ownerWhoAmI = clone.Owner.whoAmI;
        int desiredBuffTicks = Math.Max(15, clone.TimeLeft + 15);
        crucibleTouchedAnchors.Clear();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!CrimsonKnotCharmEngine.IsCrucibleOverlapCandidate(npc, clone.Center, radiusSq))
                continue;

            NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
            if (
                anchor == null
                || !anchor.active
                || (anchor.dontTakeDamage && anchor.type != NPCID.TargetDummy)
                || !crucibleTouchedAnchors.Add(anchor.whoAmI)
            )
                continue;

            if (!callbacks.OnAnchorTouched(anchor, ownerWhoAmI))
                continue;

            if (
                !isClient
                && callbacks.ReadRemainingDebuff(anchor, crucibleDebuffType) < clone.TimeLeft + 2
            )
                callbacks.ApplyDebuff(clone.Owner, anchor, crucibleDebuffType, desiredBuffTicks);
        }
    }

    internal static float ComputeChargeRatio(
        NPC npc,
        int crucibleDebuffType,
        float accumulatedDot,
        int maxCap,
        int floorPerDebuff,
        float popRatio
    )
    {
        int otherDebuffs = CrimsonKnotTargeting.CountUniqueDebuffs(npc, crucibleDebuffType);
        return CrimsonKnotCharmEngine.ComputeCrucibleDisplayedChargeRatio(
            accumulatedDot,
            otherDebuffs,
            maxCap,
            floorPerDebuff,
            popRatio
        );
    }

    internal static bool IsLifeRegenCandidate(NPC? npc, bool isAuthority, bool isTimeFrozen) =>
        isAuthority
        && !isTimeFrozen
        && npc != null
        && npc.active
        && !npc.friendly
        && !npc.isLikeATownNPC
        && (!npc.dontTakeDamage || npc.type == NPCID.TargetDummy);

    internal static void TryDetonateAnchor(
        NPC npc,
        in DetonationContext context,
        ref bool playedAudio
    )
    {
        if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
            return;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        AnchorState state = context.InspectAnchor(anchor);
        if (!state.Eligible)
            return;

        bool hasDebuff = anchor.HasBuff(context.CrucibleDebuffType);
        if (!hasDebuff && state.AccumulatedDot <= 0f && !state.ExposedThisCycle)
            return;

        if (state.OwnerWhoAmI >= 0 && state.OwnerWhoAmI != context.OwnerWhoAmI)
            return;

        bool wasExposed = hasDebuff || state.ExposedThisCycle;
        int otherDebuffs = CrimsonKnotTargeting.CountUniqueDebuffs(
            anchor,
            context.CrucibleDebuffType
        );
        if (!wasExposed && state.AccumulatedDot <= 0f)
        {
            context.ClearAnchor(anchor, context.CrucibleDebuffType);
            return;
        }

        int finalBurst = CrimsonKnotCharmEngine.ComputeCrucibleBurstDamage(
            anchor,
            state.AccumulatedDot,
            otherDebuffs,
            context.Profile,
            context.MaxCap,
            context.FloorPerDebuff
        );
        if (finalBurst <= 0)
        {
            context.ClearAnchor(anchor, context.CrucibleDebuffType);
            return;
        }

        NPC? hitTarget = CrimsonKnotCharmEngine.FindCrucibleHitTarget(
            anchor,
            context.OwnerPlayer.MountedCenter,
            Main.screenPosition,
            context.IsServer
        );
        if (hitTarget == null)
            return;

        context.ClearAnchor(anchor, context.CrucibleDebuffType);
        int dealt = context.StrikeTarget(hitTarget, finalBurst);
        if (dealt <= 0)
            return;

        if (context.IsServer)
            context.EmitServerCue(hitTarget, dealt);
        else if (!context.IsDedServ)
            CrimsonKnotPresentationBridge.SpawnCrucibleDetonationFx(
                hitTarget.Center,
                finalBurst,
                context.MaxCap,
                ref playedAudio
            );
    }
}
