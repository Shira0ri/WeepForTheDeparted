using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems;

public sealed partial class AttributedNpcDebuffSystem : ModSystem
{
    private static void ObserveAddBuff(
        On_NPC.orig_AddBuff orig,
        NPC target,
        int debuffType,
        int duration,
        bool quiet
    )
    {
        if (ShouldBypassDebuffObservation(target, debuffType))
        {
            orig(target, debuffType, duration, quiet);
            return;
        }

        DebuffSource source = activeSource;
        NativeReceive? receive = activeReceive;
        bool matchesNetworkApplication = TryMatchNetworkBuffReceive(
            receive,
            target,
            debuffType,
            duration
        );
        int nativeBefore = ReadRemaining(target, debuffType);
        int fallback = ReadWitheredRiverFallback(target, debuffType);
        int before = Math.Max(nativeBefore, fallback);
        bool trustedSource = IsLivePlayer(source.Player);

        orig(target, debuffType, duration, quiet || trustedSource);
        int after = ReadRemaining(target, debuffType);
        if (after == nativeBefore)
            return;

        target.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker);
        DebuffMutation mutation = tracker?.RecordMutation(
            debuffType,
            before == 0 || Math.Max(after, fallback) == 0,
            matchesNetworkApplication
        )
            ?? default;

        if (trustedSource)
        {
            CommitTrustedDebuff(source, target, debuffType, before, after, tracker, mutation);
            return;
        }

        if (before == 0 && after > 0 && target.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knots))
            knots.ForgetDebuffOwner(debuffType);

        if (matchesNetworkApplication && receive != null)
        {
            receive.Before = before;
            receive.After = after;
            receive.ApplicationTick = CrimsonKnotSystem.DebuffTick;
            receive.Mutation = mutation;
        }
    }

    private static bool ShouldBypassDebuffObservation(NPC target, int debuffType) =>
        Main.netMode == NetmodeID.MultiplayerClient
        || !IsLiveTarget(target)
        || !IsDebuff(debuffType)
        || IsBalefireBind(debuffType);

    private static bool TryMatchNetworkBuffReceive(
        NativeReceive? receive,
        NPC target,
        int debuffType,
        int duration
    )
    {
        if (
            receive is not { Message: MessageID.AddNPCBuff, ObservedMutation: false }
            || !ReferenceEquals(receive.Target.Npc, target)
            || receive.BuffType != debuffType
            || receive.RequestedDuration != duration
        )
            return false;

        receive.ObservedMutation = true;
        return true;
    }

    private static int ReadWitheredRiverFallback(NPC target, int debuffType) =>
        debuffType == ModContent.BuffType<WitheredRiverDebuff>()
        && target.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var witheredRiver)
            ? witheredRiver.WitheredRiverFallbackTimer
            : 0;

    private static void CommitTrustedDebuff(
        DebuffSource source,
        NPC target,
        int debuffType,
        int before,
        int after,
        DebuffNpcIncarnation? tracker,
        DebuffMutation mutation
    )
    {
        after = ExtendInitialBossDebuff(
            source.Player,
            target,
            debuffType,
            before,
            after,
            elapsed: 0
        );
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.NPCBuffs, number: target.whoAmI);
        if (
            after > before
            && CrimsonKnotGlobalNpc.NotifyDebuffApplied(
                source.Player,
                target,
                debuffType,
                before,
                after,
                source.Kind,
                source.BarrageId
            )
        )
            tracker?.RecordCommit(debuffType, mutation);
    }

    private static int ExtendInitialBossDebuff(
        Player player,
        NPC target,
        int debuffType,
        int before,
        int after,
        int elapsed
    )
    {
        if (
            before > 0
            || !CrimsonKnotGlobalNpc.IsBossTarget(target)
            || !player.TryGetModPlayer<NaughtPlayer>(out var naught)
            || !naught.HasWitheredRiver
        )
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

    private static void ScopeItemUse(On_Player.orig_ItemCheck orig, Player player)
    {
        using var scope = EnterSource(player);
        orig(player);
    }

    private static void ScopePlayerStrike(
        On_Player.orig_ApplyDamageToNPC orig,
        Player player,
        NPC target,
        int damage,
        float knockback,
        int direction,
        bool crit,
        DamageClass damageClass,
        bool damageVariation
    )
    {
        using var scope = EnterSource(player);
        orig(player, target, damage, knockback, direction, crit, damageClass, damageVariation);
    }

    private static void ScopeProjectileDamage(On_Projectile.orig_Damage orig, Projectile projectile)
    {
        using var scope = EnterProjectileSource(projectile);
        orig(projectile);
    }

    private static void ScopeProjectileAI(On_Projectile.orig_AI orig, Projectile projectile)
    {
        using var scope = EnterProjectileSource(projectile);
        orig(projectile);
    }

    private static void ScopeProjectileKill(On_Projectile.orig_Kill orig, Projectile projectile)
    {
        using var scope = EnterProjectileSource(projectile);
        orig(projectile);
    }

    private static void ScopeWiring(On_Wiring.orig_HitWireSingle orig, int x, int y)
    {
        using var scope = EnterSource(null);
        orig(x, y);
    }

    private static SourceScope EnterProjectileSource(Projectile projectile)
    {
        if (
            Main.netMode == NetmodeID.MultiplayerClient
            || applyingProjectileReplica
            || projectile.trap
            || projectile.npcProj
            || projectile.hostile
            || !(projectile.friendly || projectile.minion || projectile.sentry)
            || CasterProjectile.GetCaster(projectile) is not { } caster
        )
            return EnterSource(null);

        return EnterSource(
            caster,
            projectile.ModProjectile is MirageWeftThread
                ? DebuffRewardSource.MirageWeft
                : DebuffRewardSource.Normal
        );
    }
}
