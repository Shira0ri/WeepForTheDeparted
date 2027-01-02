using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : NaughtHeldSwingSureHitExecutor.IHost
{
    public bool IsExecutingSureHit { get; private set; }

    bool NaughtHeldSwingSureHitExecutor.IHost.IsExecutingSureHit
    {
        get => IsExecutingSureHit;
        set => IsExecutingSureHit = value;
    }

    int NaughtHeldSwingSureHitExecutor.IHost.GetRailKnotStacks(NPC target)
    {
        NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(target);
        if (anchor?.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData) != true)
            return -1;

        return Math.Clamp(knotData.CrimsonKnotStacks, 0, CrimsonKnotGlobalNpc.MaxKnotStacks);
    }

    void NaughtHeldSwingSureHitExecutor.IHost.OnSureHitApplied(
        NaughtHeldSwingActiveSlash slash,
        NPC target,
        NPC.HitInfo hit,
        int damageDone
    ) => HandleBeatStrikeOnHit(slash, target, hit, damageDone, isSureHit: true);

    void NaughtHeldSwingSureHitExecutor.IHost.OnRailExecutionHit(NPC target, int damageDone)
    {
        if (Owner is { } owner)
            owner.GetModPlayer<NaughtPlayer>().TryApplyCrimsonNihilityFromRail(target, damageDone);
    }

    void NaughtHeldSwingSureHitExecutor.IHost.OnRailExecutionBatchCompleted(
        IReadOnlyList<NPC> struckTargets
    )
    {
        if (Owner is { } owner)
            owner.GetModPlayer<NaughtPlayer>().TryConsumeRedOniRailPayload(struckTargets);
    }

    void NaughtHeldSwingSureHitExecutor.IHost.TriggerMiniCut(
        NPC target,
        float cutAngle,
        int durationTicks
    )
    {
        if (Owner is { } owner)
        {
            DismemberNet.TriggerMiniCut(
                owner,
                target,
                cutAngle,
                durationTicks,
                WeepBalance.SureHitMiniCutHoldTicks
            );
        }
    }

    void NaughtHeldSwingSureHitExecutor.IHost.TriggerRailBand(
        NPC target,
        Vector2 originWorld,
        Vector2 aimDir,
        bool inDomain
    )
    {
        if (Owner is { } owner)
            DismemberNet.TriggerRailBand(owner, target, originWorld, aimDir, inDomain);
    }

    private void ExecuteSureHit(NaughtHeldSwingActiveSlash slash)
    {
        if (Owner is not { } owner)
            return;

        bool isLocalOwner = !Main.dedServ && owner.whoAmI == Main.myPlayer;
        bool isAuthority = WeepNet.Authority;
        if (!isAuthority && !isLocalOwner)
            return;

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        bool inDomain =
            slash.DomainRed || naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter);
        int beatDamage =
            isAuthority && (inDomain || slash.Beat == 3)
                ? ResolveBeatDamage(naughtPlayer, slash)
                : 0;
        var context = new NaughtHeldSwingSureHitExecutor.Context(
            Projectile,
            owner,
            ComboAge,
            speedMult,
            beatDamage,
            inDomain,
            isAuthority,
            isLocalOwner
        );
        NaughtHeldSwingSureHitExecutor.Execute(slash, in context, this);
    }

    private int ResolveBeatDamage(NaughtPlayer naughtPlayer, NaughtHeldSwingActiveSlash slash)
    {
        if (ActiveSlashes.Count > 0 && ReferenceEquals(ActiveSlashes[^1], slash))
            return Projectile.damage;

        var swingScaling = naughtPlayer.GetLmbSwingScaling();
        float beatMult =
            slash.Beat == 3
                ? WeepBalance.SureHitBeat3ReachMult
                : WeepBalance.SureHitOtherBeatReachMult;
        int step = Math.Clamp(slash.Beat, 0, WeepBalance.Active.ComboBaseReachPx.Length - 1);
        float baseReach = WeepBalance.Active.ComboBaseReachPx[step];
        var sizeScaling = naughtPlayer.GetSizeScaling(baseReach * beatMult);
        float dmgMult =
            (slash.Beat == 3 ? WeepBalance.SureHitNonFinalBeat3DamageMult : 1.0f)
            * swingScaling.OvercapDamageMult
            * sizeScaling.OvercapDamageMult;
        return naughtPlayer.GetNaughtDamage(dmgMult);
    }
}
