using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace WeepForTheDeparted.Common.Configs;

public class WeepClientConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    public static WeepClientConfig Instance => ModContent.GetInstance<WeepClientConfig>();

    [DefaultValue(false)]
    public bool ShowSureHitDebug { get; set; }
}
