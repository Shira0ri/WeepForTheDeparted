using System.Collections.Immutable;

namespace WeepForTheDeparted.Common;

/// <summary>
/// Immutable balance profile holding all mode-dependent ratios for Naught,
/// basekit combat, all 18 Nihility Charms, and Eidolons (E1-E6 + EX).
/// </summary>
public sealed record NaughtBalanceProfile
{
    // Weapon Scaling
    public int BaseSwordDamage { get; init; }

    // Basekit Combat & Ability Scaling
    public ImmutableArray<float> ComboBaseReachPx { get; init; }
    public int DashCooldownTicks { get; init; }
    public int DashMaxCharges { get; init; }
    public int DashRecastCooldownTicks { get; init; }
    public int DashRecastWindowTicks { get; init; }
    public int CloneExpiryDelayTicks { get; init; }
    public ImmutableArray<float> DashSlashDamageMults { get; init; }
    public int DashLingerIFrames { get; init; }
    public float DashMinDistPx { get; init; }
    public float DashMaxDistPx { get; init; }
    public int BasekitMaxClones { get; init; }
    public int DomainHoldDurationTicks { get; init; }
    public int DomainCooldownTicks { get; init; }
    public int DomainShredDurationTicks { get; init; }
    public float DomainDrShredFraction { get; init; }
    public float DomainDefenseShredFraction { get; init; }
    public float PartialDomainRadiusPx { get; init; }
    public int UltimateRecastCooldownTicks { get; init; }
    public float AbilityAttackSpeedFactor { get; init; }
    public float LmbSwingSpeedFloor { get; init; }
    public float LmbSwingSpeedCap { get; init; }
    public float AbilityAnimSpeedCap { get; init; }
    public float FlashStepSpeedCap { get; init; }
    public float AttackSpeedSizeFactor { get; init; }
    public float MaxScaledReachPx { get; init; }
    public float MultiplayerLiveUltMult { get; init; }
    public float MultiplayerBladeUltWeight { get; init; }
    public float BladeE6UltScale { get; init; }
    public int SelfDebuffGlobalCooldownTicks { get; init; }
    public int SelfDebuffCooldownTicks { get; init; }
    public int AlliedDebuffGlobalCooldownTicks { get; init; }
    public int AlliedDebuffCooldownTicks { get; init; }
    public float CycleSlashDamageMult { get; init; }
    public float E5CycleSlashDamageMult { get; init; }
    public float OctoboltRiftBurstMult { get; init; } = 1f;
    public float OctoboltRiftSplashRatio { get; init; }
    public float OctoboltRiftLingerDamageRatio { get; init; }
    public int OctoboltRiftLingerIntervalTicks { get; init; }
    public ImmutableArray<float> OctoboltRiftRadiiPx { get; init; }
    public float RainbladeBaseMult { get; init; }
    public float RainbladeKnotMult { get; init; }
    public float ResurgeBaseMult { get; init; }
    public float ResurgeKnotMult { get; init; }

    // Soul Charms (Slot 0)
    public int RedOniOpenerFloor { get; init; }
    public int RedOniMilestoneDream { get; init; }
    public int NamelessDecoyBonusSlashCap { get; init; }
    public float FleetingStepDashCdMult { get; init; }
    public int FleetingStepSlowTicks { get; init; }
    public int FleetingStepCooldownTicks { get; init; }
    public float MirageWeftDashCdMult { get; init; }
    public float MirageWeftDamageMult { get; init; }
    public int MirageWeftHitCooldownTicks { get; init; }
    public float RainleafLethalHpRatio { get; init; }
    public int RainleafInvulnTicks { get; init; }
    public float RainleafSpeedMult { get; init; }
    public int RainleafDreamGrant { get; init; }
    public int RainleafCooldownTicks { get; init; }
    public float StillWaterCritChance { get; init; }
    public float StillWaterCritDamage { get; init; }

    // Tide Charms (Slot 1)
    public float AbyssGripPerDebuff { get; init; }
    public int AbyssGripMaxDebuffs { get; init; }
    public float BloodLotusBaseMult { get; init; }
    public float BloodLotusKnotMult { get; init; }
    public float BloodLotusMaxRadiusPx { get; init; }
    public int BloodLotusGlobalHitCooldownTicks { get; init; }
    public float SiphonHealPerKnot { get; init; }
    public float WitheredRiverBossDurationMult { get; init; }
    public float WitheredRiverDrPeel { get; init; }
    public float WitheredRiverVanillaDamageMult { get; init; }
    public float MarionetteSharePerClone { get; init; }
    public float MarionetteShareCap { get; init; }
    public float MarionetteUltShareScale { get; init; }
    public ImmutableArray<float> CrucibleDotAmps { get; init; }
    public float CruciblePopRatio { get; init; }
    public float CrucibleWeaponCapMult { get; init; }
    public float CrucibleBossHpCapRatio { get; init; }
    public float CrucibleFloorPerDebuff { get; init; }

    // Ruin Charms (Slot 2)
    public float ThunderCoreBoltMult { get; init; }
    public float ThunderCoreBuffDamage { get; init; }
    public int ThunderCoreBuffTicks { get; init; }
    public float BladesongNeedleMult { get; init; }
    public int BladesongMaxHitsPerNpc { get; init; }
    public int BladesongHitCooldownUpdates { get; init; }
    public int BladesongFlightUpdates { get; init; }
    public float VoidHorizonDamageMult { get; init; }
    public float VoidHorizonRadiusPx { get; init; }
    public float VoidHorizonFallbackDriftSpeed { get; init; }
    public float KarmaSeverUltDefPen { get; init; }
    public float KarmaSeverBossDrPeel { get; init; }
    public float KarmaSeverVanillaBossMult { get; init; }
    public float KarmaSeverResurgeBonusMult { get; init; }
    public float KarmaSeverE6Scale { get; init; }
    public int EmancipatorMaxDreamRefund { get; init; }
    public float EmancipatorCritBonus { get; init; }
    public float SyncMirrorRainbladeMult { get; init; }
    public float SyncCrossSlashMult { get; init; }
    public float SyncSoftCapClones { get; init; }

    // Eidolons (E1-E6 + EX)
    public float E1CritBonus { get; init; }
    public int E2PassiveDreamIntervalTicks { get; init; }
    public float E3RainbladeBaseMult { get; init; }
    public float E3RainbladeKnotMult { get; init; }
    public int E4DomainShredDurationTicks { get; init; }
    public float E4DomainDrShredFraction { get; init; }
    public float E4DomainDefenseShredFraction { get; init; }
    public float E5ResurgeBaseMult { get; init; }
    public float E5ResurgeKnotMult { get; init; }
    public float ExFollowUpAoeMult { get; init; }
    public float ExFollowUpBounceMult { get; init; }
    public int ExFollowUpBounceCount { get; init; }
    public float ExFollowUpRiftRadiusPx { get; init; }
    public int ExFollowUpCooldownTicks { get; init; }

    public static NaughtBalanceProfile Vanilla => WeepBalance.Vanilla;
    public static NaughtBalanceProfile Calamity => WeepBalance.Calamity;
    public static NaughtBalanceProfile Active => WeepBalance.Active;
}
