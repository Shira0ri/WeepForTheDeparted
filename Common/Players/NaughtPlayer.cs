using System;
using System.Collections.Generic;
using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    internal readonly NaughtDashState Dash = new();
    internal readonly NaughtCharmRuntime Charms = new();
    internal readonly UltCameraController Camera = new();
    internal readonly NaughtClientSync ClientSync = new();
    internal readonly NaughtDebuffTracker Debuffs = new();
    internal readonly ThunderCoreBarrageController ThunderBarrage = new();
    internal readonly NaughtNetSyncState NetSync = new();
    internal readonly NaughtInputState Input = new();

    internal int DashCooldown
    {
        get => Dash.Cooldown;
        set => Dash.Cooldown = value;
    }

    internal int DashCharges
    {
        get => Dash.Charges;
        set => Dash.Charges = value;
    }

    internal int DashRecastCooldown
    {
        get => Dash.RecastCooldown;
        set => Dash.RecastCooldown = value;
    }

    internal int DashRecastWindow
    {
        get => Dash.RecastWindow;
        set => Dash.RecastWindow = value;
    }

    internal int DashBlinkHideTicks
    {
        get => Dash.BlinkHideTicks;
        set => Dash.BlinkHideTicks = value;
    }

    internal int DomainCooldown;
    internal int DomainHoldTimer;
    internal int ExFollowUpCooldown;

    internal int SlashedDream;
    public const int MaxSlashedDream = WeepBalance.MaxSlashedDream;

    internal int OverflowDream;
    public const int BaseMaxOverflowDream = WeepBalance.BaseMaxOverflowDream;
    public const int E5MaxOverflowDream = WeepBalance.E5MaxOverflowDream;
    public static int CurrentMaxOverflowDream =>
        HasEidolon5 ? E5MaxOverflowDream : BaseMaxOverflowDream;

    internal string[] EquippedCharms => Charms.Equipped;

    public const int AscensionCount = 3;

    public static bool IsAscensionUnlocked(int index) =>
        index >= 0 && index < AscensionCount && NihilityProgression.IsAscensionUnlocked(index);

    public const int EidolonCount = 7;

    public static bool IsEidolonUnlocked(int index) =>
        index >= 0 && index < EidolonCount && NihilityProgression.IsEidolonUnlocked(index);

    public static bool IsEidolonActive(int index) => IsEidolonUnlocked(index);

    public static bool HasEidolon1 => IsEidolonActive(0);
    public static bool HasEidolon2 => IsEidolonActive(1);
    public static bool HasEidolon3 => IsEidolonActive(2);
    public static bool HasEidolon4 => IsEidolonActive(3);
    public static bool HasEidolon5 => IsEidolonActive(4);
    public static bool HasEidolon6 => IsEidolonActive(5);
    public static bool HasEidolonHorizon => IsEidolonActive(6);

    public static float OdachiReachMultiplier =>
        HasEidolon3 ? 1f + WeepBalance.E3OdachiReachBonus : 1f;

    public bool IsCharmSlotActive(int slot, string key) => Charms.IsSlotActive(slot, key);

    public bool HasCharm(string key) => Charms.HasCharm(key);

    public bool HasSoulCharm(string key) => Charms.HasSoul(key);

    public bool HasTideCharm(string key) => Charms.HasTide(key);

    public bool HasRuinCharm(string key) => Charms.HasRuin(key);

    public static bool HasRedOniTrace => IsAscensionUnlocked(0);
    public static bool HasAbyssGrip => IsAscensionUnlocked(1);
    public static bool HasThunderCore => IsAscensionUnlocked(2);

    public bool HasNamelessDecoy => HasSoulCharm("NamelessDecoy");
    public bool HasFleetingStep => HasSoulCharm("FleetingStep");
    public bool HasMirageWeft => HasSoulCharm("MirageWeft");
    public bool HasRainleafPhasing => HasSoulCharm("Rainleaf");
    public bool HasStillWater => HasSoulCharm("StillWater");

    public bool HasBloodLotus => HasTideCharm("BloodLotus");
    public bool HasShadowMarionette => HasTideCharm("ShadowMarionette");
    public bool HasWitheredRiver => HasTideCharm("WitheredRiver");
    public bool HasShadowCrucible => HasTideCharm("ShadowCrucible");
    public bool HasDepartedSiphon => HasTideCharm("DepartedSiphon");

    public bool HasKarmaSever => HasRuinCharm("KarmaSever");
    public bool HasVoidHorizon => HasRuinCharm("VoidHorizon");
    public bool HasBladesongRain => HasRuinCharm("BladesongRain");
    public bool HasSynchronizedExecution => HasRuinCharm("SynchronizedExecution");
    public bool HasEmancipatorWill => HasRuinCharm("EmancipatorWill");

    internal int VoidPhasingTimer
    {
        get => Charms.VoidPhasingTimer;
        set => Charms.VoidPhasingTimer = value;
    }

    internal int VoidPhasingCooldown
    {
        get => Charms.VoidPhasingCooldown;
        set => Charms.VoidPhasingCooldown = value;
    }

    public static int VoidPhasingDuration => WeepBalance.Active.RainleafInvulnTicks;
    public static int VoidPhasingCooldownDuration => WeepBalance.Active.RainleafCooldownTicks;
    private int prevStatLife = -1;
    public const int StillWaterFocusDuration = WeepBalance.StillWaterFocusDurationTicks;

    internal int StillWaterFocusTimer
    {
        get => Charms.StillWaterFocusTimer;
        set => Charms.StillWaterFocusTimer = value;
    }

    public bool IsStillWaterActive => Charms.IsStillWaterActive(IsNaughtActive);

    internal int ThunderCoreBuffTimer
    {
        get => Charms.ThunderCoreBuffTimer;
        set => Charms.ThunderCoreBuffTimer = value;
    }

    public bool IsThunderCoreActive => Charms.IsThunderCoreActive;
    public const int ThunderBoltTotalCount = WeepBalance.ThunderBoltTotalCount;
    public const int ThunderBoltIntervalTicks = WeepBalance.ThunderBoltIntervalTicks;

    internal int LastRewardedThunderBarrage
    {
        get => ThunderBarrage.LastRewardedBarrage;
        set => ThunderBarrage.LastRewardedBarrage = value;
    }

    internal int EmancipatorCritBuffTimer
    {
        get => Charms.EmancipatorCritBuffTimer;
        set => Charms.EmancipatorCritBuffTimer = value;
    }

    public bool IsEmancipatorCritActive => Charms.IsEmancipatorCritActive;

    internal int SiphonMoveSpeedTimer
    {
        get => Charms.SiphonMoveSpeedTimer;
        set => Charms.SiphonMoveSpeedTimer = value;
    }

    public bool IsSiphonMoveSpeedActive => Charms.IsSiphonMoveSpeedActive;

    internal int FleetingStepDreamCooldown
    {
        get => Charms.FleetingStepDreamCooldown;
        set => Charms.FleetingStepDreamCooldown = value;
    }

    internal int FleetingStepSlowTimer
    {
        get => Charms.FleetingStepSlowTimer;
        set => Charms.FleetingStepSlowTimer = value;
    }

    public bool IsFleetingStepSlowActive => Charms.IsFleetingStepSlowActive;

    public int UltimateRecastCooldown { get; set; }

    public const int RedOniEncounterResetTicks = WeepBalance.RedOniEncounterResetTicks;
    internal bool RedOniKnotPrimed => Charms.RedOniKnotPrimed;

    private uint nextCloneSequence;

    public uint AllocateCloneSequence() => ++nextCloneSequence;

    internal delegate void HitModifierCallback(ref NPC.HitModifiers modifiers);

    public bool IsNaughtHeld =>
        Player.HeldItem != null && WeepProjectileKinds.IsNaughtItemType(Player.HeldItem.type);
    public bool IsNaughtActive =>
        IsNaughtHeld
        || ChrysosResonance.IsPlayerResonating(Player.whoAmI, NihilityProgression.AcheronHeirKey);
    public bool IsNaughtEquipped => IsNaughtActive;
    internal int UltLockedSlot { get; set; } = -1;
    private int bladeUltimateCastId;

    internal NaughtStrikeExecutor.State strikeState;

    public int CountActiveClones() => NaughtClone.CountForOwner(Player.whoAmI);

    public int ActiveCloneCount => CountActiveClones();

    private Item? lastKnownNaughtItem;
    private Item? fallbackNaughtItem;
    public bool IsPropagatingMarionette => strikeState.IsPropagatingMarionette;

    public const int E2CombatTimeoutTicks = WeepBalance.E2CombatTimeoutTicks;
    public static int E2SlashedDreamInterval => WeepBalance.Active.E2PassiveDreamIntervalTicks;

    public const int MarionetteCycleIntervalTicks = WeepBalance.MarionetteCycleIntervalTicks;

    public static int SelfDebuffGlobalCooldownTicks =>
        WeepBalance.Active.SelfDebuffGlobalCooldownTicks;
    public static int SelfDebuffCooldownTicks => WeepBalance.Active.SelfDebuffCooldownTicks;
    public static int AlliedDebuffGlobalCooldownTicks =>
        WeepBalance.Active.AlliedDebuffGlobalCooldownTicks;
    public static int AlliedDebuffCooldownTicks => WeepBalance.Active.AlliedDebuffCooldownTicks;
    public const int BalefireBindCooldownTicks = WeepBalance.BalefireBindCooldownTicks;
    internal uint DebuffSession => Debuffs.Session;

    internal ulong MirageWeftDebuffReadyAt
    {
        get => Debuffs.MirageWeftDebuffReadyAt;
        set => Debuffs.MirageWeftDebuffReadyAt = value;
    }

    internal void RecordSelfDebuffApplication(int debuffType, ulong applicationTick) =>
        Debuffs.RecordDebuffApplication(isSelf: true, debuffType, applicationTick);

    internal void ApplyDebuffRewardCounters(ulong mirageReadyAt, int lastThunderBarrage)
    {
        MirageWeftDebuffReadyAt = mirageReadyAt;
        LastRewardedThunderBarrage = lastThunderBarrage;
    }

    public const int AbyssGripDebuffDuration = WeepBalance.AbyssGripDebuffDurationTicks;
    public const int WitheredRiverDebuffDuration = WeepBalance.WitheredRiverDebuffDurationTicks;

    public const int BaseCycleSlashCount = WeepBalance.BaseCycleSlashCount;
    public const int CycleSlashIntervalTicks = WeepOctoboltTuning.CollectorFlowTravelTicks;

    internal uint LastCloneCycleFrame;
    internal bool HasLastCloneCycleFrame;

    public override void SaveData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        tag["EquippedCharms"] = Charms.CaptureSaveKeys();
    }

    public override void LoadData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        Charms.LoadSavedKeys(
            tag.ContainsKey("EquippedCharms") ? tag.Get<List<string>>("EquippedCharms") : null
        );
    }

    public override void PostUpdateRunSpeeds()
    {
        ChrysosSuspendedStateHelper.FinishRegenFreezeTick(Player, ref suspendedState, IsInUltimate);
        if (VoidPhasingTimer > 0)
        {
            float rainleafMult = WeepBalance.Active.RainleafSpeedMult;
            Player.runAcceleration *= rainleafMult;
            Player.maxRunSpeed *= rainleafMult;
        }
        else if (IsSiphonMoveSpeedActive)
        {
            Player.runAcceleration *= WeepBalance.SiphonMoveSpeedMult;
            Player.maxRunSpeed *= WeepBalance.SiphonMoveSpeedMult;
        }
    }
}
