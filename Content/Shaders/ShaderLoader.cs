using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;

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
        ModPanel,
        PassingShoreAnomaly,
        Count,
    }

    private static readonly Asset<Effect>?[] slots = new Asset<Effect>?[(int)Slot.Count];
    private static readonly bool[] attempted = new bool[(int)Slot.Count];
    private static Mod? ownerMod;
    private static Effect? cachedPetalEffect;
    private static EffectParameter? petalPlasma;
    private static EffectParameter? petalErodeFront;
    private static EffectParameter? petalBurnFade;
    private static EffectParameter? petalTime;
    private static EffectParameter? petalGlowPass;
    private static EffectParameter? petalOffset;
    private static EffectParameter? petalSeed;
    private static Effect? cachedKnotEffect;
    private static EffectParameter? knotTime;
    private static EffectParameter? knotGlow;
    private static EffectParameter? knotFlash;
    private static EffectParameter? knotAmbient;
    private static EffectParameter? knotGlowColor;
    private static EffectParameter? knotCoreHaze;
    private static Effect? cachedModPanelEffect;
    private static EffectParameter? modPanelTime;
    private static EffectParameter? modPanelHover;
    private static EffectParameter? modPanelEnabled;
    private static EffectParameter? modPanelReducedFlash;
    private static EffectParameter? modPanelMode;
    private static EffectParameter? modPanelResolution;
    private static EffectParameter? modPanelVoidColor;
    private static EffectParameter? modPanelCrimsonColor;
    private static EffectParameter? modPanelVioletColor;
    private static EffectParameter? modPanelGoldColor;

    public override void Load() => ownerMod = Mod;

    private static Asset<Effect>? GetAsset(Slot slot, string relativePath)
    {
        if (Main.dedServ)
            return null;

        int index = (int)slot;
        if (!attempted[index])
        {
            Mod? mod = ownerMod;
            if (mod is null)
                return null;
            attempted[index] = true;
            try
            {
                slots[index] = ChrysosShaders.LoadShader(mod, relativePath);
            }
            catch (Exception ex)
                when (ex
                        is AssetLoadException
                            or InvalidOperationException
                            or ObjectDisposedException
                )
            {
                mod.Logger.Warn("Failed to load shader.", ex);
            }
        }

        return slots[index];
    }

    private static Effect? Get(Slot slot, string relativePath)
    {
        Asset<Effect>? asset = GetAsset(slot, relativePath);
        return asset is { IsLoaded: true, Value: { IsDisposed: false } fx } ? fx : null;
    }

    public override void Unload()
    {
        ownerMod = null;
        Array.Clear(slots);
        Array.Clear(attempted);
        ResetCrimsonKnotBindings();
        ResetPetalBindings();
        ResetModPanelBindings();
    }

    private static void ResetModPanelBindings()
    {
        cachedModPanelEffect = null;
        modPanelTime = null;
        modPanelHover = null;
        modPanelEnabled = null;
        modPanelReducedFlash = null;
        modPanelMode = null;
        modPanelResolution = null;
        modPanelVoidColor = null;
        modPanelCrimsonColor = null;
        modPanelVioletColor = null;
        modPanelGoldColor = null;
    }

    private static void ResetPetalBindings()
    {
        cachedPetalEffect = null;
        petalPlasma = null;
        petalErodeFront = null;
        petalBurnFade = null;
        petalTime = null;
        petalGlowPass = null;
        petalOffset = null;
        petalSeed = null;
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

    private static void BindRainbladePetal(Effect effect)
    {
        if (ReferenceEquals(cachedPetalEffect, effect))
            return;
        cachedPetalEffect = effect;
        petalPlasma = effect.Parameters["uPlasma"];
        petalErodeFront = effect.Parameters["uErodeFront"];
        petalBurnFade = effect.Parameters["uBurnFade"];
        petalTime = effect.Parameters["uTime"];
        petalGlowPass = effect.Parameters["uGlowPass"];
        petalOffset = effect.Parameters["uPetalOffset"];
        petalSeed = effect.Parameters["uPetalSeed"];
    }

    internal static void ConfigureRainbladePetalFlower(
        Effect effect,
        float plasma,
        float erodeFront,
        float burnFade,
        float time,
        bool glowPass
    )
    {
        ArgumentNullException.ThrowIfNull(effect);
        BindRainbladePetal(effect);
        petalPlasma?.SetValue(plasma);
        petalErodeFront?.SetValue(erodeFront);
        petalBurnFade?.SetValue(burnFade);
        petalTime?.SetValue(time);
        petalGlowPass?.SetValue(glowPass ? 1f : 0f);
    }

    internal static void ConfigureRainbladePetalInstance(Effect effect, float offset, float seed)
    {
        ArgumentNullException.ThrowIfNull(effect);
        BindRainbladePetal(effect);
        petalOffset?.SetValue(offset);
        petalSeed?.SetValue(seed);
    }

    public static Effect? CrimsonKnotShader => Get(Slot.CrimsonKnot, "Content/Shaders/CrimsonKnot");

    internal static void ConfigureCrimsonKnotShader(
        Effect effect,
        float pulse,
        float flash,
        Color glowColor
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
        knotGlowColor?.SetValue(glowColor.ToVector3());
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
    internal static Effect? ModPanelShader => Get(Slot.ModPanel, "Content/Shaders/WeepModPanel");
    internal static Effect? PassingShoreAnomalyShader =>
        Get(Slot.PassingShoreAnomaly, "Content/Shaders/PassingShoreAnomaly");

    private static void BindModPanel(Effect effect)
    {
        if (ReferenceEquals(cachedModPanelEffect, effect))
            return;

        cachedModPanelEffect = effect;
        modPanelTime = effect.Parameters["uTime"];
        modPanelHover = effect.Parameters["uHover"];
        modPanelEnabled = effect.Parameters["uEnabled"];
        modPanelReducedFlash = effect.Parameters["uReducedFlash"];
        modPanelMode = effect.Parameters["uMode"];
        modPanelResolution = effect.Parameters["uResolution"];
        modPanelVoidColor = effect.Parameters["uVoidColor"];
        modPanelCrimsonColor = effect.Parameters["uCrimsonColor"];
        modPanelVioletColor = effect.Parameters["uVioletColor"];
        modPanelGoldColor = effect.Parameters["uGoldColor"];
    }

    internal static void ConfigureModPanelVoid(
        Effect effect,
        float timeSeconds,
        float hoverProgress,
        bool isEnabled,
        bool reducedFlash,
        Vector2 resolution,
        Vector3 voidColor,
        Vector3 crimsonColor,
        Vector3 violetColor,
        Vector3 goldColor
    )
    {
        ArgumentNullException.ThrowIfNull(effect);
        BindModPanel(effect);
        modPanelTime?.SetValue(timeSeconds);
        modPanelHover?.SetValue(hoverProgress);
        modPanelEnabled?.SetValue(isEnabled ? 1f : 0f);
        modPanelReducedFlash?.SetValue(reducedFlash ? 1f : 0f);
        modPanelMode?.SetValue(0f);
        modPanelResolution?.SetValue(resolution);
        modPanelVoidColor?.SetValue(voidColor);
        modPanelCrimsonColor?.SetValue(crimsonColor);
        modPanelVioletColor?.SetValue(violetColor);
        modPanelGoldColor?.SetValue(goldColor);
    }

    internal static void ConfigureModIconSingularity(
        Effect effect,
        float timeSeconds,
        float hoverProgress,
        bool isEnabled,
        bool reducedFlash,
        Vector2 resolution,
        float mode,
        Vector3 crimsonColor,
        Vector3 violetColor
    )
    {
        ArgumentNullException.ThrowIfNull(effect);
        BindModPanel(effect);
        modPanelTime?.SetValue(timeSeconds);
        modPanelHover?.SetValue(hoverProgress);
        modPanelEnabled?.SetValue(isEnabled ? 1f : 0f);
        modPanelReducedFlash?.SetValue(reducedFlash ? 1f : 0f);
        modPanelMode?.SetValue(mode);
        modPanelResolution?.SetValue(resolution);
        modPanelCrimsonColor?.SetValue(crimsonColor);
        modPanelVioletColor?.SetValue(violetColor);
    }
}
