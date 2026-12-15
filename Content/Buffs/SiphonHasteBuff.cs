using ChrysosLib.UI;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Buffs;

public class SiphonHasteBuff : ModBuff
{
    public override void SetStaticDefaults() =>
        ChrysosBuffMirrorHelper.ConfigureDefaults(Type, noTimeDisplay: false);

    public override bool RightClick(int buffIndex) => false;

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare) =>
        tip = Description.Format(15);
}
