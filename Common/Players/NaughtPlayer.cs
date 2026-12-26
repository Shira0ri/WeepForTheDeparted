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
    internal int DashCooldown;
    internal int DashCharges = WeepBalance.Vanilla.DashMaxCharges;
    internal int DashRecastCooldown;
    internal int DashRecastWindow;
    internal int DashBlinkHideTicks;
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
    internal string[] EquippedCharms = new string[3] { "", "", "" };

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
    public bool IsCharmSlotActive(int slot, string key) =>
        EquippedCharms != null
        && slot >= 0
        && slot < EquippedCharms.Length
        && string.Equals(EquippedCharms[slot], key, StringComparison.Ordinal)
        && NihilityProgression.IsCharmUnlocked(key);

    public bool HasCharm(string key)
    {
        if (EquippedCharms == null || string.IsNullOrEmpty(key))
            return false;
        for (int i = 0; i < EquippedCharms.Length; i++)
        {
            if (
                string.Equals(EquippedCharms[i], key, StringComparison.Ordinal)
                && NihilityProgression.IsCharmUnlocked(key)
            )
                return true;
        }
        return false;
    }

    public bool HasSoulCharm(string key) => IsCharmSlotActive(0, key);

    public bool HasTideCharm(string key) => IsCharmSlotActive(1, key);

    public bool HasRuinCharm(string key) => IsCharmSlotActive(2, key);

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

    // Charm Dynamic Buff Timers & States
    internal int VoidPhasingTimer;
    internal int VoidPhasingCooldown;
    public static int VoidPhasingDuration => WeepBalance.Active.RainleafInvulnTicks;
    public static int VoidPhasingCooldownDuration => WeepBalance.Active.RainleafCooldownTicks;
    private int prevStatLife = -1;
    public const int StillWaterFocusDuration = WeepBalance.StillWaterFocusDurationTicks;
    internal int StillWaterFocusTimer;
    public bool IsStillWaterActive =>
        HasStillWater && IsNaughtActive && StillWaterFocusTimer >= StillWaterFocusDuration;
    internal int ThunderCoreBuffTimer;
    public bool IsThunderCoreActive => ThunderCoreBuffTimer > 0;
    public const int ThunderBoltTotalCount = WeepBalance.ThunderBoltTotalCount;
    public const int ThunderBoltIntervalTicks = WeepBalance.ThunderBoltIntervalTicks;
    private int pendingThunderBolts;
    private int thunderBoltCooldown;
    private WeepNpcRef thunderPrimaryTarget;
    private Vector2 thunderFallbackOrigin = Vector2.Zero;
    private int thunderBarrageId;
    internal int LastRewardedThunderBarrage { get; set; }
    internal int EmancipatorCritBuffTimer;
    public bool IsEmancipatorCritActive => EmancipatorCritBuffTimer > 0;
    internal int SiphonMoveSpeedTimer;
    public bool IsSiphonMoveSpeedActive => SiphonMoveSpeedTimer > 0;
    internal int FleetingStepDreamCooldown;
    internal int FleetingStepSlowTimer;
    public bool IsFleetingStepSlowActive => HasFleetingStep && FleetingStepSlowTimer > 0;

    public int UltimateRecastCooldown { get; set; }

    // Mark of the Red Oni per-encounter boss opener guard
    private bool redOniBossEncounterTriggered;
    private int noBossAliveTicks;
    public const int RedOniEncounterResetTicks = WeepBalance.RedOniEncounterResetTicks;

    private uint nextCloneSequence;

    public uint AllocateCloneSequence() => ++nextCloneSequence;

    public delegate void HitModifierCallback(ref NPC.HitModifiers modifiers);

    public bool IsNaughtHeld => Player.HeldItem?.type == ModContent.ItemType<Naught>();
    public bool IsNaughtActive =>
        IsNaughtHeld
        || ChrysosAuthoritySystem.IsPlayerInStowWindow(
            Player.whoAmI,
            NihilityProgression.AcheronHeirKey
        );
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
    private int e2CombatActivityTimer;
    private int e2PassiveDreamTimer;

    public const int MarionetteCycleIntervalTicks = WeepBalance.MarionetteCycleIntervalTicks;
    private int marionetteCycleTimer;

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
        if (preferredLoadout is { } preferences)
        {
            tag["EquippedCharms"] = new List<string>
            {
                CharmOrder[0][preferences.Soul],
                CharmOrder[1][preferences.Tide],
                CharmOrder[2][preferences.Ruin],
            };
            return;
        }

        if (EquippedCharms != null)
        {
            tag["EquippedCharms"] = new List<string>(EquippedCharms);
        }
    }

    public override void LoadData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        Array.Fill(EquippedCharms, string.Empty);
        if (tag.ContainsKey("EquippedCharms"))
        {
            var list = tag.Get<List<string>>("EquippedCharms");
            for (int i = 0; i < 3 && i < list.Count; i++)
            {
                string key = list[i] ?? string.Empty;
                EquippedCharms[i] = Array.IndexOf(CharmOrder[i], key) > 0 ? key : string.Empty;
            }
        }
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
