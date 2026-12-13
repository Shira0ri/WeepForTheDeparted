using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Buffs;

/// <summary>
/// Inflicted by close-range Melee critical hits while wearing Along the Passing Shore.
/// Counts as a standard NPC debuff and scales the wearer's Melee damage by debuff count and proximity.
/// </summary>
public class MirageFizzleDebuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}
