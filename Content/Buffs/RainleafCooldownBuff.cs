using ChrysosLib.UI;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Buffs;

public class RainleafCooldownBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        ChrysosBuffMirrorHelper.ConfigureDefaults(Type, noTimeDisplay: false);
        Main.debuff[Type] = true;
    }

    public override bool RightClick(int buffIndex) => false;
}
