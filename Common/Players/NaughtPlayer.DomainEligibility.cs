using Terraria;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    private DomainEligibilityParams strikeDomainEligibility;
    private Projectile? strikeDomainSource;
    private DomainEligibilityParams thunderDomainEligibility;

    private (
        bool Ultimate,
        bool E6Inherited,
        bool Inside,
        DomainEligibilityParams Eligibility,
        Projectile? Source
    ) EnterStrikeDomainContext(
        Projectile? source,
        bool isUltimate,
        bool isE6InheritedUlt,
        DomainEligibilityParams eligibility
    )
    {
        var previous = (
            activeStrikeIsUltimate,
            activeStrikeIsE6InheritedUlt,
            isInsideStrikeNPC,
            strikeDomainEligibility,
            strikeDomainSource
        );
        strikeDomainEligibility =
            eligibility != DomainEligibilityParams.None
                ? eligibility
                : GetProjectileDomainEligibility(source);
        strikeDomainSource = source;
        activeStrikeIsUltimate = isUltimate || IsUltimateProjectile(source);
        activeStrikeIsE6InheritedUlt = isE6InheritedUlt;
        isInsideStrikeNPC = true;
        return previous;
    }

    private void RestoreStrikeDomainContext(
        (
            bool Ultimate,
            bool E6Inherited,
            bool Inside,
            DomainEligibilityParams Eligibility,
            Projectile? Source
        ) previous
    ) =>
        (
            activeStrikeIsUltimate,
            activeStrikeIsE6InheritedUlt,
            isInsideStrikeNPC,
            strikeDomainEligibility,
            strikeDomainSource
        ) = previous;

    internal static bool AllowsDomainE4(DomainEligibilityParams eligibility, bool inside) =>
        eligibility != DomainEligibilityParams.None || inside;

    internal static bool AllowsDomainShred(
        DomainEligibilityParams eligibility,
        bool full,
        bool inside
    ) =>
        eligibility == DomainEligibilityParams.Full
        || (eligibility == DomainEligibilityParams.None && full && inside);

    internal DomainEligibilityParams GetAttackDomainEligibility(Projectile? source) =>
        isInsideStrikeNPC && ReferenceEquals(source, strikeDomainSource)
            ? strikeDomainEligibility
            : GetProjectileDomainEligibility(source);

    internal static DomainEligibilityParams GetProjectileDomainEligibility(Projectile? source) =>
        GetModProjectileDomainEligibility(source?.ModProjectile);

    internal static DomainEligibilityParams GetModProjectileDomainEligibility(
        Terraria.ModLoader.ModProjectile? source
    ) =>
        source switch
        {
            ThunderCoreBolt bolt => bolt.DomainEligibilityParams,
            VoidFissure fissure => fissure.DomainEligibilityParams,
            NaughtExWave wave => wave.DomainEligibilityParams,
            _ => DomainEligibilityParams.None,
        };
}
