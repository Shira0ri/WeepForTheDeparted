using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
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
            static () => WeepBalance.Active.DomainDrShredFraction,
            static () => WeepBalance.Active.DomainDefenseShredFraction
        );
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        NaughtBalanceProfile profile = WeepBalance.Active;
        string durSec = AcheronCharmsCatalog.FormatSeconds(profile.DomainShredDurationTicks);
        int drPct = AcheronCharmsCatalog.ToPercent(profile.DomainDrShredFraction);
        int defPct = AcheronCharmsCatalog.ToPercent(profile.DomainDefenseShredFraction);
        tip = Description.Format(durSec, drPct, defPct);
    }
}
