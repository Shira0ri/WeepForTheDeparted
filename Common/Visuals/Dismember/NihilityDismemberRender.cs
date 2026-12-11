using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

/// <summary>
/// Client pass capturing un-drawn NPC snapshots into dedicated RenderTargets
/// ahead of vanilla NPC rendering. Registered by WeepWorldRenderHub.
/// </summary>
public static class NihilityDismemberRender
{
    private const int CaptureBudgetPerFrame = 24;
    private static readonly List<(int Slot, uint CastId)> staleKeys = new();

    internal static void OnWorldUnload()
    {
        if (!Main.dedServ)
            NihilityDismember.DisposeAllSnapshots();
    }

    internal static void OnUnload()
    {
        if (!Main.dedServ)
            NihilityDismember.DisposeAllSnapshots();
        staleKeys.Clear();
    }

    internal static void CapturePendingActors(SpriteBatch sb, GraphicsDevice gd)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        SweepUnusedTargets();
        if (!NeedsAnyCapture())
            return;

        RenderTarget2D backSwap = Main.screenTargetSwap;
        RenderTarget2D mainTarget = Main.screenTarget;
        if (backSwap == null || backSwap.IsDisposed || mainTarget == null || mainTarget.IsDisposed)
            return;

        RenderTargetBinding[] savedBindings = gd.GetRenderTargets();

        // Back up current screen buffer before switching targets
        gd.SetRenderTarget(backSwap);
        gd.Clear(Color.Transparent);
        sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
        sb.Draw(mainTarget, Vector2.Zero, Color.White);
        sb.End();

        int done = 0;
        for (int i = 0; i < NihilityDismember.Actors.Count; i++)
        {
            SeveredActor actor = NihilityDismember.Actors[i];
            if (actor.HasSnapshot || actor.SnapshotWidth <= 0)
                continue;

            NPC npc = Main.npc[actor.Slot];
            if (!npc.active || npc.type != actor.TypeId)
                continue;

            SnapshotSingleNpc(sb, gd, actor, npc);
            if (++done >= CaptureBudgetPerFrame)
                break;
        }

        // Restore screen target contents
        gd.SetRenderTarget(mainTarget);
        gd.Clear(Color.Transparent);
        sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
        sb.Draw(backSwap, Vector2.Zero, Color.White);
        sb.End();

        if (
            savedBindings != null
            && savedBindings.Length > 0
            && savedBindings[0].RenderTarget != mainTarget
        )
            gd.SetRenderTargets(savedBindings);
    }

    private static void SnapshotSingleNpc(
        SpriteBatch sb,
        GraphicsDevice gd,
        SeveredActor actor,
        NPC npc
    )
    {
        RenderTarget2D? rt = NihilityDismember.AcquireTarget(gd, actor);
        if (rt == null)
        {
            actor.SnapshotWidth = 0;
            actor.SnapshotHeight = 0;
            return;
        }

        Vector2 pivot = actor.FollowActor ? npc.Center : actor.WorldPivot;
        Vector2 camOrigin = pivot - new Vector2(rt.Width, rt.Height) * 0.5f;
        if (TryRenderNpcToTarget(sb, gd, actor, npc, rt, camOrigin))
        {
            actor.HasSnapshot = true;
            actor.FailedCaptures = 0;
            return;
        }

        if (++actor.FailedCaptures >= 2)
        {
            actor.SnapshotWidth = 0;
            actor.SnapshotHeight = 0;
            if (NihilityDismember.Targets.Remove(actor.TargetKey, out RenderTarget2D? broken))
                broken.Dispose();
        }
    }

    private static bool NeedsAnyCapture()
    {
        for (int i = 0; i < NihilityDismember.Actors.Count; i++)
        {
            SeveredActor actor = NihilityDismember.Actors[i];
            if (!actor.HasSnapshot && actor.SnapshotWidth > 0)
                return true;
        }
        return false;
    }

    private static void SweepUnusedTargets()
    {
        if (NihilityDismember.Targets.Count == 0)
            return;

        staleKeys.Clear();
        foreach (var key in NihilityDismember.Targets.Keys)
        {
            bool found = false;
            for (int i = 0; i < NihilityDismember.Actors.Count; i++)
            {
                if (NihilityDismember.Actors[i].TargetKey == key)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                staleKeys.Add(key);
        }

        for (int i = 0; i < staleKeys.Count; i++)
        {
            if (NihilityDismember.Targets.Remove(staleKeys[i], out RenderTarget2D? rt))
                rt.Dispose();
        }
        staleKeys.Clear();
    }

    private static bool TryRenderNpcToTarget(
        SpriteBatch sb,
        GraphicsDevice gd,
        SeveredActor actor,
        NPC npc,
        RenderTarget2D rt,
        Vector2 camOrigin
    )
    {
        Vector2 savedScreenPos = Main.screenPosition;
        bool started = false;
        bool drew = false;
        bool ended = false;
        try
        {
            gd.SetRenderTarget(rt);
            gd.Clear(Color.Transparent);
            Main.screenPosition = camOrigin;
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
            started = true;
            Main.instance.DrawNPCDirect(sb, npc, actor.BehindTiles, camOrigin);
            drew = true;
        }
        catch (Exception ex)
            when (ex is InvalidOperationException or ObjectDisposedException or ArgumentException)
        {
            drew = false;
        }
        finally
        {
            Main.screenPosition = savedScreenPos;
            if (started)
            {
                try
                {
                    sb.End();
                    ended = true;
                }
                catch (Exception ex)
                    when (ex is InvalidOperationException or ObjectDisposedException)
                {
                    ended = false;
                }
            }
        }

        return drew && ended;
    }
}
