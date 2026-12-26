using System;
using ChrysosLib.Rendering;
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

    internal static void RemoveAndReleaseTarget((int Slot, int CasterSlot, uint CastId) key)
    {
        if (Targets.Remove(key))
            ChrysosRenderTargetPool.Release(TargetOwner(key));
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

    internal static RenderTarget2D? AcquireTarget(SeveredActor actor)
    {
        try
        {
            if (
                Targets.TryGetValue(actor.TargetKey, out RenderTarget2D? cached)
                && (
                    cached == null
                    || cached.IsDisposed
                    || cached.IsContentLost
                    || cached.Width != actor.SnapshotWidth
                    || cached.Height != actor.SnapshotHeight
                )
            )
                RemoveAndReleaseTarget(actor.TargetKey);

            RenderTarget2D? target = ChrysosRenderTargetPool
                .Request(
                    TargetOwner(actor.TargetKey),
                    actor.SnapshotWidth,
                    actor.SnapshotHeight,
                    SurfaceFormat.Color,
                    RenderTargetUsage.PreserveContents
                )
                .Target;
            if (target is { IsDisposed: false, IsContentLost: false })
            {
                Targets[actor.TargetKey] = target;
                return target;
            }
            return null;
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

    private static string TargetOwner((int Slot, int CasterSlot, uint CastId) key) =>
        $"WeepForTheDeparted.Dismember.{key.Slot}.{key.CasterSlot}.{key.CastId}";

    internal static void RenewSnapshots()
    {
        foreach (SeveredActor actor in Actors)
        {
            if (
                !actor.HasSnapshot
                || !Targets.TryGetValue(actor.TargetKey, out RenderTarget2D? previous)
                || previous == null
                || previous.IsDisposed
                || previous.IsContentLost
            )
            {
                actor.HasSnapshot = false;
                continue;
            }
            RenderTarget2D? current = AcquireTarget(actor);
            if (!ReferenceEquals(previous, current))
                actor.HasSnapshot = false;
        }
    }

    public static void DisposeAllSnapshots()
    {
        foreach (var key in Targets.Keys)
            ChrysosRenderTargetPool.Release(TargetOwner(key));
        Targets.Clear();
    }
}
