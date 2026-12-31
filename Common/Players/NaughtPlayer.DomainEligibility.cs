using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static bool AllowsDomainE4(DomainEligibilityParams eligibility, bool inside) =>
        NaughtCombatMath.AllowsDomainE4(eligibility, inside);

    internal static bool AllowsDomainShred(
        DomainEligibilityParams eligibility,
        bool full,
        bool inside
    ) => NaughtCombatMath.AllowsDomainShred(eligibility, full, inside);

    internal DomainEligibilityParams GetAttackDomainEligibility(Projectile? source) =>
        strikeState.GetAttackDomainEligibility(source);

    internal static DomainEligibilityParams GetProjectileDomainEligibility(Projectile? source) =>
        GetModProjectileDomainEligibility(source?.ModProjectile);

    internal static DomainEligibilityParams GetModProjectileDomainEligibility(
        ModProjectile? source
    ) => NaughtCombatMath.GetModProjectileDomainEligibility(source);
}
