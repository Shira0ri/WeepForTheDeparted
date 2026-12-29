using System.Collections.Generic;

namespace WeepForTheDeparted.Common;

internal static class WeepProjectileKinds
{
    private static readonly Dictionary<int, WeepBalance.ProjectileKind> kindsByType = new();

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
        HasFlag(projectileType, WeepBalance.ProjectileKind.MirageWeftThread);

    internal static bool IsNaughtExWave(int projectileType) =>
        HasFlag(projectileType, WeepBalance.ProjectileKind.NaughtExWave);

    internal static void Register(int projectileType, WeepBalance.ProjectileKind kind)
    {
        if (projectileType <= 0 || kind == WeepBalance.ProjectileKind.None)
            return;

        kindsByType[projectileType] = kind;
        if (
            (kind & WeepBalance.ProjectileKind.BloodLotusShockwave)
            != WeepBalance.ProjectileKind.None
        )
            BloodLotusShockwaveType = projectileType;
        if (
            (kind & WeepBalance.ProjectileKind.BloodBlossomNeedle)
            != WeepBalance.ProjectileKind.None
        )
            BloodBlossomNeedleType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.ThunderCoreBolt) != WeepBalance.ProjectileKind.None)
            ThunderCoreBoltType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.VoidFissure) != WeepBalance.ProjectileKind.None)
            VoidFissureType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.MirageWeftThread) != WeepBalance.ProjectileKind.None)
            MirageWeftThreadType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.NaughtExWave) != WeepBalance.ProjectileKind.None)
            NaughtExWaveType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.NaughtClone) != WeepBalance.ProjectileKind.None)
            NaughtCloneType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.NaughtDash) != WeepBalance.ProjectileKind.None)
            NaughtDashType = projectileType;
        if ((kind & WeepBalance.ProjectileKind.NaughtHeldSwing) != WeepBalance.ProjectileKind.None)
            NaughtHeldSwingType = projectileType;
        if (
            (kind & WeepBalance.ProjectileKind.SlashedDreamUltimate)
            != WeepBalance.ProjectileKind.None
        )
            SlashedDreamUltimateType = projectileType;
    }

    internal static bool HasFlag(int projectileType, WeepBalance.ProjectileKind flag) =>
        projectileType > 0
        && kindsByType.TryGetValue(projectileType, out WeepBalance.ProjectileKind kind)
        && (kind & flag) == flag;

    internal static void Clear()
    {
        kindsByType.Clear();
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
