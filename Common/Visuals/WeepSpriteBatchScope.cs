using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal ref struct WeepSpriteBatchScope
{
    private readonly SpriteBatch? _sb;
    private readonly ChrysosSpriteBatchSnapshot _snapshot;
    private bool _active;

    public bool IsValid => _active;

    private WeepSpriteBatchScope(
        SpriteBatch sb,
        ChrysosSpriteBatchSnapshot snap,
        SpriteSortMode sortMode,
        BlendState? blend,
        SamplerState? sampler,
        Effect? effect,
        Matrix? transform,
        RasterizerState? rasterizer
    )
    {
        _sb = sb;
        _snapshot = snap;
        if (snap.BeginCalled)
            sb.End();

        try
        {
            sb.Begin(
                sortMode,
                blend ?? snap.BlendState ?? BlendState.AlphaBlend,
                sampler ?? SamplerState.LinearClamp,
                DepthStencilState.None,
                rasterizer ?? RasterizerState.CullNone,
                effect,
                transform ?? (snap.BeginCalled ? snap.TransformMatrix : Matrix.Identity)
            );
        }
        catch
        {
            TryRestoreSnapshot(sb, in snap);
            throw;
        }
        _active = true;
    }

    public static WeepSpriteBatchScope Begin(
        SpriteBatch? sb,
        SpriteSortMode sortMode = SpriteSortMode.Deferred,
        BlendState? blend = null,
        SamplerState? sampler = null,
        Effect? effect = null,
        Matrix? transform = null,
        RasterizerState? rasterizer = null
    )
    {
        if (Main.dedServ || sb is not { IsDisposed: false })
            return default;

        var snap = ChrysosSpriteBatchSnapshot.Capture(sb);
        return new WeepSpriteBatchScope(
            sb,
            snap,
            sortMode,
            blend,
            sampler,
            effect,
            transform,
            rasterizer
        );
    }

    public void Dispose()
    {
        if (!_active)
            return;

        _active = false;
        if (_sb is not { IsDisposed: false })
            return;

        _sb.End();
        _snapshot.Restore(_sb);
    }

    internal static void TryRestoreSnapshot(SpriteBatch sb, in ChrysosSpriteBatchSnapshot snap)
    {
        if (!snap.BeginCalled || sb.IsDisposed)
            return;
        try
        {
            snap.Restore(sb);
        }
        catch (InvalidOperationException ex)
        {
            // Preserve the original Begin exception when secondary restore fails on a lost/disposed batch.
            System.Diagnostics.Debug.WriteLine(
                $"[WeepSpriteBatchScope] Snapshot restore skipped: {ex.Message}"
            );
        }
    }
}
