using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Shared client-only GPU primitive renderer for OctoboltSlash.fx and OctoboltRift.fx.
/// Handles SpriteBatch snapshot/restore (or direct pass execution), sampler/blend states, and janitoring.
/// </summary>
internal static partial class OctoboltVfxRenderer
{
    private static readonly VertexPositionColorTexture[] quadScratch =
        new VertexPositionColorTexture[4];
    private static readonly ChrysosVertex2D[] seamQuadScratch = new ChrysosVertex2D[4];
    private static PassScope activeScope;
    private static bool hasActiveScope;

    internal static bool HasActiveScope => hasActiveScope;

    internal static ref PassScope ActiveScopeRef => ref activeScope;

    internal static void SetActiveScope(PassScope scope)
    {
        activeScope = scope;
        hasActiveScope = scope.IsValid;
    }

    internal static PassScope TakeActiveScope()
    {
        PassScope captured = activeScope;
        activeScope = default;
        hasActiveScope = false;
        return captured;
    }

    internal static void ResetActiveScope()
    {
        activeScope = default;
        hasActiveScope = false;
    }

    internal partial struct PassScope : IDisposable
    {
        private readonly SpriteBatch? spriteBatch;
        private readonly GraphicsDevice? device;
        private readonly ChrysosSpriteBatchSnapshot snapshot;
        private readonly bool ownsSpriteBatch;
        private readonly BlendState? origBlend;
        private readonly RasterizerState? origRaster;
        private readonly DepthStencilState? origDepth;
        private readonly SamplerState? origS0;
        private readonly SamplerState? origS1;
        private bool ended;
        public readonly Matrix ViewProjection;

        public bool IsValid { get; }
        public bool DomainRed { get; set; }

        private PassScope(
            SpriteBatch? sb,
            GraphicsDevice dev,
            ChrysosSpriteBatchSnapshot snap,
            bool ownsSb,
            BlendState? blend,
            RasterizerState? raster,
            DepthStencilState? depth,
            SamplerState? s0,
            SamplerState? s1,
            Matrix vp
        )
        {
            spriteBatch = sb;
            device = dev;
            snapshot = snap;
            ownsSpriteBatch = ownsSb;
            origBlend = blend;
            origRaster = raster;
            origDepth = depth;
            origS0 = s0;
            origS1 = s1;
            ViewProjection = vp;
            IsValid = true;
            DomainRed = false;
            ended = false;
        }

        public static PassScope Begin()
        {
            if (Main.dedServ)
                return default;

            SpriteBatch? sb = Main.spriteBatch;
            if (
                sb is not { IsDisposed: false }
                || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? dev)
                || dev.IsDisposed
                || GetRiftNoiseTexture() == null
            )
                return default;

            var snap = ChrysosSpriteBatchSnapshot.Capture(sb);
            if (snap.BeginCalled)
                sb.End();
            return BeginInternal(sb, dev, snap, ownsSb: true);
        }

        public static PassScope BeginDirect(GraphicsDevice? dev)
        {
            if (Main.dedServ || dev is not { IsDisposed: false } || GetRiftNoiseTexture() == null)
                return default;

            return BeginInternal(null, dev, default, ownsSb: false);
        }

        private static PassScope BeginInternal(
            SpriteBatch? sb,
            GraphicsDevice dev,
            ChrysosSpriteBatchSnapshot snap,
            bool ownsSb
        )
        {
            Texture2D? noise = GetRiftNoiseTexture();
            if (noise is not { IsDisposed: false } || dev.IsDisposed)
            {
                if (ownsSb && sb is { IsDisposed: false })
                    WeepSpriteBatchScope.TryRestoreSnapshot(sb, in snap);
                return default;
            }

            BlendState? b = dev.BlendState;
            RasterizerState? r = dev.RasterizerState;
            DepthStencilState? d = dev.DepthStencilState;
            SamplerState? s0 = dev.SamplerStates[0];
            SamplerState? s1 = dev.SamplerStates[1];

            try
            {
                dev.BlendState = BlendState.AlphaBlend;
                dev.RasterizerState = RasterizerState.CullNone;
                dev.DepthStencilState = DepthStencilState.None;
                dev.Textures[0] = noise;
                dev.SamplerStates[0] = SamplerState.LinearWrap;

                return new PassScope(
                    sb,
                    dev,
                    snap,
                    ownsSb,
                    b,
                    r,
                    d,
                    s0,
                    s1,
                    WeepRenderScope.BuildWorldViewProjection(dev)
                );
            }
            catch
            {
                if (!dev.IsDisposed)
                {
                    try
                    {
                        dev.BlendState = b;
                        dev.RasterizerState = r;
                        dev.DepthStencilState = d;
                        dev.SamplerStates[0] = s0;
                        dev.SamplerStates[1] = s1;
                    }
                    catch (InvalidOperationException ex)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            $"[OctoboltVfxRenderer] State rollback skipped: {ex.Message}"
                        );
                    }
                }
                if (ownsSb && sb is { IsDisposed: false })
                    WeepSpriteBatchScope.TryRestoreSnapshot(sb, in snap);
                throw;
            }
        }

        public void End()
        {
            if (!IsValid || ended)
                return;

            ended = true;
            if (device is { IsDisposed: false })
            {
                ChrysosRenderState.JanitorAfterPrimitives(device);
                device.BlendState = origBlend;
                device.RasterizerState = origRaster;
                device.DepthStencilState = origDepth;
                device.SamplerStates[0] = origS0;
                device.SamplerStates[1] = origS1;
            }
            if (ownsSpriteBatch && spriteBatch is { IsDisposed: false })
                snapshot.Restore(spriteBatch);
        }

        public void Dispose() => End();

        private static void ApplyAndDraw(GraphicsDevice dev, Effect fx)
        {
            foreach (EffectPass pass in fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                dev.DrawUserPrimitives(PrimitiveType.TriangleStrip, quadScratch, 0, 2);
            }
        }
    }
}
