using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Buffs;

public class WitheredRiverDebuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = false;
        WeepVoidAfflictions.Register(Type);
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        int bypassPct = (int)MathF.Round(WeepBalance.Active.WitheredRiverDrPeel * 100f);
        tip = Description.Format(bypassPct);
    }
}
