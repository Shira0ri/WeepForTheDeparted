using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using ChrysosLib;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Player-owned charm loadout, inscription preferences, and dynamic charm/passive
/// buff and cooldown timers (Rainleaf, Still Water, Thunder Core, Emancipator,
/// Departed Siphon, Fleeting Step, Marionette, Red Oni opener, and E2 passive Dream).
/// </summary>
internal sealed class NaughtCharmRuntime
{
    internal static IReadOnlyList<string[]> CharmOrderTable => CharmOrder;

    private static readonly string[][] CharmOrder =
    [
        ["", "NamelessDecoy", "FleetingStep", "MirageWeft", "Rainleaf", "StillWater"],
        ["", "BloodLotus", "ShadowMarionette", "WitheredRiver", "ShadowCrucible", "DepartedSiphon"],
        [
            "",
            "KarmaSever",
            "VoidHorizon",
            "BladesongRain",
            "SynchronizedExecution",
            "EmancipatorWill",
        ],
    ];

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct CharmLoadout(byte Soul, byte Tide, byte Ruin)
    {
        internal bool Valid => Soul <= 5 && Tide <= 5 && Ruin <= 5;

        internal void Write(BinaryWriter writer)
        {
            writer.Write(Soul);
            writer.Write(Tide);
            writer.Write(Ruin);
        }

        internal static CharmLoadout Read(BinaryReader reader) =>
            new(reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
    }

    internal string[] Equipped { get; } = ["", "", ""];
    internal CharmLoadout? PreferredLoadout { get; set; }
    internal CharmLoadout CopiedPreference { get; set; }
    internal CharmLoadout? LastSentLoadout { get; set; }

    internal int VoidPhasingTimer { get; set; }
    internal int VoidPhasingCooldown { get; set; }
    internal int ClientRainleafGraceTicks { get; set; }
    internal bool TookAuthoritativeHurtThisTick { get; set; }
    internal int StillWaterFocusTimer { get; set; }
    internal int ThunderCoreBuffTimer { get; set; }
    internal int EmancipatorCritBuffTimer { get; set; }
    internal int SiphonMoveSpeedTimer { get; set; }
    internal int FleetingStepDreamCooldown { get; set; }
    internal int FleetingStepSlowTimer { get; set; }
    internal int E2CombatActivityTimer { get; set; }
    internal int E2PassiveDreamTimer { get; set; }
    internal int MarionetteCycleTimer { get; set; }
    internal bool RedOniBossEncounterTriggered { get; private set; }
    internal bool RedOniKnotPrimed { get; private set; }
    internal int NoBossAliveTicks { get; private set; }

    internal bool IsPhaseImmune => VoidPhasingTimer > 0 || ClientRainleafGraceTicks > 0;
    internal bool IsThunderCoreActive => ThunderCoreBuffTimer > 0;
    internal bool IsEmancipatorCritActive => EmancipatorCritBuffTimer > 0;
    internal bool IsSiphonMoveSpeedActive => SiphonMoveSpeedTimer > 0;
    internal bool IsFleetingStepSlowActive => HasSoul("FleetingStep") && FleetingStepSlowTimer > 0;
    internal bool CanTriggerRedOniBossEncounter => !RedOniBossEncounterTriggered;

    internal bool IsStillWaterActive(bool naughtActive) =>
        HasSoul("StillWater")
        && naughtActive
        && StillWaterFocusTimer >= WeepBalance.StillWaterFocusDurationTicks;

    internal bool IsSlotActive(int slot, string key) =>
        slot >= 0
        && slot < Equipped.Length
        && string.Equals(Equipped[slot], key, StringComparison.Ordinal)
        && NihilityProgression.IsCharmUnlocked(key);

    internal bool HasCharm(string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;

        for (int i = 0; i < Equipped.Length; i++)
        {
            if (
                string.Equals(Equipped[i], key, StringComparison.Ordinal)
                && NihilityProgression.IsCharmUnlocked(key)
            )
                return true;
        }
        return false;
    }

    internal bool HasSoul(string key) => IsSlotActive(0, key);

    internal bool HasTide(string key) => IsSlotActive(1, key);

    internal bool HasRuin(string key) => IsSlotActive(2, key);

    internal CharmLoadout CaptureLoadout() =>
        new(
            (byte)Math.Max(0, Array.IndexOf(CharmOrder[0], Equipped[0])),
            (byte)Math.Max(0, Array.IndexOf(CharmOrder[1], Equipped[1])),
            (byte)Math.Max(0, Array.IndexOf(CharmOrder[2], Equipped[2]))
        );

    internal void ApplyLoadout(CharmLoadout loadout)
    {
        Equipped[0] = CharmOrder[0][loadout.Soul];
        Equipped[1] = CharmOrder[1][loadout.Tide];
        Equipped[2] = CharmOrder[2][loadout.Ruin];
    }

    internal void ApplyUnlockedLoadout(CharmLoadout loadout)
    {
        static byte Unlocked(int slot, byte index) =>
            index == 0 || NihilityProgression.IsCharmUnlocked(CharmOrder[slot][index])
                ? index
                : (byte)0;

        ApplyLoadout(
            new CharmLoadout(
                Unlocked(0, loadout.Soul),
                Unlocked(1, loadout.Tide),
                Unlocked(2, loadout.Ruin)
            )
        );
    }

    internal bool SetPreference(int slot, string key, bool singlePlayer)
    {
        if (slot < 0 || slot >= 3)
            return false;

        if (singlePlayer)
        {
            Equipped[slot] = key;
            PreferredLoadout = null;
            return false;
        }

        CharmLoadout value = PreferredLoadout ?? CaptureLoadout();
        byte index = (byte)Math.Max(0, Array.IndexOf(CharmOrder[slot], key));
        PreferredLoadout = slot switch
        {
            0 => value with { Soul = index },
            1 => value with { Tide = index },
            _ => value with { Ruin = index },
        };
        return true;
    }

    internal List<string> CaptureSaveKeys()
    {
        if (PreferredLoadout is { } preferences)
        {
            return
            [
                CharmOrder[0][preferences.Soul],
                CharmOrder[1][preferences.Tide],
                CharmOrder[2][preferences.Ruin],
            ];
        }

        return [.. Equipped];
    }

    internal void LoadSavedKeys(IReadOnlyList<string>? keys)
    {
        Array.Fill(Equipped, string.Empty);
        if (keys == null)
            return;

        for (int i = 0; i < 3 && i < keys.Count; i++)
        {
            string key = keys[i] ?? string.Empty;
            Equipped[i] = Array.IndexOf(CharmOrder[i], key) > 0 ? key : string.Empty;
        }
    }

    internal bool ResetTransientTimers()
    {
        ClientRainleafGraceTicks = 0;
        TookAuthoritativeHurtThisTick = false;
        FleetingStepDreamCooldown = 0;
        ThunderCoreBuffTimer = 0;
        RedOniBossEncounterTriggered = false;
        RedOniKnotPrimed = false;
        NoBossAliveTicks = 0;
        MarionetteCycleTimer = 0;

        bool fleetingStepWasActive = FleetingStepSlowTimer > 0;
        FleetingStepSlowTimer = 0;
        VoidPhasingTimer = 0;
        VoidPhasingCooldown = 0;
        StillWaterFocusTimer = 0;
        EmancipatorCritBuffTimer = 0;
        SiphonMoveSpeedTimer = 0;
        E2CombatActivityTimer = 0;
        E2PassiveDreamTimer = 0;
        return fleetingStepWasActive;
    }

    internal void MarkRedOniBossEncounterTriggered()
    {
        RedOniBossEncounterTriggered = true;
        NoBossAliveTicks = 0;
    }

    internal void ArmRedOniKnotPrimed() => RedOniKnotPrimed = true;

    internal void ClearRedOniKnotPrimed() => RedOniKnotPrimed = false;

    internal void SetRedOniKnotPrimed(bool primed) => RedOniKnotPrimed = primed;

    internal void TickRedOniBossEncounterReset(bool frozen, bool anyBossAlive)
    {
        if (!RedOniBossEncounterTriggered && !RedOniKnotPrimed)
            return;

        if (anyBossAlive)
        {
            NoBossAliveTicks = 0;
        }
        else if (!frozen)
        {
            NoBossAliveTicks++;
            if (NoBossAliveTicks >= WeepBalance.RedOniEncounterResetTicks)
            {
                RedOniBossEncounterTriggered = false;
                RedOniKnotPrimed = false;
                NoBossAliveTicks = 0;
            }
        }
    }

    internal void MarkE2CombatActivity() =>
        E2CombatActivityTimer = WeepBalance.E2CombatTimeoutTicks;

    internal void ActivateVoidPhasing()
    {
        VoidPhasingTimer = WeepBalance.Active.RainleafInvulnTicks;
        VoidPhasingCooldown = ChrysosDebug.PassiveCooldown(
            WeepBalance.Active.RainleafCooldownTicks
        );
    }

    internal void TickRainleafAuthority(
        bool frozen,
        bool naughtActive,
        bool inUltimate,
        bool playerAlive,
        int prevStatLife,
        int currentStatLife,
        int thresholdHp,
        out bool setImmuneNoBlink,
        out bool shouldTriggerVoidPhasing
    )
    {
        setImmuneNoBlink = false;
        if (VoidPhasingTimer > 0)
        {
            VoidPhasingTimer--;
            setImmuneNoBlink = true;
        }

        if (ChrysosDebug.NoPassiveCooldowns)
            VoidPhasingCooldown = 0;
        else if (VoidPhasingCooldown > 0 && !frozen)
            VoidPhasingCooldown--;

        shouldTriggerVoidPhasing = false;
        if (
            naughtActive
            && HasSoul("Rainleaf")
            && VoidPhasingCooldown <= 0
            && VoidPhasingTimer <= 0
            && !inUltimate
            && playerAlive
            && prevStatLife > 0
        )
        {
            bool crossedThreshold = prevStatLife > thresholdHp && currentStatLife <= thresholdHp;
            bool drainingAtThreshold =
                currentStatLife <= thresholdHp
                && (currentStatLife < prevStatLife || TookAuthoritativeHurtThisTick);
            shouldTriggerVoidPhasing = crossedThreshold || drainingAtThreshold;
        }

        TookAuthoritativeHurtThisTick = false;
    }

    internal bool CanAcceptServerRainleafRequest(
        bool authority,
        bool playerAlive,
        bool inUltimate,
        int currentStatLife,
        int thresholdHp,
        bool naughtActive
    ) =>
        authority
        && playerAlive
        && !inUltimate
        && VoidPhasingCooldown <= 0
        && VoidPhasingTimer <= 0
        && currentStatLife <= thresholdHp
        && naughtActive
        && HasSoul("Rainleaf");

    internal bool ResetStillWaterOnDamage()
    {
        bool wasActive = StillWaterFocusTimer >= WeepBalance.StillWaterFocusDurationTicks;
        StillWaterFocusTimer = 0;
        return wasActive;
    }

    internal bool TickStillWaterAuthority(bool playerAlive, bool naughtActive, bool serverLostLife)
    {
        if (!HasSoul("StillWater") || !playerAlive)
        {
            StillWaterFocusTimer = 0;
            return false;
        }

        if (!naughtActive)
            return false;

        if (serverLostLife)
            return true;

        if (StillWaterFocusTimer < WeepBalance.StillWaterFocusDurationTicks)
            StillWaterFocusTimer++;

        return false;
    }

    internal bool TickCharmBuffTimersAuthority(bool frozen, bool playerAlive, bool inUltimate)
    {
        if (ThunderCoreBuffTimer > 0 && !frozen)
            ThunderCoreBuffTimer--;

        if (!playerAlive || !HasRuin("EmancipatorWill"))
            EmancipatorCritBuffTimer = 0;
        else if (EmancipatorCritBuffTimer > 0 && !inUltimate && !frozen)
            EmancipatorCritBuffTimer--;

        if (!playerAlive || !HasTide("DepartedSiphon"))
            SiphonMoveSpeedTimer = 0;
        else if (SiphonMoveSpeedTimer > 0 && !inUltimate && !frozen)
            SiphonMoveSpeedTimer--;

        if (!frozen)
        {
            int dreamCd = FleetingStepDreamCooldown;
            ChrysosDebug.TickPassiveCooldown(ref dreamCd);
            FleetingStepDreamCooldown = dreamCd;
        }

        if (!playerAlive || !HasSoul("FleetingStep"))
        {
            FleetingStepSlowTimer = 0;
            return false;
        }

        if (FleetingStepSlowTimer <= 0 || frozen)
            return false;

        return --FleetingStepSlowTimer == 0;
    }

    internal bool TickMarionetteCycleAuthority(bool frozen, bool playerAlive, int activeClones)
    {
        if (!playerAlive || !HasTide("ShadowMarionette") || activeClones <= 0)
        {
            MarionetteCycleTimer = 0;
            return false;
        }

        if (frozen)
            return false;

        MarionetteCycleTimer++;
        if (MarionetteCycleTimer >= WeepBalance.MarionetteCycleIntervalTicks)
        {
            MarionetteCycleTimer = 0;
            return true;
        }

        return false;
    }

    internal bool TickE2PassiveDreamAuthority(
        bool frozen,
        bool playerAlive,
        bool hasEidolon2,
        bool naughtActive,
        bool bossNearby
    )
    {
        if (!playerAlive || !hasEidolon2)
        {
            E2CombatActivityTimer = 0;
            E2PassiveDreamTimer = 0;
            return false;
        }

        if (frozen)
            return false;

        if (E2CombatActivityTimer > 0)
            E2CombatActivityTimer--;

        bool inCombat = E2CombatActivityTimer > 0 || bossNearby;
        if (naughtActive && inCombat)
        {
            E2PassiveDreamTimer++;
            if (E2PassiveDreamTimer >= WeepBalance.Active.E2PassiveDreamIntervalTicks)
            {
                E2PassiveDreamTimer = 0;
                return true;
            }
        }
        else
        {
            E2PassiveDreamTimer = 0;
        }

        return false;
    }

    internal void TickReplicaTimers(
        bool alive,
        bool frozen,
        bool inUltimate,
        bool hasEidolon2,
        bool naughtActive
    )
    {
        if (ClientRainleafGraceTicks > 0)
            ClientRainleafGraceTicks--;
        if (VoidPhasingTimer > 0)
            VoidPhasingTimer--;

        if (!frozen)
        {
            int dreamCd = FleetingStepDreamCooldown;
            ChrysosDebug.TickPassiveCooldown(ref dreamCd);
            FleetingStepDreamCooldown = dreamCd;

            int phasingCd = VoidPhasingCooldown;
            ChrysosDebug.TickPassiveCooldown(ref phasingCd);
            VoidPhasingCooldown = phasingCd;
        }

        if (!alive || !HasRuin("EmancipatorWill"))
            EmancipatorCritBuffTimer = 0;
        else if (EmancipatorCritBuffTimer > 0 && !inUltimate && !frozen)
            EmancipatorCritBuffTimer--;

        if (!alive || !HasTide("DepartedSiphon"))
            SiphonMoveSpeedTimer = 0;
        else if (SiphonMoveSpeedTimer > 0 && !inUltimate && !frozen)
            SiphonMoveSpeedTimer--;

        if (!frozen && ThunderCoreBuffTimer > 0)
            ThunderCoreBuffTimer--;

        if (!alive || !hasEidolon2)
        {
            E2CombatActivityTimer = 0;
            E2PassiveDreamTimer = 0;
        }
        else if (!frozen)
        {
            if (E2CombatActivityTimer > 0)
                E2CombatActivityTimer--;
            if (
                naughtActive
                && E2CombatActivityTimer > 0
                && E2PassiveDreamTimer < WeepBalance.Active.E2PassiveDreamIntervalTicks
            )
                E2PassiveDreamTimer++;
        }

        if (!alive || !HasSoul("FleetingStep"))
            FleetingStepSlowTimer = 0;
        else if (FleetingStepSlowTimer > 0 && !frozen)
            FleetingStepSlowTimer--;

        if (!HasSoul("StillWater") || !alive)
            StillWaterFocusTimer = 0;
        else if (naughtActive && StillWaterFocusTimer < WeepBalance.StillWaterFocusDurationTicks)
            StillWaterFocusTimer++;
    }
}
