using ChrysosLib.UI;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Buffs;

public class SiphonHasteBuff : ModBuff
{
    public override void SetStaticDefaults() =>
        ChrysosBuffMirrorHelper.ConfigureDefaults(Type, noTimeDisplay: false);

    public override bool RightClick(int buffIndex) => false;
}
