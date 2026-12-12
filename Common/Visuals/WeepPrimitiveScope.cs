using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal ref struct WeepPrimitiveScope
{
    private readonly SpriteBatch? _sb;
    private readonly ChrysosSpriteBatchSnapshot _snapshot;
    private readonly bool _ownsSpriteBatch;
    private readonly BlendState? _origBlend;
    private readonly RasterizerState? _origRaster;
    private readonly DepthStencilState? _origDepth;
    private readonly SamplerState? _origS0;
    private readonly SamplerState? _origS1;

    public GraphicsDevice? Device { get; }
    public Matrix ViewProjection { get; }
    public bool IsValid { get; }

    private WeepPrimitiveScope(
        SpriteBatch? sb,
        GraphicsDevice gd,
        ChrysosSpriteBatchSnapshot snap,
        bool ownsSb,
        BlendState blend,
        float zRange
    )
    {
        _sb = sb;
        Device = gd;
        _snapshot = snap;
        _ownsSpriteBatch = ownsSb;
        _origBlend = gd.BlendState;
        _origRaster = gd.RasterizerState;
        _origDepth = gd.DepthStencilState;
        _origS0 = gd.SamplerStates[0];
        _origS1 = gd.SamplerStates[1];

        gd.BlendState = blend;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        ViewProjection = WeepRenderScope.BuildWorldViewProjection(gd, zRange);
        IsValid = true;
    }

    public static WeepPrimitiveScope Begin(
        SpriteBatch? sb,
        BlendState? blend = null,
        float zRange = 4000f
    )
    {
        if (Main.dedServ || sb is null)
            return default;

        GraphicsDevice? gd = Main.graphics?.GraphicsDevice;
        if (gd is null)
            return default;

        var snap = ChrysosSpriteBatchSnapshot.Capture(sb);
        if (snap.BeginCalled)
            sb.End();

        return new WeepPrimitiveScope(
            sb,
            gd,
            snap,
            ownsSb: true,
            blend ?? BlendState.AlphaBlend,
            zRange
        );
    }

    public static WeepPrimitiveScope BeginDirect(
        GraphicsDevice? gd,
        BlendState? blend = null,
        float zRange = 4000f
    )
    {
        if (Main.dedServ || gd is null)
            return default;

        return new WeepPrimitiveScope(
            null,
            gd,
            default,
            ownsSb: false,
            blend ?? BlendState.AlphaBlend,
            zRange
        );
    }

    public void Dispose()
    {
        if (!IsValid || Device is null)
            return;

        ChrysosRenderState.JanitorAfterPrimitives(Device);
        Device.BlendState = _origBlend;
        Device.RasterizerState = _origRaster;
        Device.DepthStencilState = _origDepth;
        Device.SamplerStates[0] = _origS0;
        Device.SamplerStates[1] = _origS1;

        if (_ownsSpriteBatch)
            _snapshot.Restore(_sb);
    }
}
