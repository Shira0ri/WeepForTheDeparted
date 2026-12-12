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
    private readonly bool _active;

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

        sb.Begin(
            sortMode,
            blend ?? snap.BlendState ?? BlendState.AlphaBlend,
            sampler ?? SamplerState.LinearClamp,
            DepthStencilState.None,
            rasterizer ?? RasterizerState.CullNone,
            effect,
            transform ?? (snap.BeginCalled ? snap.TransformMatrix : Matrix.Identity)
        );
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
        if (Main.dedServ || sb is null)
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
        if (!_active || _sb is null)
            return;

        _sb.End();
        _snapshot.Restore(_sb);
    }
}
