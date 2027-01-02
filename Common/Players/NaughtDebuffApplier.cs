using System;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.Players;

internal static class NaughtDebuffApplier
{
    internal readonly record struct DebuffHooks(
        Func<Player, NPC, int, int, int> Apply,
        Func<NPC, int, int> ReadRemaining,
        Action<Player, NPC, int, int, int> NotifyEffectiveApplication
    );

    internal readonly record struct RailCrimsonNihilityRequest(
        Player Player,
        NPC Target,
        int DamageDone,
        bool HasAuthority,
        bool IsFullDomainActive,
        bool IsTargetInFullDomain,
        bool HasEidolon4
    );

    internal static void TryApplyAbyssGrip(
        Player player,
        NPC target,
        bool hasAuthority,
        bool hasAbyssGrip,
        int duration,
        Func<Player, NPC, int, int, int> applyDebuff
    )
    {
        if (target == null || !hasAuthority || !hasAbyssGrip)
            return;
        if (!CrimsonKnotTargeting.IsDebuffTarget(target))
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        applyDebuff(player, anchor, ModContent.BuffType<AbyssGripDebuff>(), duration);
    }

    internal static int ExtendInitialBossDebuff(
        NPC target,
        int debuffType,
        int before,
        int after,
        int elapsed,
        bool hasWitheredRiver
    )
    {
        if (before > 0 || !hasWitheredRiver || !CrimsonKnotTargeting.IsBossTarget(target))
            return after;

        int index = target.FindBuffIndex(debuffType);
        if (index < 0 || target.buffTime[index] <= 0)
            return after;

        int extendedDuration = (int)
            Math.Clamp(
                Math.Round((double)after * WeepBalance.Active.WitheredRiverBossDurationMult),
                0d,
                int.MaxValue
            );
        target.buffTime[index] = Math.Max(target.buffTime[index], extendedDuration - elapsed);
        return extendedDuration;
    }

    internal static bool TryApplyWitheredRiver(
        Player player,
        NPC target,
        NPC anchor,
        ref int fallbackTimer,
        int baseDuration,
        in DebuffHooks hooks,
        out bool isFirstApply
    )
    {
        isFirstApply = false;
        int debuffType = ModContent.BuffType<WitheredRiverDebuff>();
        int nativeBefore = hooks.ReadRemaining(anchor, debuffType);
        int before = Math.Max(nativeBefore, fallbackTimer);
        int after = hooks.Apply(player, anchor, debuffType, baseDuration);

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (after > 0)
            {
                if (after >= fallbackTimer)
                    fallbackTimer = 0;
                else
                    after = fallbackTimer;
            }
            else
            {
                int duration = baseDuration;
                if (before == 0 && CrimsonKnotTargeting.IsBossTarget(anchor))
                    duration = (int)
                        MathF.Round(duration * WeepBalance.Active.WitheredRiverBossDurationMult);

                after = Math.Max(before, duration);
                fallbackTimer = after;
                hooks.NotifyEffectiveApplication(player, anchor, debuffType, before, after);
            }
        }

        if (after <= before)
            return false;

        isFirstApply = before == 0;
        if (!Main.dedServ)
            NaughtClientSync.SpawnWitheredRiverApplyBurst(
                player.whoAmI,
                target.Center,
                isFirstApply
            );

        return true;
    }

    internal static void TryApplyCrimsonNihilityFromRail(
        in RailCrimsonNihilityRequest request,
        Func<Player, NPC, int, int, int> applyDebuff
    )
    {
        if (
            !request.HasAuthority
            || request.Player is not { active: true, dead: false, ghost: false }
            || request.DamageDone <= 0
            || ChrysosLib.TrueDamageHelper.IsDealingTrueDamage
            || !request.IsFullDomainActive
            || !request.IsTargetInFullDomain
            || !ChrysosTargeting.IsEnemyTarget(request.Target)
        )
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(request.Target) ?? request.Target;
        applyDebuff(
            request.Player,
            anchor,
            ModContent.BuffType<NihilityDomainDebuff>(),
            WeepBalance.ActiveDomainShredDurationTicks(request.HasEidolon4)
        );
    }
}
