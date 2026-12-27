using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.UI;

namespace WeepForTheDeparted.Content.Buffs;

public class NihilityDomainDebuff : ModBuff
{
    public override string Texture => "WeepForTheDeparted/Content/Buffs/AbyssGripDebuff";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        ChrysosCombatModifierSystem.RegisterDynamicDamageReductionShredBuff(
            Type,
            static () => WeepBalance.ActiveDomainDrShredFraction(NaughtPlayer.HasEidolon4),
            static () => WeepBalance.ActiveDomainDefenseShredFraction(NaughtPlayer.HasEidolon4)
        );
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        bool hasE4 = NaughtPlayer.HasEidolon4;
        string durSec = AcheronCharmsCatalog.FormatSeconds(
            WeepBalance.ActiveDomainShredDurationTicks(hasE4)
        );
        int drPct = AcheronCharmsCatalog.ToPercent(WeepBalance.ActiveDomainDrShredFraction(hasE4));
        int defPct = AcheronCharmsCatalog.ToPercent(
            WeepBalance.ActiveDomainDefenseShredFraction(hasE4)
        );
        tip = Description.Format(durSec, drPct, defPct);
    }
}
