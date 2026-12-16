using System.Collections.Immutable;

namespace WeepForTheDeparted.Common;

/// <summary>
/// Single source of truth for Vanilla and Calamity balance profiles and ChrysosLib stage tables.
/// </summary>
public static class WeepBalance
{
    // Stage-indexed base damage tables matching ChrysosVanillaStage (0..13) & ChrysosCalamityStage (0..21)
    public static readonly int[] VanillaBaseDamageTable =
    {
        6,
        6,
        6,
        6,
        9,
        28,
        28,
        28,
        28,
        29,
        71,
        71,
        96,
        96,
    };

    public static readonly int[] VanillaBonusCritTable =
    {
        0,
        0,
        1,
        1,
        1,
        2,
        2,
        2,
        3,
        3,
        4,
        5,
        6,
        7,
    };

    public static readonly int[] CalamityBaseDamageTable =
    {
        10,
        10,
        11,
        11,
        11,
        11,
        43,
        43,
        43,
        43,
        82,
        82,
        82,
        82,
        177,
        333,
        333,
        527,
        529,
        529,
        574,
        673,
    };

    public static readonly int[] CalamityBonusCritTable =
    {
        0,
        0,
        1,
        1,
        1,
        1,
        2,
        2,
        2,
        3,
        3,
        3,
        4,
        4,
        5,
        5,
        6,
        6,
        6,
        7,
        7,
        7,
    };

    public static readonly NaughtBalanceProfile Vanilla = new()
    {
        BaseSwordDamage = 6,

        // Basekit Combat & Ability Scaling
        ComboBaseReachPx = ImmutableArray.Create(102f, 109f, 113f, 129f),
        DashCooldownTicks = 1080,
        DashMaxCharges = 4,
        DashRecastCooldownTicks = 15,
        DashRecastWindowTicks = 315,
        CloneExpiryDelayTicks = 60,
        DashSlashDamageMults = ImmutableArray.Create(0.75f, 1.00f, 1.25f, 1.50f),
        DashLingerIFrames = 32,
        DashMinDistPx = 96f,
        DashMaxDistPx = 208f,
        BasekitMaxClones = 4,
        DomainHoldDurationTicks = 540,
        DomainCooldownTicks = 1080,
        DomainShredDurationTicks = 180,
        DomainDrShredFraction = 0.10f,
        DomainDefenseShredFraction = 0.20f,
        PartialDomainRadiusPx = 540f,
        UltimateRecastCooldownTicks = 0,
        AbilityAttackSpeedFactor = 0.50f,
        LmbSwingSpeedFloor = 0.70f,
        LmbSwingSpeedCap = 2.25f,
        AbilityAnimSpeedCap = 1.75f,
        FlashStepSpeedCap = 2.00f,
        AttackSpeedSizeFactor = 0.50f,
        MaxScaledReachPx = 960f,
        MultiplayerLiveUltMult = 2.20f,
        MultiplayerBladeUltWeight = 0.40f,
        BladeE6UltScale = 0.35f,
        SelfDebuffGlobalCooldownTicks = 240,
        SelfDebuffCooldownTicks = 2160,
        AlliedDebuffGlobalCooldownTicks = 360,
        AlliedDebuffCooldownTicks = 3240,
        CycleSlashDamageMult = 1.65f,
        E5CycleSlashDamageMult = 1.80f,
        OctoboltRiftBurstMult = 1.59f,
        OctoboltRiftSplashRatio = 0.65f,
        OctoboltRiftLingerDamageRatio = 0.016f,
        OctoboltRiftLingerIntervalTicks = 15,
        OctoboltRiftRadiiPx = ImmutableArray.Create(135f, 175f, 225f),
        RainbladeBaseMult = 7.65f,
        RainbladeKnotMult = 2.25f,
        ResurgeBaseMult = 24.00f,
        ResurgeKnotMult = 1.95f,

        // Soul Charms
        RedOniOpenerFloor = 3,
        RedOniMilestoneDream = 1,
        NamelessDecoyBonusSlashCap = 4,
        FleetingStepDashCdMult = 0.85f,
        FleetingStepSlowTicks = 180,
        FleetingStepCooldownTicks = 1800,
        MirageWeftDashCdMult = 0.80f,
        MirageWeftDamageMult = 0.40f,
        MirageWeftHitCooldownTicks = 54,
        RainleafLethalHpRatio = 0f,
        RainleafInvulnTicks = 105,
        RainleafSpeedMult = 1.30f,
        RainleafDreamGrant = 1,
        RainleafCooldownTicks = 7200,
        StillWaterCritChance = 4f,
        StillWaterCritDamage = 0.06f,

        // Tide Charms
        AbyssGripPerDebuff = 0.022f,
        AbyssGripMaxDebuffs = 3,
        BloodLotusBaseMult = 0.90f,
        BloodLotusKnotMult = 0.11f,
        BloodLotusMaxRadiusPx = 184f,
        BloodLotusGlobalHitCooldownTicks = 24,
        SiphonHealPerKnot = 0.015f,
        WitheredRiverBossDurationMult = 1.50f,
        WitheredRiverDrPeel = 0.10f,
        WitheredRiverVanillaDamageMult = 1.065f,
        MarionetteSharePerClone = 0.10f,
        MarionetteShareCap = 0.35f,
        MarionetteUltShareScale = 0.50f,
        CrucibleDotAmps = ImmutableArray.Create(1.75f, 2.00f, 2.25f),
        CruciblePopRatio = 0.60f,
        CrucibleWeaponCapMult = 6.0f,
        CrucibleBossHpCapRatio = 0.05f,
        CrucibleFloorPerDebuff = 0.85f,

        // Ruin Charms
        ThunderCoreBoltMult = 0.36f,
        ThunderCoreBuffDamage = 0.09f,
        ThunderCoreBuffTicks = 600,
        BladesongNeedleMult = 0.44f,
        BladesongMaxHitsPerNpc = 2,
        BladesongHitCooldownUpdates = 42,
        BladesongFlightUpdates = 180,
        VoidHorizonDamageMult = 0.68f,
        VoidHorizonRadiusPx = 120f,
        VoidHorizonFallbackDriftSpeed = 0f,
        KarmaSeverUltDefPen = 0.30f,
        KarmaSeverBossDrPeel = 0.10f,
        KarmaSeverVanillaBossMult = 1.12f,
        KarmaSeverResurgeBonusMult = 1.25f,
        KarmaSeverE6Scale = 0.40f,
        EmancipatorMaxDreamRefund = 2,
        EmancipatorCritBonus = 5f,
        SyncMirrorRainbladeMult = 0.72f,
        SyncCrossSlashMult = 1.85f,
        SyncSoftCapClones = 4.5f,

        // Eidolons
        E1CritBonus = 4f,
        E2PassiveDreamIntervalTicks = 1200,
        E3RainbladeBaseMult = 8.25f,
        E3RainbladeKnotMult = 2.48f,
        E5ResurgeBaseMult = 25.50f,
        E5ResurgeKnotMult = 2.18f,
        ExWaveDamageMult = 0.40f,
    };

