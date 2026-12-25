using System.ComponentModel;
using ChrysosLib;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace WeepForTheDeparted.Common.Configs;

public class WeepConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ServerSide;

    public static WeepConfig Instance => ModContent.GetInstance<WeepConfig>();

    [Header("GameplayBalance")]
    /// <summary>
    /// Governs the unified Vanilla/Calamity Balance Profile (weapon scaling, basekit combat,
    /// all 18 Nihility Charms, and Eidolons E1-EX). Auto detects Calamity Mod.
    /// </summary>
    [DefaultValue(WeepBalanceMode.Auto)]
    public WeepBalanceMode BalanceMode { get; set; } = WeepBalanceMode.Auto;

    [DefaultValue(false)]
    public bool UnlockAllInscriptions { get; set; } = false;

    public override bool AcceptClientChanges(
        ModConfig pendingConfig,
        int whoAmI,
        ref NetworkText message
    ) =>
        ChrysosConfigAuth.AcceptHostOnlyChanges(
            whoAmI,
            "Mods.WeepForTheDeparted.Configs.WeepConfig.HostOnlyReject",
            ref message
        );
}
