using System;
using System.Collections.Immutable;

namespace WeepForTheDeparted.Common;

/// <summary>
/// Single source of truth for Vanilla and Calamity balance profiles and ChrysosLib stage tables.
/// </summary>
public static class WeepBalance
{
    // Stage-indexed base damage tables matching ChrysosVanillaStage (0..16) & ChrysosCalamityStage (0..21)
    public static readonly int[] VanillaBaseDamageTable =
    {
        4,
        4,
        4,
        4,
        4,
        7,
        18,
        18,
        18,
        18,
        20,
        45,
        45,
        45,
        45,
        55,
        55,
    };

    public static readonly int[] VanillaBonusCritTable =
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
        4,
        5,
        5,
        5,
        6,
        7,
    };

    public static readonly int[] CalamityBaseDamageTable =
    {
        8,
        8,
        8,
        8,
        8,
        9,
        46,
        67,
        67,
        67,
        80,
        80,
        80,
        80,
        104,
        188,
        188,
        290,
        302,
        302,
        326,
        380,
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
        BaseSwordDamage = 4,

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
        DomainDefenseShredFraction = 0.45f,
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
        RainbladeBaseMult = 8.10f,
        RainbladeKnotMult = 2.38f,
        ResurgeBaseMult = 25.39f,
        ResurgeKnotMult = 2.06f,

        // Soul Charms
        RedOniOpenerDream = 5,
        RedOniOpenerKnots = 5,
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
        AbyssDamageBonusByDebuffCount = ImmutableArray.Create(0.02f, 0.05f, 0.09f, 0.14f, 0.20f),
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

        // Ascension VI (Thunder Core) & Ruin Charms
        ThunderCorePulseMult = 0.36f,
        ThunderCoreStackDamageBonus = 0.15f,
        ThunderCoreNonPrimaryRatio = 0.50f,
        ThunderCoreWormBonusPoolRatio = 0.60f,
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
        E3RainbladeBaseMult = 8.73f,
        E3RainbladeKnotMult = 2.62f,
        E4DomainShredDurationTicks = 540,
        E4DomainDrShredFraction = 0.15f,
        E4DomainDefenseShredFraction = 0.75f,
        E5ResurgeBaseMult = 26.98f,
        E5ResurgeKnotMult = 2.31f,
        ExFollowUpAoeMult = 1.25f,
        ExFollowUpBounceMult = 0.32f,
        ExFollowUpBounceCount = 6,
        ExFollowUpRiftRadiusPx = 960f,
        ExFollowUpCooldownTicks = 1080,
    };

    public static readonly NaughtBalanceProfile Calamity = Vanilla with
    {
        BaseSwordDamage = 8,

        // Basekit Combat & Ability Scaling
        ComboBaseReachPx = ImmutableArray.Create(113f, 120f, 124f, 142f),
        DashLingerIFrames = 35,
        DashMinDistPx = 120f,
        DashMaxDistPx = 256f,
        OctoboltRiftRadiiPx = ImmutableArray.Create(150f, 195f, 250f),

        // Soul Charms
        FleetingStepDashCdMult = 0.80f,
        FleetingStepCooldownTicks = 2100,
        MirageWeftDashCdMult = 0.75f,
        MirageWeftHitCooldownTicks = 51,
        RainleafLethalHpRatio = 0.10f,
        RainleafInvulnTicks = 120,
        RainleafSpeedMult = 1.35f,
        RainleafDreamGrant = 2,
        RainleafCooldownTicks = 6300,
        StillWaterCritDamage = 0.07f,

        // Tide Charms
        BloodLotusBaseMult = 0.95f,
        BloodLotusMaxRadiusPx = 208f,
        WitheredRiverBossDurationMult = 1.40f,
        MarionetteShareCap = 0.40f,
        CrucibleDotAmps = ImmutableArray.Create(1.25f, 1.40f, 1.55f),
        CruciblePopRatio = 0.55f,
        CrucibleWeaponCapMult = 7.0f,
        CrucibleBossHpCapRatio = 0.04f,
        CrucibleFloorPerDebuff = 0.90f,

        // Ruin Charms
        VoidHorizonRadiusPx = 136f,
        VoidHorizonFallbackDriftSpeed = 0.80f,
        KarmaSeverUltDefPen = 0.35f,
        EmancipatorCritBonus = 6f,
        SyncSoftCapClones = 5.0f,

        // Eidolons
        E1CritBonus = 5f,
        E2PassiveDreamIntervalTicks = 1080,
    };

    public static NaughtBalanceProfile Active =>
        WeepCompatibility.IsCalamityBalanceActive ? Calamity : Vanilla;

    public const float SureHitRangePx = 1360f;
    public const float SureHitDomainRangePx = 1600f;
    public const float SureHitPointBlankGracePx = 48f;
    public const float SureHitRailHalfWidthPx = 45f;
    public const float SureHitRailDefPen = 0.50f;
    public const float SureHitRailKnotBonusPerStack = 0.05f;
    public const float SureHitBeat3ReachMult = 1.30f;
    public const float SureHitOtherBeatReachMult = 1.10f;
    public const float SureHitNonFinalBeat3DamageMult = 1.40f;
    public const float SureHitDoubleHitMult = 0.45f;
    public const float ExFollowUpTriggerMaxDistPx = 2400f;
    public const int SiphonMoveSpeedTicks = 480;
    public const float SiphonMoveSpeedMult = 1.15f;
    public const int MaxSlashedDream = 9;
    public const int BaseMaxOverflowDream = 3;
    public const int E5MaxOverflowDream = 5;
    public const float E3OdachiReachBonus = 0.15f;
    public const float E4UltimateDamageMult = 1.18f;
    public const int StillWaterFocusDurationTicks = 900;
    public const int ThunderCorePulseCount = 6;
    public const int ThunderCorePulseIntervalTicks = 18;
    public const int ThunderCoreHoldTimeoutTicks = 180;
    public const int ThunderCoreHopIntervalTicks = 2;
    public const float ThunderCoreBlastRadius = 128f;
    public const float ThunderCoreChainHopRadius = 240f;
    public const int ThunderCoreMaxTargetsPerPulse = 128;
    public const int ThunderCoreElectrifiedDurationTicks = 180;
    public const int ThunderCoreMaxStacks = 3;

    internal static float ComputeThunderCorePulseMultiplier(
        NaughtBalanceProfile profile,
        int stacks
    )
    {
        int clamped = Math.Clamp(stacks, 0, ThunderCoreMaxStacks);
        return profile.ThunderCorePulseMult * (1f + clamped * profile.ThunderCoreStackDamageBonus);
    }

    public const int RedOniEncounterResetTicks = 300;
    public const int E2CombatTimeoutTicks = 360;
    public const int MarionetteCycleIntervalTicks = 900;
    public const int BalefireBindCooldownTicks = 540;
    public const int WitheredRiverDebuffDurationTicks = 360;
    public const int BaseCycleSlashCount = 4;
    public const int SureHitMiniCutMinTicks = 14;
    public const int SureHitMiniCutMaxTicks = 48;

    internal interface IDomainEligibleProjectile
    {
        DomainEligibilityParams DomainEligibilityParams { get; set; }
    }

    internal interface ISureHitProjectile
    {
        bool IsExecutingSureHit { get; }
    }

    [Flags]
    internal enum ProjectileKind : uint
    {
        None = 0,
        TrueUltimateStrike = 1u << 0,
        E6InheritedUltimateStrike = 1u << 1,
        NaughtClone = 1u << 2,
        NaughtHeldSwing = 1u << 3,
        NaughtDash = 1u << 4,
        SlashedDreamUltimate = 1u << 5,
        ThunderCoreBolt = 1u << 6,
        BloodBlossomNeedle = 1u << 7,
        BloodLotusShockwave = 1u << 8,
        VoidFissure = 1u << 9,
        MirageWeftThread = 1u << 10,
        NaughtExWave = 1u << 11,
        NaughtSlashVisual = 1u << 12,
        NaughtCycleSlash = 1u << 13,
        OctoboltCrossRift = 1u << 14,
    }

    internal static uint WorldGeneration { get; private set; }

    internal static void AdvanceWorldGeneration() => WorldGeneration++;

    public const int SureHitMiniCutHoldTicks = 2;
    public const int MaxMarionetteClones = 5;
    public const float MarionetteTetherRange = 350f;
    public const float MarionetteSlackRadius = 175f;
    public const int MaxMarionetteTethersPerClone = 3;
    public const float CrucibleRadius = 288f;
    public const int MaxCrucibleClones = 3;
    public const int BladesongMaxActiveNeedlesPerPlayer = 36;

    public static int ActiveDomainShredDurationTicks(bool hasEidolon4) =>
        hasEidolon4 ? Active.E4DomainShredDurationTicks : Active.DomainShredDurationTicks;

    public static float ActiveDomainDrShredFraction(bool hasEidolon4) =>
        hasEidolon4 ? Active.E4DomainDrShredFraction : Active.DomainDrShredFraction;

    public static float ActiveDomainDefenseShredFraction(bool hasEidolon4) =>
        hasEidolon4 ? Active.E4DomainDefenseShredFraction : Active.DomainDefenseShredFraction;
}
