using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class NihilityAfterimageTintPlayer : ModPlayer
{
    public override void TransformDrawData(ref PlayerDrawSet drawInfo) =>
        NihilityAfterimageRenderer.ApplyToDrawSet(ref drawInfo);
}
