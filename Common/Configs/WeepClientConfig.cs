using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace WeepForTheDeparted.Common.Configs;

public class WeepClientConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    public static WeepClientConfig Instance => ModContent.GetInstance<WeepClientConfig>();

    [Header("Visuals")]
    [DefaultValue(true)]
    public bool EnableRainbladeFlowerEffects { get; set; } = true;

    [DefaultValue(false)]
    public bool ShowSureHitDebug { get; set; }

    [DefaultValue(false)]
    public bool UseClassicSheathFinisher { get; set; }

    [DefaultValue(false)]
    public bool SoftenScreenBreakFlashes { get; set; }
}
