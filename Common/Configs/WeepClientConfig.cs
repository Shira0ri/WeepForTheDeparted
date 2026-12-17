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
    public bool ShowSureHitSector { get; set; } = true;

    [DefaultValue(1f)]
    [Range(0.2f, 1.5f)]
    [Increment(0.05f)]
    public float SureHitSectorIntensity { get; set; } = 1f;
}
