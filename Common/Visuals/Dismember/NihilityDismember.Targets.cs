using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public partial class NihilityDismember
{
    internal static bool TriggerRailBand(
        NPC npc,
        Vector2 originWorld,
        Vector2 aimDir,
        bool inDomain,
        int durationTicks = NihilityDismemberTuning.RailBandDurationTicks,
        int age = 0,
        uint generationOverride = 0
    )
    {
        if (
            Main.dedServ
            || npc is not { active: true }
            || !NihilityRailBand.TryNormalizeAim(aimDir, out Vector2 normAim)
            || !NihilityRailBand.IsValidRequest(originWorld, durationTicks, age)
        )
            return false;

        uint generation = generationOverride;
        if (generation == 0 && WeepVisualHost.TryGetNpcGeneration(npc, out uint npcGen))
            generation = npcGen;

        int remaining = durationTicks - age;
        SeveredActor? existing = GetEntry(npc.whoAmI);
        SeveredActor actor;
        if (
            existing != null
            && existing.TypeId == npc.type
            && IsGenerationMatch(existing.GenerationId, generation)
        )
        {
            if (generation != 0 && existing.GenerationId == 0)
                existing.GenerationId = generation;
            if (existing.Planes.Count == 0 || existing.HasAnyTimedPlane)
                existing.MaxAge = Math.Max(existing.MaxAge, existing.Age + remaining);
            if (existing.FollowActor)
                existing.WorldPivot = npc.Center;
            actor = existing;
        }
        else
        {
            actor = FindOrAllocateOverlayActor(npc, remaining, generation);
        }

        actor.RailBand = NihilityRailBand.CreateEffect(
            originWorld - actor.WorldPivot,
            normAim,
            age,
            durationTicks,
            inDomain
        );
        return true;
    }

    internal static SeveredActor FindOrAllocateOverlayActor(
        NPC npc,
        int durationTicks,
        uint generation
    )
    {
        SeveredActor? actor = FindActor(npc.whoAmI, caster: MiniCutCasterSlot, cast: 0);
        if (actor == null || actor.TypeId != npc.type || actor.GenerationId != generation)
        {
            if (actor != null)
                DiscardActor(actor);

            actor = AllocateActor(
                npc,
                durationTicks,
                cast: 0,
                caster: MiniCutCasterSlot,
                generation: generation,
                age: 0,
                trackLive: true
            );
            Actors.Add(actor);
            return actor;
        }

        actor.MaxAge = Math.Max(actor.MaxAge, actor.Age + durationTicks);
        actor.FollowActor = true;
        actor.WorldPivot = npc.Center;
        return actor;
    }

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
            ChrysosRenderTargets.Release(TargetOwner(key));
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

            RenderTarget2D? target = ChrysosRenderTargets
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
            ChrysosRenderTargets.Release(TargetOwner(key));
        Targets.Clear();
    }
}
