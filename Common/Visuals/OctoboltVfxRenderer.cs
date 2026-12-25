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

    internal partial struct PassScope
    {
        private readonly SpriteBatch? spriteBatch;
        private readonly GraphicsDevice? device;
        private readonly ChrysosSpriteBatchSnapshot snapshot;
        private readonly bool ownsSpriteBatch;
        private readonly BlendState? origBlend;
        private readonly RasterizerState? origRaster;
        private readonly DepthStencilState? origDepth;
        private readonly SamplerState? origS0;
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
            ViewProjection = vp;
            IsValid = true;
            DomainRed = false;
        }

        public static PassScope Begin()
        {
            if (Main.dedServ)
                return default;

            SpriteBatch? sb = Main.spriteBatch;
            if (
                sb == null
                || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? dev)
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
            if (Main.dedServ || dev == null || GetRiftNoiseTexture() == null)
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
            BlendState? b = dev.BlendState;
            RasterizerState? r = dev.RasterizerState;
            DepthStencilState? d = dev.DepthStencilState;
            SamplerState? s0 = dev.SamplerStates[0];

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
                WeepRenderScope.BuildWorldViewProjection(dev)
            );
        }

        public void End()
        {
            if (!IsValid || device == null)
                return;

            ChrysosRenderState.JanitorAfterPrimitives(device);
            device.BlendState = origBlend;
            device.RasterizerState = origRaster;
            device.DepthStencilState = origDepth;
            device.SamplerStates[0] = origS0;
            if (ownsSpriteBatch)
                snapshot.Restore(spriteBatch);
        }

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
