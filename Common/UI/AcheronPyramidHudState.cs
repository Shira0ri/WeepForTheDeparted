using System;
using System.Runtime.InteropServices;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronPyramidHudState
{
    internal static int GetSelfDebuffCd(NaughtPlayer mp) =>
        WeepNet.Authority
            ? mp.Debuffs.GetSelfGlobalCooldownRemaining(CrimsonKnotSystem.DebuffTick)
            : mp.Debuffs.ReplicaSelfGlobalCooldown;

    internal static int GetAlliedDebuffCd(NaughtPlayer mp) =>
        WeepNet.Authority
            ? mp.Debuffs.GetAlliedGlobalCooldownRemaining(CrimsonKnotSystem.DebuffTick)
            : mp.Debuffs.ReplicaAlliedGlobalCooldown;

    internal static int GetMirageWeftCd(NaughtPlayer mp) =>
        WeepNet.Authority
            ? mp.Debuffs.GetMirageWeftCooldownRemaining(CrimsonKnotSystem.DebuffTick)
            : mp.Debuffs.ReplicaMirageWeftCooldown;

    internal enum CellKind
    {
        Empty = 0,
        Passive = 1,
        Ready = 2,
        Cooldown = 3,
        Active = 4,
        Charging = 5,
        ChargeFull = 6,
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct CharmCellState(
        CellKind Kind,
        string CharmKey,
        float Progress,
        int RemainingTicks
    );

    internal static CharmCellState BuildCharmCellState(NaughtPlayer mp, int slot)
    {
        if (mp.EquippedCharms is null || (uint)slot >= (uint)mp.EquippedCharms.Length)
            return new CharmCellState(CellKind.Empty, string.Empty, 0f, 0);

        string key = mp.EquippedCharms[slot];
        if (string.IsNullOrEmpty(key) || !NihilityProgression.IsCharmUnlocked(key))
            return new CharmCellState(CellKind.Empty, string.Empty, 0f, 0);

        NaughtBalanceProfile p = WeepBalance.Active;
        return slot switch
        {
            0 => BuildSoulCellState(mp, key, p),
            1 => BuildTideCellState(mp, key),
            2 => BuildRuinCellState(mp, key),
            _ => new CharmCellState(CellKind.Empty, string.Empty, 0f, 0),
        };
    }

    private static CharmCellState BuildSoulCellState(
        NaughtPlayer mp,
        string key,
        NaughtBalanceProfile p
    ) =>
        key switch
        {
            "FleetingStep" => mp.FleetingStepSlowTimer > 0
                ? ActiveState(key, mp.FleetingStepSlowTimer, p.FleetingStepSlowTicks)
                : CooldownOrReady(key, mp.FleetingStepDreamCooldown, p.FleetingStepCooldownTicks),
            "MirageWeft" => CooldownOrReady(
                key,
                GetMirageWeftCd(mp),
                NaughtPlayer.SelfDebuffCooldownTicks
            ),
            "Rainleaf" => mp.VoidPhasingTimer > 0
                ? ActiveState(key, mp.VoidPhasingTimer, p.RainleafInvulnTicks)
                : CooldownOrReady(key, mp.VoidPhasingCooldown, p.RainleafCooldownTicks),
            "StillWater" => ChargeState(
                key,
                mp.StillWaterFocusTimer,
                WeepBalance.StillWaterFocusDurationTicks
            ),
            _ => new CharmCellState(CellKind.Passive, key, 0f, 0),
        };

    private static CharmCellState BuildTideCellState(NaughtPlayer mp, string key) =>
        key switch
        {
            "ShadowMarionette" => mp.Charms.MarionetteCycleTimer > 0
                ? ChargeState(
                    key,
                    mp.Charms.MarionetteCycleTimer,
                    WeepBalance.MarionetteCycleIntervalTicks
                )
                : new CharmCellState(CellKind.Ready, key, 0f, 0),
            "DepartedSiphon" => mp.SiphonMoveSpeedTimer > 0
                ? ActiveState(key, mp.SiphonMoveSpeedTimer, WeepBalance.SiphonMoveSpeedTicks)
                : new CharmCellState(CellKind.Ready, key, 0f, 0),
            _ => new CharmCellState(CellKind.Passive, key, 0f, 0),
        };

    private static CharmCellState BuildRuinCellState(NaughtPlayer mp, string key) =>
        key switch
        {
            "EmancipatorWill" => mp.EmancipatorCritBuffTimer > 0
                ? ActiveState(
                    key,
                    mp.EmancipatorCritBuffTimer,
                    AcheronPyramidHudTuning.EmancipatorCritBuffDurationTicks
                )
                : new CharmCellState(CellKind.Ready, key, 0f, 0),
            _ => new CharmCellState(CellKind.Passive, key, 0f, 0),
        };

    private static CharmCellState CooldownOrReady(string key, int remaining, int max) =>
        remaining > 0 && max > 0
            ? new CharmCellState(
                CellKind.Cooldown,
                key,
                Math.Clamp(remaining / (float)max, 0f, 1f),
                remaining
            )
            : new CharmCellState(CellKind.Ready, key, 0f, 0);

    private static CharmCellState ActiveState(string key, int remaining, int max) =>
        new(
            CellKind.Active,
            key,
            max > 0 ? Math.Clamp(remaining / (float)max, 0f, 1f) : 1f,
            remaining
        );

    private static CharmCellState ChargeState(string key, int current, int target)
    {
        if (target <= 0 || current <= 0)
            return new CharmCellState(CellKind.Charging, key, 0f, 0);
        if (current >= target)
            return new CharmCellState(CellKind.ChargeFull, key, 1f, 0);
        return new CharmCellState(
            CellKind.Charging,
            key,
            Math.Clamp(current / (float)target, 0f, 1f),
            Math.Max(0, target - current)
        );
    }
}
