using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    internal readonly NaughtDashState Dash = new();
    internal readonly NaughtCharmRuntime Charms = new();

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

    // Slashed Dream Resource (0 to 9, max 9)
    internal int SlashedDream;
    public const int MaxSlashedDream = WeepBalance.MaxSlashedDream;

    // Basekit Overflow Dream points (up to 3 base, 5 with E5, refunded after Ultimate concludes)
    internal int OverflowDream;
    public const int BaseMaxOverflowDream = WeepBalance.BaseMaxOverflowDream;
    public const int E5MaxOverflowDream = WeepBalance.E5MaxOverflowDream;
    public static int CurrentMaxOverflowDream =>
        HasEidolon5 ? E5MaxOverflowDream : BaseMaxOverflowDream;

    // Nihility Ledger: 3 Inscription Sockets (0: Soul, 1: Tide, 2: Ruin) — start empty;
    // A2 (Red Oni), A4 (Abyss Grip), and A6 (Thunder Core) are base-kit Ascension Traces.
    internal string[] EquippedCharms => Charms.Equipped;

    public const int AscensionCount = 3;

    public static bool IsAscensionUnlocked(int index) =>
        index >= 0 && index < AscensionCount && NihilityProgression.IsAscensionUnlocked(index);

    // Nihility Ledger: 7 Eidolons (E1..E6 + EX), always active when unlocked via ChrysosLib progression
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

    public static float OdachiReachMultiplier
    {
        get
        {
            float mult = 1f;
            if (HasEidolon3)
                mult += WeepBalance.E3OdachiReachBonus;
            return mult;
        }
    }

    // Charm helper accessors (world-gated non-destructively via NihilityProgression)
    public bool IsCharmSlotActive(int slot, string key) => Charms.IsSlotActive(slot, key);

    public bool HasCharm(string key) => Charms.HasCharm(key);

    public bool HasSoulCharm(string key) => Charms.HasSoul(key);

    public bool HasTideCharm(string key) => Charms.HasTide(key);

    public bool HasRuinCharm(string key) => Charms.HasRuin(key);

    // Base-kit Ascension Traces (A2 / A4 / A6), always active when unlocked via ChrysosLib progression
    public static bool HasRedOniTrace => IsAscensionUnlocked(0);
    public static bool HasAbyssGrip => IsAscensionUnlocked(1);
    public static bool HasThunderCore => IsAscensionUnlocked(2);

    // Slot 0 (Soul) Inscriptions
    public bool HasNamelessDecoy => HasSoulCharm("NamelessDecoy");
    public bool HasFleetingStep => HasSoulCharm("FleetingStep");
    public bool HasMirageWeft => HasSoulCharm("MirageWeft");
    public bool HasRainleafPhasing => HasSoulCharm("Rainleaf");
    public bool HasStillWater => HasSoulCharm("StillWater");

    // Slot 1 (Tide) Inscriptions
    public bool HasBloodLotus => HasTideCharm("BloodLotus");
    public bool HasShadowMarionette => HasTideCharm("ShadowMarionette");
    public bool HasWitheredRiver => HasTideCharm("WitheredRiver");
    public bool HasShadowCrucible => HasTideCharm("ShadowCrucible");
    public bool HasDepartedSiphon => HasTideCharm("DepartedSiphon");

    // Slot 2 (Ruin) Inscriptions
    public bool HasKarmaSever => HasRuinCharm("KarmaSever");
    public bool HasVoidHorizon => HasRuinCharm("VoidHorizon");
    public bool HasBladesongRain => HasRuinCharm("BladesongRain");
    public bool HasSynchronizedExecution => HasRuinCharm("SynchronizedExecution");
    public bool HasEmancipatorWill => HasRuinCharm("EmancipatorWill");

    // Charm Dynamic Buff Timers & States (forwarded to NaughtCharmRuntime)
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
    private int pendingThunderBolts;
    private int thunderBoltCooldown;
    private WeepNpcRef thunderPrimaryTarget;
    private Vector2 thunderFallbackOrigin = Vector2.Zero;
    private int thunderBarrageId;
    internal int LastRewardedThunderBarrage { get; set; }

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

    private uint nextCloneSequence;

    public uint AllocateCloneSequence() => ++nextCloneSequence;

    internal delegate void HitModifierCallback(ref NPC.HitModifiers modifiers);

    public bool IsNaughtHeld => Player.HeldItem?.type == ModContent.ItemType<Naught>();
    public bool IsNaughtActive =>
        IsNaughtHeld
        || ChrysosStow.IsPlayerInStowWindow(Player.whoAmI, NihilityProgression.AcheronHeirKey);
    public bool IsNaughtEquipped => IsNaughtActive;
    private int ultLockedSlot = -1;
    private int bladeUltimateCastId;

    public int CountActiveClones() => NaughtClone.CountForOwner(Player.whoAmI);

    public int ActiveCloneCount => CountActiveClones();

    private Item? lastKnownNaughtItem;
    private Item? fallbackNaughtItem;
    private bool suppressNaughtHitModifiers;
    private bool suppressNaughtItemOnHit;
    private bool activeStrikeIsUltimate;
    private bool activeStrikeIsE6InheritedUlt;
    private bool isInsideStrikeNPC;
    private bool isPropagatingMarionette;
    public bool IsPropagatingMarionette => isPropagatingMarionette;

    // E2 (Mute Thunder): passive +1 Slashed Dream while wielding Naught in combat
    public const int E2CombatTimeoutTicks = WeepBalance.E2CombatTimeoutTicks;
    public static int E2SlashedDreamInterval => WeepBalance.Active.E2PassiveDreamIntervalTicks;

    public const int MarionetteCycleIntervalTicks = WeepBalance.MarionetteCycleIntervalTicks;

    private readonly Dictionary<int, ulong> selfDebuffCooldowns = new();
    private readonly Dictionary<int, ulong> alliedDebuffCooldowns = new();
    private ulong selfDebuffGlobalReadyAt;
    private ulong alliedDebuffGlobalReadyAt;
    public static int SelfDebuffGlobalCooldownTicks =>
        WeepBalance.Active.SelfDebuffGlobalCooldownTicks;
    public static int SelfDebuffCooldownTicks => WeepBalance.Active.SelfDebuffCooldownTicks;
    public static int AlliedDebuffGlobalCooldownTicks =>
        WeepBalance.Active.AlliedDebuffGlobalCooldownTicks;
    public static int AlliedDebuffCooldownTicks => WeepBalance.Active.AlliedDebuffCooldownTicks;
    public const int BalefireBindCooldownTicks = WeepBalance.BalefireBindCooldownTicks;
    internal uint DebuffSession { get; private set; }
    internal ulong MirageWeftDebuffReadyAt { get; set; }
    public const int AbyssGripDebuffDuration = WeepBalance.AbyssGripDebuffDurationTicks;
    public const int WitheredRiverDebuffDuration = WeepBalance.WitheredRiverDebuffDurationTicks;

    public const int BaseCycleSlashCount = WeepBalance.BaseCycleSlashCount;
    public const int CycleSlashIntervalTicks = WeepOctoboltTuning.CollectorFlowTravelTicks;

    internal uint LastCloneCycleFrame;
    internal bool HasLastCloneCycleFrame;
    private float? lastCycleSlashAngle;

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
        // Legacy "EnabledEidolons", "UnlockedEidolons", and retired starter charm keys
        // (RedOni, AbyssGrip, ThunderCore) are cleared: A2/A4/A6 and Eidolons are now
        // progression-unlocked base kit via ChrysosLib.
    }

    public override void PostUpdateRunSpeeds()
    {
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
