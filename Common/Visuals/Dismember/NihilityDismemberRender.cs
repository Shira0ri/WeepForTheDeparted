using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

/// <summary>
/// Client pass capturing un-drawn NPC snapshots into dedicated RenderTargets
/// ahead of vanilla NPC rendering. Registered by WeepWorldRenderHub.
/// </summary>
public static partial class NihilityDismemberRender
{
    private const int CaptureBudgetPerFrame = 24;
    private const int MiniCutRecaptureInterval = 4;
    private const string ScreenBackupOwner = "WeepForTheDeparted.Dismember.ScreenBackup";
    private static readonly List<(int Slot, int CasterSlot, uint CastId)> staleKeys = new();
    private static readonly Dictionary<
        (int Slot, int CasterSlot, uint CastId),
        Color
    > captureColors = new();

    internal static bool IsCapturingSnapshot { get; private set; }

    internal static Color GetCaptureColor((int Slot, int CasterSlot, uint CastId) key) =>
        captureColors.TryGetValue(key, out Color color) ? color : Color.White;

    internal static void ResetSession()
    {
        IsCapturingSnapshot = false;
        captureColors.Clear();
        staleKeys.Clear();
        ChrysosRenderTargetPool.Release(ScreenBackupOwner);
    }

    internal static void CapturePendingActors(SpriteBatch sb, GraphicsDevice gd)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        SweepUnusedTargets();
        NihilityDismember.RenewSnapshots();
        if (!NeedsAnyCapture())
            return;

        RenderTargetBinding[] savedBindings = gd.GetRenderTargets();
        if (!TryGetCaptureTarget(savedBindings, Main.screenTarget, out RenderTarget2D? mainTarget))
            return;

        RenderTarget2D? backup = AcquireScreenBackup(gd, mainTarget);
        if (backup == null)
            return;

        Viewport savedViewport = gd.Viewport;
        Rectangle savedScissor = gd.ScissorRectangle;
        bool backedUp = false;
        try
        {
            gd.SetRenderTarget(backup);
            CopyTarget(sb, mainTarget);
            backedUp = true;
            CaptureActors(sb, gd);
        }
        finally
        {
            try
            {
                gd.SetRenderTargets(savedBindings);
                // Restore pixels after the final bind: rebinding DiscardContents again loses them.
                if (backedUp)
                    CopyTarget(sb, backup);
            }
            finally
            {
                gd.Viewport = savedViewport;
                gd.ScissorRectangle = savedScissor;
            }
        }
    }

    private static bool TryGetCaptureTarget(
        RenderTargetBinding[] bindings,
        RenderTarget2D? screenTarget,
        [NotNullWhen(true)] out RenderTarget2D? target
    )
    {
        // Only the normal color-only screen pass has a restorable content contract.
        // Backbuffer, MRT, cube/depth and alternate passes defer capture without rebinding.
        target = null;
        if (
            bindings.Length != 1
            || bindings[0].RenderTarget is not RenderTarget2D candidate
            || !ReferenceEquals(candidate, screenTarget)
            || candidate.IsDisposed
            || candidate.DepthStencilFormat != DepthFormat.None
            || candidate.MultiSampleCount != 0
        )
            return false;

        target = candidate;
        return true;
    }

    private static RenderTarget2D? AcquireScreenBackup(GraphicsDevice gd, RenderTarget2D source)
    {
        if (gd.IsDisposed || source.IsDisposed)
            return null;

        try
        {
            RenderTarget2D? backup = ChrysosRenderTargetPool
                .Request(
                    ScreenBackupOwner,
                    source.Width,
                    source.Height,
                    source.Format,
                    RenderTargetUsage.PreserveContents
                )
                .Target;
            if (
                backup is { IsDisposed: false, IsContentLost: false }
                && ReferenceEquals(backup.GraphicsDevice, gd)
                && backup.Width == source.Width
                && backup.Height == source.Height
                && backup.Format == source.Format
                && backup.DepthStencilFormat == DepthFormat.None
                && backup.MultiSampleCount == 0
            )
                return backup;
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

    private static void CopyTarget(SpriteBatch sb, Texture2D source)
    {
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.Opaque,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        try
        {
            sb.Draw(source, Vector2.Zero, Color.White);
        }
        finally
        {
            sb.End();
        }
    }

    internal static bool ShouldCaptureActor(SeveredActor actor) =>
        actor.SnapshotWidth > 0
        && (
            !actor.HasSnapshot
            || (
                actor.IsPureMiniCut
                && (
                    actor.LastCaptureAge < 0
                    || actor.Age - actor.LastCaptureAge >= MiniCutRecaptureInterval
                )
            )
        );

    private static void CaptureActors(SpriteBatch sb, GraphicsDevice gd)
    {
        int done = 0;
        for (int i = 0; i < NihilityDismember.Actors.Count; i++)
        {
            SeveredActor actor = NihilityDismember.Actors[i];
            if (!ShouldCaptureActor(actor) || (uint)actor.Slot >= Main.maxNPCs)
                continue;

            NPC npc = Main.npc[actor.Slot];
            uint npcGen = npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot)
                ? knot.SpawnGeneration
                : 0u;
            if (
                !npc.active
                || npc.type != actor.TypeId
                || !NihilityDismember.IsCaptureGenerationMatch(
                    actor.GenerationId,
                    npcGen,
                    Main.netMode == NetmodeID.MultiplayerClient
                )
            )
                continue;

            SnapshotSingleNpc(sb, gd, actor, npc);
            if (++done >= CaptureBudgetPerFrame)
                break;
        }
    }

    private static void SnapshotSingleNpc(
        SpriteBatch sb,
        GraphicsDevice gd,
        SeveredActor actor,
        NPC npc
    )
    {
        RenderTarget2D? rt = NihilityDismember.AcquireTarget(actor);
        if (rt == null)
        {
            actor.SnapshotWidth = 0;
            actor.SnapshotHeight = 0;
            return;
        }

        actor.HasSnapshot = false;
        Vector2 pivot = actor.FollowActor ? npc.Center : actor.WorldPivot;
        Vector2 camOrigin = pivot - new Vector2(rt.Width, rt.Height) * 0.5f;
        if (TryRenderNpcToTarget(sb, gd, actor, npc, rt, camOrigin))
        {
            actor.HasSnapshot = true;
            actor.LastCaptureAge = actor.Age;
            actor.FailedCaptures = 0;
            captureColors[actor.TargetKey] = npc.GetAlpha(
                Lighting.GetColor(npc.Center.ToTileCoordinates())
            );
            return;
        }

        if (++actor.FailedCaptures >= 2)
        {
            actor.SnapshotWidth = 0;
            actor.SnapshotHeight = 0;
            captureColors.Remove(actor.TargetKey);
            NihilityDismember.RemoveAndReleaseTarget(actor.TargetKey);
        }
    }

    private static bool NeedsAnyCapture()
    {
        for (int i = 0; i < NihilityDismember.Actors.Count; i++)
        {
            if (ShouldCaptureActor(NihilityDismember.Actors[i]))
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
            captureColors.Remove(staleKeys[i]);
            NihilityDismember.RemoveAndReleaseTarget(staleKeys[i]);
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
            IsCapturingSnapshot = true;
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
            IsCapturingSnapshot = false;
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
