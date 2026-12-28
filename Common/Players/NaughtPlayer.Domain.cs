using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    internal bool IsFullDomainActive => DomainNet.IsFullActive(Player.whoAmI);

    internal bool IsTargetInFullDomain(Vector2 worldPos) =>
        DomainNet.ContainsFull(Player.whoAmI, worldPos);

    internal bool IsTargetInAnyDomainForE4(Vector2 worldPos) =>
        DomainNet.Contains(Player.whoAmI, worldPos);

    public void ToggleDomain()
    {
        if (!WeepNet.Authority || !Player.active || Player.dead || Player.ghost)
            return;

        if (!IsNaughtActive)
            return;

        if (!IsInUltimate || ChrysosDebug.BypassActiveLocks)
            DomainNet.Toggle(this);
    }

    internal void TryApplyDomainShred(NPC target, int damageDone, Projectile? sourceProj = null)
    {
        if (
            !WeepNet.Authority
            || !Player.active
            || Player.dead
            || Player.ghost
            || damageDone <= 0
            || TrueDamageHelper.IsDealingTrueDamage
            || isPropagatingMarionette
            || !CrimsonKnotTargeting.IsDebuffTarget(target)
            || !AllowsDomainShred(
                GetAttackDomainEligibility(sourceProj),
                IsFullDomainActive,
                IsTargetInFullDomain(target.Center)
            )
        )
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        AttributedNpcDebuffSystem.Apply(
            Player,
            anchor,
            ModContent.BuffType<NihilityDomainDebuff>(),
            WeepBalance.ActiveDomainShredDurationTicks(HasEidolon4)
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
