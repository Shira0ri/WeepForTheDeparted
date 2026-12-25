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

    private bool _active;

    public GraphicsDevice? Device { get; }
    public Matrix ViewProjection { get; }
    public bool IsValid => _active;

    private WeepPrimitiveScope(
        SpriteBatch? sb,
        GraphicsDevice gd,
        ChrysosSpriteBatchSnapshot snap,
        bool ownsSb,
        BlendState blend,
        float zRange
    )
    {
        Matrix viewProjection = WeepRenderScope.BuildWorldViewProjection(gd, zRange);

        _sb = sb;
        Device = gd;
        _snapshot = snap;
        _ownsSpriteBatch = ownsSb;
        _origBlend = gd.BlendState;
        _origRaster = gd.RasterizerState;
        _origDepth = gd.DepthStencilState;
        _origS0 = gd.SamplerStates[0];
        _origS1 = gd.SamplerStates[1];

        try
        {
            gd.BlendState = blend;
            gd.RasterizerState = RasterizerState.CullNone;
            gd.DepthStencilState = DepthStencilState.None;
        }
        catch
        {
            TryRestoreDeviceState(gd, _origBlend, _origRaster, _origDepth, _origS0, _origS1);
            throw;
        }

        ViewProjection = viewProjection;
        _active = true;
    }

    public static WeepPrimitiveScope Begin(
        SpriteBatch? sb,
        BlendState? blend = null,
        float zRange = 4000f
    )
    {
        if (Main.dedServ || sb is not { IsDisposed: false })
            return default;

        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd) || gd.IsDisposed)
            return default;

        var snap = ChrysosSpriteBatchSnapshot.Capture(sb);
        if (snap.BeginCalled)
            sb.End();

        try
        {
            return new WeepPrimitiveScope(
                sb,
                gd,
                snap,
                ownsSb: true,
                blend ?? BlendState.AlphaBlend,
                zRange
            );
        }
        catch
        {
            WeepSpriteBatchScope.TryRestoreSnapshot(sb, in snap);
            throw;
        }
    }

    public static WeepPrimitiveScope BeginDirect(
        GraphicsDevice? gd,
        BlendState? blend = null,
        float zRange = 4000f
    )
    {
        if (Main.dedServ || gd is null || gd.IsDisposed)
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
        if (!_active)
            return;

        _active = false;
        if (Device is null || Device.IsDisposed)
            return;

        ChrysosRenderState.JanitorAfterPrimitives(Device);
        Device.BlendState = _origBlend;
        Device.RasterizerState = _origRaster;
        Device.DepthStencilState = _origDepth;
        Device.SamplerStates[0] = _origS0;
        Device.SamplerStates[1] = _origS1;

        if (_ownsSpriteBatch && _sb is { IsDisposed: false })
            _snapshot.Restore(_sb);
    }

    private static void TryRestoreDeviceState(
        GraphicsDevice gd,
        BlendState? blend,
        RasterizerState? raster,
        DepthStencilState? depth,
        SamplerState? s0,
        SamplerState? s1
    )
    {
        if (gd.IsDisposed)
            return;
        try
        {
            gd.BlendState = blend;
            gd.RasterizerState = raster;
            gd.DepthStencilState = depth;
            gd.SamplerStates[0] = s0;
            gd.SamplerStates[1] = s1;
        }
        catch (InvalidOperationException ex)
        {
            // Preserve the original exception when secondary state restore fails on a lost/disposed device.
            System.Diagnostics.Debug.WriteLine(
                $"[WeepPrimitiveScope] Device state restore skipped: {ex.Message}"
            );
        }
    }
}
