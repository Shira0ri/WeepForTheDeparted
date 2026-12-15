using System;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public partial class NihilityDismember
{
    internal static void ReleaseTarget(RenderTarget2D? rt)
    {
        if (Main.dedServ || rt is null || rt.IsDisposed)
            return;

        // ModSystem lifecycle hooks (OnWorldUnload/ClearWorld/Unload) can run off the main thread.
        Main.QueueMainThreadAction(() =>
        {
            if (!rt.IsDisposed)
                rt.Dispose();
        });
    }

    internal static void RemoveAndReleaseTarget((int Slot, uint CastId) key)
    {
        if (Targets.TryGetValue(key, out RenderTarget2D? rt))
        {
            Targets.Remove(key);
            ReleaseTarget(rt);
        }
    }

    private static void DiscardActor(SeveredActor actor)
    {
        RemoveAndReleaseTarget(actor.TargetKey);
        Actors.Remove(actor);
    }

    private static void DiscardActorAt(int index)
    {
        SeveredActor actor = Actors[index];
        RemoveAndReleaseTarget(actor.TargetKey);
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
        if (Targets.Count == 0)
            return;

        var snapshot = new RenderTarget2D[Targets.Count];
        Targets.Values.CopyTo(snapshot, 0);
        Targets.Clear();

        if (Main.dedServ)
            return;

        Main.QueueMainThreadAction(() =>
        {
            for (int i = 0; i < snapshot.Length; i++)
            {
                RenderTarget2D rt = snapshot[i];
                if (rt is { IsDisposed: false })
                    rt.Dispose();
            }
        });
    }
}
