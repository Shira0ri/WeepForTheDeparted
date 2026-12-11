using System;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public partial class NihilityDismember
{
    internal static void ReleaseTarget(RenderTarget2D rt)
    {
        if (rt != null && !rt.IsDisposed)
            rt.Dispose();
    }

    private static void DiscardActor(SeveredActor actor)
    {
        if (Targets.Remove(actor.TargetKey, out RenderTarget2D? rt))
            rt.Dispose();
        Actors.Remove(actor);
    }

    private static void DiscardActorAt(int index)
    {
        SeveredActor actor = Actors[index];
        if (Targets.Remove(actor.TargetKey, out RenderTarget2D? rt))
            rt.Dispose();
        Actors.RemoveAt(index);
    }

    internal static RenderTarget2D? AcquireTarget(GraphicsDevice gd, SeveredActor actor)
    {
        if (
            Targets.TryGetValue(actor.TargetKey, out RenderTarget2D? cached)
            && cached != null
            && !cached.IsDisposed
        )
        {
            if (cached.Width == actor.SnapshotWidth && cached.Height == actor.SnapshotHeight)
                return cached;

            ReleaseTarget(cached);
            Targets.Remove(actor.TargetKey);
        }

        try
        {
            RenderTarget2D fresh = new(
                gd,
                actor.SnapshotWidth,
                actor.SnapshotHeight,
                false,
                SurfaceFormat.Color,
                DepthFormat.None,
                0,
                RenderTargetUsage.PreserveContents
            );
            Targets[actor.TargetKey] = fresh;
            return fresh;
        }
        catch (Exception ex)
            when (ex
                    is InvalidOperationException
                        or ObjectDisposedException
                        or ArgumentException
                        or OutOfMemoryException
            )
        {
            return null;
        }
    }

    public static void DisposeAllSnapshots()
    {
        foreach (RenderTarget2D rt in Targets.Values)
            ReleaseTarget(rt);
        Targets.Clear();
    }
}
