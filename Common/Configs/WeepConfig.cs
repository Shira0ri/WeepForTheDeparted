using System.ComponentModel;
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

    [Header("QualityOfLife")]
    [DefaultValue(false)]
    public bool FastUltimateAnimation { get; set; } = false;

    [DefaultValue(4f)]
    [Range(1f, 10f)]
    [Increment(0.5f)]
    public float UltimateAnimationSpeed { get; set; } = 4f;
}
