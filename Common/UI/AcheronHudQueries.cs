using Terraria;
using Terraria.Localization;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronHudQueries
{
    internal const string HudLocalizationPrefix = "Mods.WeepForTheDeparted.AcheronHud.";

    internal static bool IsDomainActiveFor(Player? player) =>
        player != null
        && player.active
        && (uint)player.whoAmI < (uint)Main.maxPlayers
        && DomainNet.IsFullActive(player.whoAmI);

    internal static int CountActiveClones(Player? player) =>
        player != null && player.active ? NaughtClone.CountForOwner(player.whoAmI) : 0;

    internal static string FormatRedOniPrimedLine() =>
        Language.GetTextValue(
            HudLocalizationPrefix + "RedOniPrimedLine",
            WeepBalance.Active.RedOniOpenerKnots
        );

    internal static string FormatDomainStatus(Player player, NaughtPlayer mp)
    {
        if (IsDomainActiveFor(player))
            return mp.DomainHoldTimer > 0
                ? Language.GetTextValue(
                    HudLocalizationPrefix + "DomainActive",
                    mp.DomainHoldTimer / 60f
                )
                : Language.GetTextValue(HudLocalizationPrefix + "DomainClosing");

        return mp.DomainCooldown > 0
            ? Language.GetTextValue(
                HudLocalizationPrefix + "DomainCooldown",
                mp.DomainCooldown / 60f
            )
            : Language.GetTextValue(HudLocalizationPrefix + "DomainReady");
    }

    internal static string FormatDashStatus(NaughtPlayer mp)
    {
        int maxCharges = WeepBalance.Active.DashMaxCharges;
        if (mp.DashRecastWindow > 0 && mp.DashCharges > 0)
        {
            return Language.GetTextValue(
                HudLocalizationPrefix + "DashRecastCompact",
                mp.DashRecastWindow / 60f,
                mp.DashCharges,
                maxCharges
            );
        }

        if (mp.DashCooldown > 0 && mp.DashCharges <= 0)
        {
            return Language.GetTextValue(
                HudLocalizationPrefix + "DashCooldownCompact",
                mp.DashCooldown / 60f
            );
        }

        return Language.GetTextValue(
            HudLocalizationPrefix + "DashReadyCompact",
            mp.DashCharges,
            maxCharges
        );
    }

    internal static string FormatEquippedSummary(NaughtPlayer mp)
    {
        if (mp?.EquippedCharms == null)
        {
            string none = Language.GetTextValue(HudLocalizationPrefix + "SlotNone");
            return $"{none} / {none} / {none}";
        }

        string soul = FormatSlotCharm(mp, 0);
        string tide = FormatSlotCharm(mp, 1);
        string ruin = FormatSlotCharm(mp, 2);
        return $"{soul} · {tide} · {ruin}";
    }

    private static string FormatSlotCharm(NaughtPlayer mp, int slot)
    {
        if (slot < 0 || slot >= mp.EquippedCharms.Length)
            return Language.GetTextValue(HudLocalizationPrefix + "SlotNone");

        string key = mp.EquippedCharms[slot];
        if (string.IsNullOrEmpty(key))
            return Language.GetTextValue(HudLocalizationPrefix + "SlotEmpty");

        string name = AcheronCharmsCatalog.GetShortTitle(key);
        return NihilityProgression.IsCharmUnlocked(key)
            ? name
            : Language.GetTextValue(HudLocalizationPrefix + "SlotLocked", name);
    }
}
