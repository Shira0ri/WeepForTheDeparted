using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static void RunDomainEligibilityTests()
    {
        if (
            !NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.Partial, false)
            || !NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.Full, false)
            || NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.None, false)
            || !NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.None, true)
        )
            throw new InvalidOperationException("Any-domain eligibility mismatch.");
        if (
            !NaughtCombatMath.AllowsDomainShred(DomainEligibilityParams.Full, false, false)
            || NaughtCombatMath.AllowsDomainShred(DomainEligibilityParams.Partial, true, true)
            || NaughtCombatMath.AllowsDomainShred(DomainEligibilityParams.None, true, false)
            || !NaughtCombatMath.AllowsDomainShred(DomainEligibilityParams.None, true, true)
        )
            throw new InvalidOperationException("Full-domain eligibility mismatch.");

        var player = new NaughtPlayer();
        var source = new Projectile();
        player.strikeState.IsInsideStrikeNPC = true;
        player.strikeState.StrikeDomainSource = source;
        player.strikeState.StrikeDomainEligibility = DomainEligibilityParams.Full;
        if (
            player.GetAttackDomainEligibility(source) != DomainEligibilityParams.Full
            || player.GetAttackDomainEligibility(new Projectile()) != DomainEligibilityParams.None
        )
            throw new InvalidOperationException("Strike eligibility escaped its source.");
        player.strikeState.StrikeDomainSource = null;
        if (player.GetAttackDomainEligibility(null) != DomainEligibilityParams.Full)
            throw new InvalidOperationException("Null-source strike lost scoped eligibility.");
        player.strikeState.IsInsideStrikeNPC = false;
        if (player.GetAttackDomainEligibility(null) != DomainEligibilityParams.None)
            throw new InvalidOperationException("Eligibility escaped its strike context.");
        VerifyDescendantPayload();
        player.QueueThunderCoreBarrage(-1, Vector2.One, DomainEligibilityParams.Partial);
        if (player.ThunderBarrage.DomainEligibility != DomainEligibilityParams.Partial)
            throw new InvalidOperationException("Barrage did not retain eligibility.");
        player.ClearPendingThunderBarrage();
        if (
            player.ThunderBarrage.DomainEligibility != DomainEligibilityParams.None
            || player.ThunderBarrage.PendingBolts != 0
        )
            throw new InvalidOperationException("Canceled barrage retained eligibility.");
    }

    private static void VerifyDescendantPayload()
    {
        var bolt = new ThunderCoreBolt();
        var fissure = new VoidFissure();
        var wave = new NaughtExWave();
        if (
            NaughtCombatMath.GetModProjectileDomainEligibility(new NaughtClone())
            != DomainEligibilityParams.None
        )
            throw new InvalidOperationException("Unrelated clone inherited closure eligibility.");
        foreach (
            DomainEligibilityParams eligibility in new[]
            {
                DomainEligibilityParams.Partial,
                DomainEligibilityParams.Full,
            }
        )
        {
            bolt.DomainEligibilityParams = eligibility;
            fissure.DomainEligibilityParams = eligibility;
            wave.DomainEligibilityParams = eligibility;
            if (
                NaughtCombatMath.GetModProjectileDomainEligibility(bolt) != eligibility
                || NaughtCombatMath.GetModProjectileDomainEligibility(fissure) != eligibility
                || NaughtCombatMath.GetModProjectileDomainEligibility(wave) != eligibility
            )
                throw new InvalidOperationException("Attack-owned eligibility was lost.");
            if (
                NaughtCombatMath.GetModProjectileDomainEligibility(new VoidFissure())
                != DomainEligibilityParams.None
            )
                throw new InvalidOperationException("Fresh projectile retained eligibility.");
        }
    }
}
