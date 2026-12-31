using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class CrimsonKnotDebuffCoordinator
{
    internal readonly record struct EvalRequest(
        Player Inflictor,
        NPC Target,
        NPC Anchor,
        int DebuffType,
        int Before,
        int After,
        int PreviousOwner,
        DebuffRewardSource Source,
        int BarrageId,
        ulong Now,
        ulong MirageReadyAt,
        int LastThunderBarrage,
        int SelfCooldownTicks,
        bool IsServer,
        Func<Player, bool> CanRecipientAward
    );

    internal delegate bool FallbackCheck(NPC npc);
    internal delegate bool VisualStateRead(NPC npc, out float fade, out float flash);

    private static readonly List<int> pruneDebuffScratch = new();

    internal static void ResetStatics() => pruneDebuffScratch.Clear();

    internal static void PruneOwners<TSource>(
        Dictionary<int, (TSource Source, uint Session)> owners,
        TSource player,
        uint debuffSession
    )
        where TSource : class
    {
        pruneDebuffScratch.Clear();
        foreach (var (buffType, entry) in owners)
            if (ReferenceEquals(entry.Source, player) && entry.Session == debuffSession)
                pruneDebuffScratch.Add(buffType);
        foreach (int buffType in pruneDebuffScratch)
            owners.Remove(buffType);
        pruneDebuffScratch.Clear();
    }

    internal static bool CanProcessDebuffReward(
        Player inflictor,
        NPC target,
        int debuffType,
        int before,
        int after,
        bool isClient
    ) =>
        !isClient
        && CrimsonKnotTargeting.IsDebuffTarget(target)
        && inflictor is { active: true, dead: false, ghost: false }
        && (uint)inflictor.whoAmI < Main.maxPlayers
        && ReferenceEquals(Main.player[inflictor.whoAmI], inflictor)
        && debuffType > 0
        && debuffType < Main.debuff.Length
        && Main.debuff[debuffType]
        && before >= 0
        && after > before;

    internal static DebuffRewardDecision EvaluateReward(
        in EvalRequest request,
        Span<int> receiverBuffer,
        out int receiverCount
    )
    {
        var fact = new DebuffApplicationFact(
            true,
            request.Inflictor.whoAmI,
            request.Before,
            request.After,
            request.PreviousOwner,
            request.Source,
            request.BarrageId,
            request.Now,
            request.MirageReadyAt,
            request.LastThunderBarrage,
            request.SelfCooldownTicks,
            request.IsServer
        );
        Span<DebuffRecipientFact> candidateBuffer = stackalloc DebuffRecipientFact[Main.maxPlayers];
        int candidateCount = FillRecipients(
            request.Target,
            request.Anchor,
            request.CanRecipientAward,
            candidateBuffer
        );
        return DebuffRewardPolicy.Decide(
            fact,
            candidateBuffer[..candidateCount],
            receiverBuffer,
            out receiverCount
        );
    }

    private static int FillRecipients(
        NPC target,
        NPC anchor,
        Func<Player, bool> canRecipientAward,
        Span<DebuffRecipientFact> destination
    )
    {
        int count = 0;
        const float rangeSquared = 1800f * 1800f;
        int limit = Math.Min(Main.maxPlayers, destination.Length);
        for (int i = 0; i < limit; i++)
        {
            Player receiver = Main.player[i];
            if (receiver is not { active: true, dead: false, ghost: false })
                continue;
            destination[count++] = new DebuffRecipientFact(
                i,
                canRecipientAward(receiver),
                receiver.hostile,
                receiver.team,
                Vector2.DistanceSquared(receiver.Center, target.Center) <= rangeSquared
                    || Vector2.DistanceSquared(receiver.Center, anchor.Center) <= rangeSquared
            );
        }
        return count;
    }

    internal static bool HasWitheredRiverDebuff(NPC npc, FallbackCheck hasFallback)
    {
        if (npc == null || !npc.active)
            return false;

        int buffType = ModContent.BuffType<WitheredRiverDebuff>();
        if (npc.HasBuff(buffType) || hasFallback(npc))
            return true;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        return anchor != null
            && anchor.active
            && anchor.whoAmI != npc.whoAmI
            && (anchor.HasBuff(buffType) || hasFallback(anchor));
    }

    internal static bool TryGetWitheredRiverVisualState(
        NPC npc,
        VisualStateRead readVisualState,
        out float fade,
        out float flash,
        out float seed
    )
    {
        fade = 0f;
        flash = 0f;
        seed = 0f;
        if (npc == null || !npc.active)
            return false;

        if (readVisualState(npc, out float selfFade, out float selfFlash) && selfFade > 0.02f)
        {
            fade = selfFade;
            flash = selfFlash;
            seed = (npc.whoAmI * 0.618f) % 1f;
            return true;
        }

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (
            anchor != null
            && anchor.active
            && anchor.whoAmI != npc.whoAmI
            && readVisualState(anchor, out float anchorFade, out float anchorFlash)
            && anchorFade > 0.02f
        )
        {
            fade = anchorFade;
            flash = anchorFlash;
            seed = (anchor.whoAmI * 0.618f) % 1f;
            return true;
        }

        return false;
    }

    internal static bool HasAbyssGripDebuff(NPC npc) =>
        CrimsonKnotCharmEngine.HasAnchorOrSelfDebuff(npc, ModContent.BuffType<AbyssGripDebuff>());

    internal static int GetAbyssGripDebuffCount(NPC npc) =>
        HasAbyssGripDebuff(npc) ? CrimsonKnotTargeting.CountUniqueDebuffs(npc) : 0;

    internal static void ApplyIncomingWitheredRiverDrPeel(
        NPC npc,
        ref NPC.HitModifiers modifiers,
        FallbackCheck hasFallback
    )
    {
        if (HasWitheredRiverDebuff(npc, hasFallback))
            WeepCompatibility.ApplyProportionalDrBypass(
                attacker: null,
                npc,
                ref modifiers,
                WeepBalance.Active.WitheredRiverDrPeel
            );
    }
}
