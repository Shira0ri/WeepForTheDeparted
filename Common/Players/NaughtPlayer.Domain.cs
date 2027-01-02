using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    internal bool IsFullDomainActive => DomainNet.IsFullActive(Player.whoAmI);

    internal bool IsTargetInFullDomain(Vector2 worldPos) =>
        DomainNet.ContainsFull(Player.whoAmI, worldPos);

    internal bool IsTargetInAnyDomainForE4(Vector2 worldPos) =>
        DomainNet.Contains(Player.whoAmI, worldPos);

    internal DomainEligibilityParams GetAttackDomainEligibility(Projectile? source) =>
        strikeState.GetAttackDomainEligibility(source);

    public void ToggleDomain()
    {
        if (!WeepNet.Authority || !Player.active || Player.dead || Player.ghost)
            return;

        if (!IsNaughtActive)
            return;

        if (!IsInUltimate || ChrysosDebug.BypassActiveLocks)
            DomainNet.Toggle(this);
    }

    internal void TryApplyCrimsonNihilityFromRail(NPC target, int damageDone)
    {
        if (target is null)
            return;

        var request = new NaughtDebuffApplier.RailCrimsonNihilityRequest(
            Player,
            target,
            damageDone,
            WeepNet.Authority,
            IsFullDomainActive,
            IsTargetInFullDomain(target.Center),
            HasEidolon4
        );
        NaughtDebuffApplier.TryApplyCrimsonNihilityFromRail(in request, static (p, a, d, dur) =>
            AttributedNpcDebuffSystem.Apply(p, a, d, dur)
        );
    }

    internal void StartDomainCooldown()
    {
        if (!WeepNet.Authority)
            return;

        DomainCooldown = ChrysosDebug.AbilityCooldown(WeepBalance.Active.DomainCooldownTicks);
        DomainHoldTimer = 0;
    }
}