    public static readonly NaughtBalanceProfile Calamity = new()
    {
        BaseSwordDamage = 10,

        // Basekit Combat & Ability Scaling
        ComboBaseReachPx = ImmutableArray.Create(113f, 120f, 124f, 142f),
        DashCooldownTicks = 1080,
        DashMaxCharges = 4,
        DashRecastCooldownTicks = 15,
        DashRecastWindowTicks = 315,
        CloneExpiryDelayTicks = 60,
        DashSlashDamageMults = ImmutableArray.Create(0.75f, 1.00f, 1.25f, 1.50f),
        DashLingerIFrames = 35,
        DashMinDistPx = 120f,
        DashMaxDistPx = 256f,
        BasekitMaxClones = 4,
        DomainHoldDurationTicks = 540,
        DomainCooldownTicks = 1080,
        DomainShredDurationTicks = 180,
        DomainDrShredFraction = 0.10f,
        DomainDefenseShredFraction = 0.20f,
        PartialDomainRadiusPx = 540f,
        UltimateRecastCooldownTicks = 0,
        AbilityAttackSpeedFactor = 0.50f,
        LmbSwingSpeedFloor = 0.70f,
        LmbSwingSpeedCap = 2.25f,
        AbilityAnimSpeedCap = 1.75f,
        FlashStepSpeedCap = 2.00f,
        AttackSpeedSizeFactor = 0.50f,
        MaxScaledReachPx = 960f,
        MultiplayerLiveUltMult = 2.20f,
        MultiplayerBladeUltWeight = 0.40f,
        BladeE6UltScale = 0.35f,
        SelfDebuffGlobalCooldownTicks = 240,
        SelfDebuffCooldownTicks = 2160,
        AlliedDebuffGlobalCooldownTicks = 360,
        AlliedDebuffCooldownTicks = 3240,
        CycleSlashDamageMult = 1.65f,
        E5CycleSlashDamageMult = 1.80f,
        OctoboltRiftBurstMult = 1.59f,
        OctoboltRiftSplashRatio = 0.65f,
        OctoboltRiftLingerDamageRatio = 0.016f,
        OctoboltRiftLingerIntervalTicks = 15,
        OctoboltRiftRadiiPx = ImmutableArray.Create(150f, 195f, 250f),
        RainbladeBaseMult = 7.65f,
        RainbladeKnotMult = 2.25f,
        ResurgeBaseMult = 24.00f,
        ResurgeKnotMult = 1.95f,

        // Soul Charms
        RedOniOpenerFloor = 4,
        RedOniMilestoneDream = 1,
        NamelessDecoyBonusSlashCap = 4,
        FleetingStepDashCdMult = 0.80f,
        FleetingStepSlowTicks = 180,
        FleetingStepCooldownTicks = 2100,
        MirageWeftDashCdMult = 0.75f,
        MirageWeftDamageMult = 0.40f,
        MirageWeftHitCooldownTicks = 51,
        RainleafLethalHpRatio = 0.10f,
        RainleafInvulnTicks = 120,
        RainleafSpeedMult = 1.35f,
        RainleafDreamGrant = 2,
        RainleafCooldownTicks = 6300,
        StillWaterCritChance = 4f,
        StillWaterCritDamage = 0.07f,

        // Tide Charms
        AbyssGripPerDebuff = 0.022f,
        AbyssGripMaxDebuffs = 3,
        BloodLotusBaseMult = 0.95f,
        BloodLotusKnotMult = 0.11f,
        BloodLotusMaxRadiusPx = 208f,
        BloodLotusGlobalHitCooldownTicks = 24,
        SiphonHealPerKnot = 0.015f,
        WitheredRiverBossDurationMult = 1.40f,
        WitheredRiverDrPeel = 0.10f,
        WitheredRiverVanillaDamageMult = 1.065f,
        MarionetteSharePerClone = 0.10f,
        MarionetteShareCap = 0.40f,
        MarionetteUltShareScale = 0.50f,
        CrucibleDotAmps = ImmutableArray.Create(1.25f, 1.40f, 1.55f),
        CruciblePopRatio = 0.55f,
        CrucibleWeaponCapMult = 7.0f,
        CrucibleBossHpCapRatio = 0.04f,
        CrucibleFloorPerDebuff = 0.90f,

        // Ruin Charms
        ThunderCoreBoltMult = 0.36f,
        ThunderCoreBuffDamage = 0.09f,
        ThunderCoreBuffTicks = 720,
        BladesongNeedleMult = 0.44f,
        BladesongMaxHitsPerNpc = 2,
        BladesongHitCooldownUpdates = 42,
        BladesongFlightUpdates = 180,
        VoidHorizonDamageMult = 0.68f,
        VoidHorizonRadiusPx = 136f,
        VoidHorizonFallbackDriftSpeed = 0.80f,
        KarmaSeverUltDefPen = 0.35f,
        KarmaSeverBossDrPeel = 0.10f,
        KarmaSeverVanillaBossMult = 1.12f,
        KarmaSeverResurgeBonusMult = 1.25f,
        KarmaSeverE6Scale = 0.40f,
        EmancipatorMaxDreamRefund = 2,
        EmancipatorCritBonus = 6f,
        SyncMirrorRainbladeMult = 0.72f,
        SyncCrossSlashMult = 1.85f,
        SyncSoftCapClones = 5.0f,

        // Eidolons
        E1CritBonus = 5f,
        E2PassiveDreamIntervalTicks = 1080,
        E3RainbladeBaseMult = 8.25f,
        E3RainbladeKnotMult = 2.48f,
        E5ResurgeBaseMult = 25.50f,
        E5ResurgeKnotMult = 2.18f,
        ExWaveDamageMult = 0.50f,
    };

