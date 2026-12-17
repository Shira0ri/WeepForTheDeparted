using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Shaders;

[Autoload(Side = ModSide.Client)]
public sealed class ShaderLoader : ModSystem
{
    private enum Slot
    {
        BlackHoleSky,
        NihilityDomain,
        WaterReflection,
        Dismember,
        FlowerBloom,
        SheathFlash,
        CrimsonKnot,
        BloodLotus,
        BloodBlossomNeedle,
        VoidHorizon,
        SyncCrossSlash,
        ThunderCore,
        WitheredRiver,
        UltQuad,
        NaughtSlashArc,
        OctoboltSlash,
        OctoboltRift,
        UltGauge,
        SureHitSector,
        Count,
    }

    private static readonly Asset<Effect>?[] slots = new Asset<Effect>?[(int)Slot.Count];
    private static readonly bool[] attempted = new bool[(int)Slot.Count];

    private static Asset<Effect>? GetAsset(Slot slot, string relativePath)
    {
        if (Main.dedServ)
            return null;

        int index = (int)slot;
        if (!attempted[index])
        {
            attempted[index] = true;
            try
            {
                slots[index] = ChrysosShaderLoader.LoadShader(
                    ModContent.GetInstance<WeepForTheDepartedMod>(),
                    relativePath
                );
            }
            catch (Exception ex)
                when (ex
                        is AssetLoadException
                            or InvalidOperationException
                            or ObjectDisposedException
                )
            {
                ModContent
                    .GetInstance<WeepForTheDepartedMod>()
                    ?.Logger.Warn("Failed to load shader.", ex);
            }
        }

        return slots[index];
    }

    private static Effect? Get(Slot slot, string relativePath) =>
        GetAsset(slot, relativePath)?.Value;

    public override void Unload()
    {
        Array.Clear(slots);
        Array.Clear(attempted);
    }

    public static Asset<Effect>? NihilityDomainShaderAsset =>
        GetAsset(Slot.NihilityDomain, "Content/Shaders/NihilityDomain");

    public static Effect? WaterReflectionShader =>
        Get(Slot.WaterReflection, "Content/Shaders/NaughtWaterReflection");

    public static Effect? BlackHoleSkyShader =>
        Get(Slot.BlackHoleSky, "Content/Shaders/BlackHoleSky");
    public static Effect? NihilityDomainShader =>
        Get(Slot.NihilityDomain, "Content/Shaders/NihilityDomain");
    public static Effect? DismemberShader =>
        Get(Slot.Dismember, "Content/Shaders/NihilityDismember");
    public static Effect? FlowerBloomShader => Get(Slot.FlowerBloom, "Content/Shaders/FlowerBloom");
    public static Effect? SheathFlashShader => Get(Slot.SheathFlash, "Content/Shaders/SheathFlash");
    public static Effect? CrimsonKnotShader => Get(Slot.CrimsonKnot, "Content/Shaders/CrimsonKnot");
    public static Effect? BloodLotusShader =>
        Get(Slot.BloodLotus, "Content/Shaders/BloodLotusShockwave");
    public static Effect? BloodBlossomNeedleShader =>
        Get(Slot.BloodBlossomNeedle, "Content/Shaders/BloodBlossomNeedle");
    public static Effect? VoidHorizonShader =>
        Get(Slot.VoidHorizon, "Content/Shaders/VoidHorizonPortal");
    public static Effect? SyncCrossSlashShader =>
        Get(Slot.SyncCrossSlash, "Content/Shaders/SyncCrossSlash");
    public static Effect? ThunderCoreShader =>
        Get(Slot.ThunderCore, "Content/Shaders/ThunderCoreLightning");
    public static Effect? WitheredRiverShader =>
        Get(Slot.WitheredRiver, "Content/Shaders/WitheredRiver");
    public static Effect? UltQuadShader => Get(Slot.UltQuad, "Content/Shaders/UltQuad");
    public static Effect? NaughtSlashArcShader =>
        Get(Slot.NaughtSlashArc, "Content/Shaders/NaughtSlashArc");
    public static Effect? OctoboltSlashShader =>
        Get(Slot.OctoboltSlash, "Content/Shaders/OctoboltSlash");
    public static Effect? OctoboltRiftShader =>
        Get(Slot.OctoboltRift, "Content/Shaders/OctoboltRift");
    public static Effect? UltGaugeShader => Get(Slot.UltGauge, "Content/Shaders/UltGauge");
    public static Asset<Effect>? SureHitSectorShaderAsset =>
        GetAsset(Slot.SureHitSector, "Content/Shaders/SureHitSector");
}
