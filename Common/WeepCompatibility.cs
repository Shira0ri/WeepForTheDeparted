using System;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common;

public static class WeepCompatibility
{
    private static DamageClass? trueMeleeNoSpeedDamageClass;
    private static Mod? calamityMod;
    private static bool initialized;

    private static void EnsureInitialized()
    {
        if (initialized)
            return;

        initialized = true;

        if (ModLoader.TryGetMod("CalamityMod", out Mod calamity))
        {
            calamityMod = calamity;
            if (calamity.TryFind("TrueMeleeNoSpeedDamageClass", out DamageClass trueMeleeNoSpeed))
                trueMeleeNoSpeedDamageClass = trueMeleeNoSpeed;
        }
    }

    /// <summary>
    /// Returns Calamity's TrueMeleeDamageClass if Calamity Mod is installed and active;
    /// otherwise safely falls back to standard DamageClass.Melee.
    /// </summary>
    public static DamageClass TrueMelee => ChrysosCombatHelper.TrueMeleeDamageClass;

    public static DamageClass TrueMeleeNoSpeed
    {
        get
        {
            EnsureInitialized();
            return trueMeleeNoSpeedDamageClass ?? DamageClass.MeleeNoSpeed;
        }
    }

    public static bool HasCalamity => ChrysosLedgerSystem.IsCalamityLoaded;
    public static bool HasNotQuiteNitrate { get; private set; }

    internal static void Load() => HasNotQuiteNitrate = ModLoader.HasMod("NotQuiteNitrate");

    internal static void Unload()
    {
        HasNotQuiteNitrate = false;
        initialized = false;
        calamityMod = null;
        trueMeleeNoSpeedDamageClass = null;
    }

    /// <summary>
    /// Applies ChrysosLib-unified proportional Calamity DR bypass (respecting unbreakableDR and
    /// the shared 25% cap), with Vanilla / 0%-DR armor-penetration fallback matching
    /// <see cref="ChrysosCombatModifierSystem.ApplyDamageBypassToHit"/>.
    /// </summary>
    public static void ApplyProportionalDrBypass(
        Player? attacker,
        NPC? target,
        ref NPC.HitModifiers modifiers,
        float additionalBypass,
        float priorExtraBypass = 0f
    )
    {
        if (target == null || !target.active || additionalBypass <= 0f)
            return;

        float baseBypass = ChrysosCombatModifierSystem.GetDamageBypassFraction(attacker);
        float prior = Math.Max(0f, priorExtraBypass);
        float totalBefore = Math.Min(ChrysosLibTuning.MaxDamageBypassFraction, baseBypass + prior);
        float totalAfter = Math.Min(
            ChrysosLibTuning.MaxDamageBypassFraction,
            totalBefore + additionalBypass
        );
        float effectiveDelta = totalAfter - totalBefore;
        if (effectiveDelta <= 0f)
            return;

        float multBefore =
            prior > 0f
                ? ChrysosCombatModifierSystem.GetAdditionalDrBypassMultiplier(
                    attacker,
                    target,
                    prior
                )
                : 1f;
        float multAfter = ChrysosCombatModifierSystem.GetAdditionalDrBypassMultiplier(
            attacker,
            target,
            prior + additionalBypass
        );
        if (multAfter > multBefore)
        {
            modifiers.FinalDamage *= multAfter / multBefore;
            return;
        }

        // Do not apply Vanilla armor-pen fallback to Calamity enemies with active/unbreakable DR.
        EnsureInitialized();
        if (
            calamityMod?.Call("GetDamageReduction", target) is float calDr
            && float.IsFinite(calDr)
            && calDr > 0f
        )
            return;

        float defense = Math.Max(0f, modifiers.Defense.ApplyTo(0f));
        if (defense > 0f)
            modifiers.ArmorPenetration += MathF.Floor(defense * effectiveDelta);
    }

    /// <summary>
    /// Resolves whether Calamity-tuned scaling should be used based on WeepConfig.BalanceMode
    /// (Auto detects CalamityMod; Calamity and Vanilla force their respective branches).
    /// </summary>
    public static bool IsCalamityBalanceActive
    {
        get
        {
            WeepBalanceMode mode = WeepConfig.Instance?.BalanceMode ?? WeepBalanceMode.Auto;
            return mode switch
            {
                WeepBalanceMode.Calamity => true,
                WeepBalanceMode.Vanilla => false,
                _ => HasCalamity,
            };
        }
    }

    /// <summary>
    /// Returns true if the given DamageClass belongs to Naught's Melee / True Melee family.
    /// </summary>
    public static bool IsNaughtDamageClass(DamageClass damageType)
    {
        return damageType != null
            && (
                damageType == TrueMelee
                || damageType == TrueMeleeNoSpeed
                || damageType == DamageClass.Melee
                || damageType == DamageClass.MeleeNoSpeed
            );
    }

    /// <summary>
    /// Returns true if the given DamageClass counts as True Melee
    /// (Calamity's TrueMeleeDamageClass / TrueMeleeNoSpeedDamageClass when loaded,
    /// or Vanilla Melee / MeleeNoSpeed when Calamity is absent).
    /// </summary>
    public static bool IsTrueMeleeDamageClass(DamageClass damageType)
    {
        if (damageType == null)
            return false;

        if (HasCalamity)
        {
            EnsureInitialized();
            return damageType == TrueMelee
                || (
                    trueMeleeNoSpeedDamageClass != null && damageType == trueMeleeNoSpeedDamageClass
                )
                || damageType.CountsAsClass(TrueMelee);
        }

        return damageType == DamageClass.Melee
            || damageType == DamageClass.MeleeNoSpeed
            || damageType.CountsAsClass(DamageClass.Melee);
    }

    public static void ApplyDebugDebuffs(Player inflictor, NPC target)
    {
        ArgumentNullException.ThrowIfNull(inflictor);
        if (target == null || !target.active)
            return;

        // Core vanilla elemental & curse debuffs
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.OnFire3, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Frostburn2, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.ShadowFlame, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Ichor, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.CursedInferno, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Electrified, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Venom, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Midas, 360);

        // Calamity debuffs if loaded
        if (ModLoader.TryGetMod("CalamityMod", out Mod cal))
        {
            if (cal.TryFind("BrimstoneFlames", out ModBuff brimstone))
                AttributedNpcDebuffSystem.Apply(inflictor, target, brimstone.Type, 360);
            if (cal.TryFind("Plague", out ModBuff plague))
                AttributedNpcDebuffSystem.Apply(inflictor, target, plague.Type, 360);
            if (cal.TryFind("GodSlayerInferno", out ModBuff godslayer))
                AttributedNpcDebuffSystem.Apply(inflictor, target, godslayer.Type, 360);
            if (cal.TryFind("WhisperingDeath", out ModBuff whisper))
                AttributedNpcDebuffSystem.Apply(inflictor, target, whisper.Type, 360);
        }
    }
}
