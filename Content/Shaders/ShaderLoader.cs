using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;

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
        RainbladePetal,
        SheathFlash,
        CrimsonKnot,
        BloodLotus,
        BloodBlossomNeedle,
        VoidHorizon,
        SyncCrossSlash,
        ThunderCore,
        WitheredRiver,
        WeepEntityChain,
        UltQuad,
        NaughtSlashArc,
        OctoboltSlash,
        OctoboltRift,
        UltGauge,
        ScreenBreakFinisher,
        DomainWaterWake,
        Count,
    }

    private static readonly Asset<Effect>?[] slots = new Asset<Effect>?[(int)Slot.Count];
    private static readonly bool[] attempted = new bool[(int)Slot.Count];
    private static Effect? cachedPetalEffect;
    private static EffectParameter? petalPlasma;
    private static EffectParameter? petalDissolve;
    private static EffectParameter? petalTime;
    private static EffectParameter? petalGlowPass;
    private static Effect? cachedKnotEffect;
    private static EffectParameter? knotTime;
    private static EffectParameter? knotGlow;
    private static EffectParameter? knotFlash;
    private static EffectParameter? knotAmbient;
    private static EffectParameter? knotGlowColor;
    private static EffectParameter? knotCoreHaze;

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
        ResetCrimsonKnotBindings();
        ResetPetalBindings();
    }

    private static void ResetPetalBindings()
    {
        cachedPetalEffect = null;
        petalPlasma = null;
        petalDissolve = null;
        petalTime = null;
        petalGlowPass = null;
    }

    private static void ResetCrimsonKnotBindings()
    {
        cachedKnotEffect = null;
        knotTime = null;
        knotGlow = null;
        knotFlash = null;
        knotAmbient = null;
        knotGlowColor = null;
        knotCoreHaze = null;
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
    public static Effect? RainbladePetalShader =>
        Get(Slot.RainbladePetal, "Content/Shaders/RainbladePetal");

    internal static void ConfigureRainbladePetal(
        Effect effect,
        float plasma,
        float dissolve,
        float time,
        bool glowPass
    )
    {
        if (!ReferenceEquals(cachedPetalEffect, effect))
        {
            cachedPetalEffect = effect;
            petalPlasma = effect.Parameters["uPlasma"];
            petalDissolve = effect.Parameters["uDissolve"];
            petalTime = effect.Parameters["uTime"];
            petalGlowPass = effect.Parameters["uGlowPass"];
        }
        petalPlasma?.SetValue(plasma);
        petalDissolve?.SetValue(dissolve);
        petalTime?.SetValue(time);
        petalGlowPass?.SetValue(glowPass ? 1f : 0f);
    }

    public static Effect? SheathFlashShader => Get(Slot.SheathFlash, "Content/Shaders/SheathFlash");
    public static Effect? CrimsonKnotShader => Get(Slot.CrimsonKnot, "Content/Shaders/CrimsonKnot");

    internal static void ConfigureCrimsonKnotShader(
        Effect effect,
        float pulse,
        float flash,
        KnotVisualMode mode
    )
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (!ReferenceEquals(cachedKnotEffect, effect))
        {
            cachedKnotEffect = effect;
            knotTime = effect.Parameters["uTime"];
            knotGlow = effect.Parameters["uGlow"];
            knotFlash = effect.Parameters["uFlash"];
            knotAmbient = effect.Parameters["uAmbientGlow"];
            knotGlowColor = effect.Parameters["uGlowColor"];
            knotCoreHaze = effect.Parameters["uCoreHaze"];
        }

        knotTime?.SetValue(Main.GlobalTimeWrappedHourly);
        knotGlow?.SetValue(pulse * CrimsonKnotVisualTuning.PulseGlow);
        knotFlash?.SetValue(flash * CrimsonKnotVisualTuning.FlashGlow);
        knotAmbient?.SetValue(CrimsonKnotVisualTuning.AmbientGlow);
        knotGlowColor?.SetValue(KnotVisualPolicy.GlowColor(mode).ToVector3());
        knotCoreHaze?.SetValue(CrimsonKnotVisualTuning.CoreHazeIntensity);
    }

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
    public static Effect? EntityChainShader =>
        Get(Slot.WeepEntityChain, "Content/Shaders/WeepEntityChain");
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
    public static Effect? DomainWaterWakeShader =>
        Get(Slot.DomainWaterWake, "Content/Shaders/DomainWaterWake");
    public static Effect? ScreenBreakFinisherShader =>
        Get(Slot.ScreenBreakFinisher, "Content/Shaders/ScreenBreakFinisher");
}
