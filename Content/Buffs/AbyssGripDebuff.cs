using System;
using ChrysosLib;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Buffs;

/// <summary>
/// Applied by Naught hits while Grip of the Abyss is equipped.
/// Counts as a debuff for Slashed Dream / Crimson Knot triggers and registers
/// capped Vulnerability per unique debuff via ChrysosCombatModifierSystem.
/// </summary>
public class AbyssGripDebuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        int capPct = (int)MathF.Round(ChrysosLibTuning.MaxVulnerabilityFraction * 100f);
        tip = Description.Format(capPct);
    }
}
