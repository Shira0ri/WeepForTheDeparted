using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Cached textbook blend states owned by WeepForTheDeparted and disposed on <see cref="Unload"/>.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class WeepBlendStates : ModSystem
{
    private static BlendState? _premultipliedAdditive;

    /// <summary>
    /// Premultiplied additive blend (One, One) preserving destination alpha (Zero, One).
    /// Use with premultiplied RGBA inputs so alpha is never squared.
    /// </summary>
    internal static BlendState PremultipliedAdditive =>
        _premultipliedAdditive ??= new BlendState
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            ColorBlendFunction = BlendFunction.Add,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.One,
            AlphaBlendFunction = BlendFunction.Add,
        };

    public override void Unload()
    {
        BlendState? state = _premultipliedAdditive;
        _premultipliedAdditive = null;
        if (state is null || Main.dedServ)
            return;

        Main.QueueMainThreadAction(() =>
        {
            if (!state.IsDisposed)
                state.Dispose();
        });
    }
}
