using System;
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
        5,
        5,
        5,
        5,
        8,
        24,
        24,
        24,
        24,
        24,
        61,
        61,
        87,
        87,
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
        8,
        8,
        9,
        9,
        9,
        10,
        56,
        76,
        76,
        76,
        106,
        106,
        106,
        106,
        162,
        305,
        305,
        484,
        486,
        486,
        527,
        618,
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
        BaseSwordDamage = 5,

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
        RainbladeBaseMult = 8.80f,
        RainbladeKnotMult = 2.59f,
        ResurgeBaseMult = 27.60f,
        ResurgeKnotMult = 2.24f,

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
        E3RainbladeBaseMult = 9.49f,
        E3RainbladeKnotMult = 2.85f,
        E5ResurgeBaseMult = 29.33f,
        E5ResurgeKnotMult = 2.51f,
        ExFollowUpAoeMult = 3.00f,
        ExFollowUpBounceMult = 0.80f,
        ExFollowUpBounceCount = 6,
        ExFollowUpRiftRadiusPx = 960f,
        ExFollowUpCooldownTicks = 1080,
    };

    public static readonly NaughtBalanceProfile Calamity = new()
    {
        BaseSwordDamage = 8,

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
        RainbladeBaseMult = 8.80f,
        RainbladeKnotMult = 2.59f,
        ResurgeBaseMult = 27.60f,
        ResurgeKnotMult = 2.24f,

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
        E3RainbladeBaseMult = 9.49f,
        E3RainbladeKnotMult = 2.85f,
        E5ResurgeBaseMult = 29.33f,
        E5ResurgeKnotMult = 2.51f,
        ExFollowUpAoeMult = 3.00f,
        ExFollowUpBounceMult = 0.80f,
        ExFollowUpBounceCount = 6,
        ExFollowUpRiftRadiusPx = 960f,
        ExFollowUpCooldownTicks = 1080,
    };

    public static NaughtBalanceProfile Active =>
        WeepCompatibility.IsCalamityBalanceActive ? Calamity : Vanilla;

    public const float SureHitRangePx = 1360f;
    public const float SureHitDomainRangePx = 1600f;
    public const float SureHitPointBlankGracePx = 96f;
    public const float SureHitRailHalfWidthPx = 45f;
    public const float SureHitRailDefPen = 0.50f;
    public const float SureHitRailKnotBonusPerStack = 0.05f;
    public const float SureHitBeat3ReachMult = 1.30f;
    public const float SureHitOtherBeatReachMult = 1.10f;
    public const float SureHitNonFinalBeat3DamageMult = 1.40f;
    public const float ExFollowUpTriggerMaxDistPx = 2400f;
    public const int SiphonMoveSpeedTicks = 480;
    public const int SureHitMiniCutMinTicks = 14;
    public const int SureHitMiniCutMaxTicks = 48;
    public const int SureHitMiniCutHoldTicks = 2;
}
