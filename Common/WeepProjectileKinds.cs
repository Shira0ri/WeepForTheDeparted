using System;
using System.Collections.Generic;

namespace WeepForTheDeparted.Common;

internal static class WeepProjectileKinds
{
    [Flags]
    internal enum Kind : uint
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

    private static readonly Dictionary<int, Kind> kindsByType = new();

    internal static int NaughtItemType { get; set; }
    internal static int BloodLotusShockwaveType { get; private set; }
    internal static int BloodBlossomNeedleType { get; private set; }
    internal static int ThunderCoreBoltType { get; private set; }
    internal static int VoidFissureType { get; private set; }
    internal static int MirageWeftThreadType { get; private set; }
    internal static int NaughtExWaveType { get; private set; }
    internal static int NaughtCloneType { get; private set; }
    internal static int NaughtDashType { get; private set; }
    internal static int NaughtHeldSwingType { get; private set; }
    internal static int SlashedDreamUltimateType { get; private set; }

    internal static bool IsNaughtItemType(int itemType) =>
        itemType > 0 && itemType == NaughtItemType;

    internal static bool IsMirageWeftThread(int projectileType) =>
        HasFlag(projectileType, Kind.MirageWeftThread);

    internal static bool IsNaughtExWave(int projectileType) =>
        HasFlag(projectileType, Kind.NaughtExWave);

    internal static void Register(int projectileType, string typeName)
    {
        Kind kind = typeName switch
        {
            "SlashedDreamUltimate" => Kind.SlashedDreamUltimate | Kind.TrueUltimateStrike,
            "ThunderCoreBolt" => Kind.ThunderCoreBolt | Kind.TrueUltimateStrike,
            "BloodBlossomNeedle" => Kind.BloodBlossomNeedle | Kind.TrueUltimateStrike,
            "VoidFissure" => Kind.VoidFissure | Kind.TrueUltimateStrike,
            "NaughtExWave" => Kind.NaughtExWave | Kind.TrueUltimateStrike,
            "NaughtClone" => Kind.NaughtClone,
            "NaughtDash" => Kind.NaughtDash,
            "BloodLotusShockwave" => Kind.BloodLotusShockwave,
            "MirageWeftThread" => Kind.MirageWeftThread,
            "NaughtHeldSwing" => Kind.NaughtHeldSwing | Kind.E6InheritedUltimateStrike,
            "NaughtSlashVisual" => Kind.NaughtSlashVisual | Kind.E6InheritedUltimateStrike,
            "NaughtCycleSlash" => Kind.NaughtCycleSlash | Kind.E6InheritedUltimateStrike,
            "OctoboltCrossRift" => Kind.OctoboltCrossRift | Kind.E6InheritedUltimateStrike,
            _ => Kind.None,
        };
        Register(projectileType, kind);
    }

    internal static void Register(int projectileType, Kind kind)
    {
        if (projectileType <= 0 || kind == Kind.None)
            return;

        kindsByType[projectileType] = kind;
        if ((kind & Kind.BloodLotusShockwave) != Kind.None)
            BloodLotusShockwaveType = projectileType;
        if ((kind & Kind.BloodBlossomNeedle) != Kind.None)
            BloodBlossomNeedleType = projectileType;
        if ((kind & Kind.ThunderCoreBolt) != Kind.None)
            ThunderCoreBoltType = projectileType;
        if ((kind & Kind.VoidFissure) != Kind.None)
            VoidFissureType = projectileType;
        if ((kind & Kind.MirageWeftThread) != Kind.None)
            MirageWeftThreadType = projectileType;
        if ((kind & Kind.NaughtExWave) != Kind.None)
            NaughtExWaveType = projectileType;
        if ((kind & Kind.NaughtClone) != Kind.None)
            NaughtCloneType = projectileType;
        if ((kind & Kind.NaughtDash) != Kind.None)
            NaughtDashType = projectileType;
        if ((kind & Kind.NaughtHeldSwing) != Kind.None)
            NaughtHeldSwingType = projectileType;
        if ((kind & Kind.SlashedDreamUltimate) != Kind.None)
            SlashedDreamUltimateType = projectileType;
    }

    internal static bool HasFlag(int projectileType, Kind flag) =>
        projectileType > 0
        && kindsByType.TryGetValue(projectileType, out Kind kind)
        && (kind & flag) == flag;

    internal static void Clear()
    {
        kindsByType.Clear();
        WeepBalance.AdvanceWorldGeneration();
        NaughtItemType = 0;
        BloodLotusShockwaveType = 0;
        BloodBlossomNeedleType = 0;
        ThunderCoreBoltType = 0;
        VoidFissureType = 0;
        MirageWeftThreadType = 0;
        NaughtExWaveType = 0;
        NaughtCloneType = 0;
        NaughtDashType = 0;
        NaughtHeldSwingType = 0;
        SlashedDreamUltimateType = 0;
    }
}
