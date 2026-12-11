using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Buffs;

/// <summary>
/// Applied to enemies inside Nihility Domain. Counts as a unique debuff for
/// E1, Grip of the Abyss, and Shadow Crucible, but is excluded from Slashed Dream
/// and Crimson Knot debuff-harvest generation.
/// </summary>
public class NihilityDomainDebuff : ModBuff
{
    public override string Texture => "WeepForTheDeparted/Content/Buffs/AbyssGripDebuff";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}
