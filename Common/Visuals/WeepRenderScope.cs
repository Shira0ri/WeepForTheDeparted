using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class WeepRenderScope
{
    private static readonly VertexPositionColorTexture[] QuadScratch =
        new VertexPositionColorTexture[4];

    public static Matrix BuildWorldViewProjection(GraphicsDevice gd, float zRange = 4000f) =>
        Matrix.CreateTranslation(-Main.screenPosition.X, -Main.screenPosition.Y, 0f)
        * ChrysosRenderState.BuildWorldProjection(gd, zRange);

    public static void DrawQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 topLeft,
        Vector2 topRight,
        Vector2 bottomLeft,
        Vector2 bottomRight,
        Color? color = null
    )
    {
        Color c = color ?? Color.White;
        QuadScratch[0] = new VertexPositionColorTexture(
            new Vector3(topLeft, 0f),
            c,
            new Vector2(0f, 0f)
        );
        QuadScratch[1] = new VertexPositionColorTexture(
            new Vector3(topRight, 0f),
            c,
            new Vector2(1f, 0f)
        );
        QuadScratch[2] = new VertexPositionColorTexture(
            new Vector3(bottomLeft, 0f),
            c,
            new Vector2(0f, 1f)
        );
        QuadScratch[3] = new VertexPositionColorTexture(
            new Vector3(bottomRight, 0f),
            c,
            new Vector2(1f, 1f)
        );

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, QuadScratch, 0, 2);
        }
    }

    public static void DrawCenteredQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 center,
        float halfWidth,
        float halfHeight,
        float rotation = 0f,
        Color? color = null
    )
    {
        if (rotation == 0f)
        {
            DrawQuad(
                gd,
                fx,
                new Vector2(center.X - halfWidth, center.Y - halfHeight),
                new Vector2(center.X + halfWidth, center.Y - halfHeight),
                new Vector2(center.X - halfWidth, center.Y + halfHeight),
                new Vector2(center.X + halfWidth, center.Y + halfHeight),
                color
            );
            return;
        }

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        Vector2 right = new Vector2(cosR, sinR) * halfWidth;
        Vector2 down = new Vector2(-sinR, cosR) * halfHeight;
        DrawAxesQuad(gd, fx, center, right, down, color);
    }

    public static void DrawAxesQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 center,
        Vector2 halfAxisX,
        Vector2 halfAxisY,
        Color? color = null
    )
    {
        DrawQuad(
            gd,
            fx,
            center - halfAxisX - halfAxisY,
            center + halfAxisX - halfAxisY,
            center - halfAxisX + halfAxisY,
            center + halfAxisX + halfAxisY,
            color
        );
    }

    public static void DrawSpanQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 start,
        Vector2 end,
        Vector2 halfNormal,
        Color? color = null
    )
    {
        DrawQuad(
            gd,
            fx,
            start - halfNormal,
            end - halfNormal,
            start + halfNormal,
            end + halfNormal,
            color
        );
    }
}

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
