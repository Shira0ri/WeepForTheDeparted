using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Shared premultiplied-additive blend state alias forwarding to ChrysosRenderState.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class WeepBlendStates : ModSystem
{
    /// <summary>
    /// Premultiplied additive blend (One, One) preserving destination alpha (Zero, One).
    /// Use with premultiplied RGBA inputs so alpha is never squared.
    /// </summary>
    internal static BlendState PremultipliedAdditive => ChrysosRenderState.PremultipliedAdditive;
}
