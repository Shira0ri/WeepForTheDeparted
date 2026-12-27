using System.Collections.Generic;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Pure leaf per-frame bucket storage populated by WeepWorldRenderHub and read by
/// client renderers without back-edges to the hub or concrete projectile types.
/// </summary>
internal static class WeepVisualFrameBuckets
{
    private const int MaxPendingRainDrops = 32;

    private static readonly List<IRiftRenderable> ActiveRiftsScratch = new(8);
    private static readonly List<ICycleSlashRenderable> ActiveCycleSlashesScratch = new(8);
    private static readonly List<INaughtSwingRenderable> ActiveSwingsScratch = new(8);
    private static readonly List<INaughtMirrorRenderable> ActiveMirrorsScratch = new(16);
    private static readonly List<Ult3DScene> ActiveUltScenesScratch = new(4);
    private static readonly List<Vector2> PendingRainDropsScratch = new(MaxPendingRainDrops);

    internal static IReadOnlyList<IRiftRenderable> ActiveRifts => ActiveRiftsScratch;
    internal static IReadOnlyList<ICycleSlashRenderable> ActiveCycleSlashes =>
        ActiveCycleSlashesScratch;
    internal static IReadOnlyList<INaughtSwingRenderable> ActiveSwings => ActiveSwingsScratch;
    internal static IReadOnlyList<INaughtMirrorRenderable> ActiveMirrors => ActiveMirrorsScratch;
    internal static IReadOnlyList<Ult3DScene> ActiveUltScenes => ActiveUltScenesScratch;
    internal static IReadOnlyList<Vector2> PendingRainDrops => PendingRainDropsScratch;

    internal static bool HasActiveUltimate { get; private set; }

    internal static void AddRift(IRiftRenderable rift) => ActiveRiftsScratch.Add(rift);

    internal static void AddCycleSlash(ICycleSlashRenderable slash) =>
        ActiveCycleSlashesScratch.Add(slash);

    internal static void AddSwing(INaughtSwingRenderable swing) => ActiveSwingsScratch.Add(swing);

    internal static void AddMirror(INaughtMirrorRenderable mirror) =>
        ActiveMirrorsScratch.Add(mirror);

    internal static void AddUltScene(Ult3DScene scene)
    {
        ActiveUltScenesScratch.Add(scene);
        if (scene.IsActive)
            HasActiveUltimate = true;
    }

    internal static void EnqueueRainDrop(Vector2 worldPosition)
    {
        if (PendingRainDropsScratch.Count < MaxPendingRainDrops)
            PendingRainDropsScratch.Add(worldPosition);
    }

    internal static void ClearPendingRainDrops() => PendingRainDropsScratch.Clear();

    internal static void Clear()
    {
        ActiveRiftsScratch.Clear();
        ActiveCycleSlashesScratch.Clear();
        ActiveSwingsScratch.Clear();
        ActiveMirrorsScratch.Clear();
        ActiveUltScenesScratch.Clear();
        HasActiveUltimate = false;
    }

    internal static void ClearAll()
    {
        Clear();
        PendingRainDropsScratch.Clear();
    }
}