    public static NaughtBalanceProfile Active =>
        WeepCompatibility.IsCalamityBalanceActive ? Calamity : Vanilla;

    public const float SureHitScreenHalfWidthPx = 960f;
    public const float SureHitScreenHalfHeightPx = 540f;
    public const int SureHitMiniCutMinTicks = 14;
    public const int SureHitMiniCutMaxTicks = 48;
    public const int SureHitMiniCutHoldTicks = 2;

    public const int SpatialPortalMaxCount = 9;
    public const float SpatialPortalMinRingPx = 140f;
    public const float SpatialPortalMaxRingPx = 420f;
    public const float SpatialPortalMinSpacingPx = 128f;
    public const float SpatialPortalHitRadiusPx = 56f;
    public const float SpatialPortalTearHalfLengthPx = 52f;
    public const int SpatialPortalIdleTimeoutTicks = 900;
    public const int SpatialPortalOpenDurationTicks = 180;
    public const int SpatialPortalCollapseWarningTicks = 45;
    public const float SpatialPortalMaxDistancePx = 1150f;
    public const float SpatialPortalEchoDamageMult = 0.40f;
    public const int SpatialPortalEchoBaseDelayTicks = 2;
    public const int SpatialPortalEchoStepDelayTicks = 3;
    public const float SpatialPortalEchoPitchStep = 0.08f;
    public const float SpatialPortalEchoMaxPitchOffset = 0.40f;
    public const float SpatialPortalMpOtherAlpha = 0.35f;
    public const float SpatialPortalReachGlintPadPx = 44f;
    public const float SpatialPortalCrackTraumaCap = 0.36f;
    public const int SpatialPortalCrackHitStopTicks = 3;
    public const float SpatialPortalHitLightTraumaCap = 0.20f;
    public const float SpatialPortalHitHeavyTraumaCap = 0.38f;
    public const int SpatialPortalHitHeavyHitStopTicks = 3;
    public const float SpatialPortalEchoTraumaBump = 0.06f;
    public const float SpatialPortalEchoMaxTraumaCap = 0.45f;
    public const int SpatialPortalMaxBrightFlashesPerSec = 3;
    public const int SpatialPortalExitDurationTicks = 32;
    public const int SpatialPortalExitMaxLifetimeTicks = 120;
    public const float SpatialPortalExitReuseRadiusPx = 140f;
    public const float SpatialPortalExitOffsetPx = 54f;
    public const int SpatialPortalExitMaxActive = 8;
}
