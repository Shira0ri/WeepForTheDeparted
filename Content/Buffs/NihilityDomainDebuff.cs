using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Content.Buffs;

public class NihilityDomainDebuff : ModBuff
{
    public override string Texture => "WeepForTheDeparted/Content/Buffs/AbyssGripDebuff";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        WeepVoidAfflictions.Register(Type);
        ChrysosCombatModifiers.RegisterDynamicDamageReductionShredBuff(
            Type,
            static () =>
                WeepBalance.ActiveDomainDrShredFraction(NihilityProgression.IsEidolonUnlocked(3)),
            static () =>
                WeepBalance.ActiveDomainDefenseShredFraction(
                    NihilityProgression.IsEidolonUnlocked(3)
                )
        );
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        bool hasE4 = NihilityProgression.IsEidolonUnlocked(3);
        string durSec = WeepTextFormatting.FormatSeconds(
            WeepBalance.ActiveDomainShredDurationTicks(hasE4)
        );
        int drPct = WeepTextFormatting.ToPercent(WeepBalance.ActiveDomainDrShredFraction(hasE4));
        int defPct = WeepTextFormatting.ToPercent(
            WeepBalance.ActiveDomainDefenseShredFraction(hasE4)
        );
        tip = Description.Format(durSec, drPct, defPct);
    }
}
