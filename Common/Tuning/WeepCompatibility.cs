using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common;

public static class WeepCompatibility
{
    private static DamageClass? trueMeleeNoSpeedDamageClass;
    private static bool initialized;

    private static void EnsureInitialized()
    {
        if (initialized)
            return;

        initialized = true;

        if (
            ModLoader.TryGetMod("CalamityMod", out Mod calamity)
            && calamity.TryFind("TrueMeleeNoSpeedDamageClass", out DamageClass trueMeleeNoSpeed)
        )
            trueMeleeNoSpeedDamageClass = trueMeleeNoSpeed;
    }

    /// <summary>
    /// Returns Calamity's TrueMeleeDamageClass if Calamity Mod is installed and active;
    /// otherwise safely falls back to standard DamageClass.Melee.
    /// </summary>
    public static DamageClass TrueMelee => ChrysosCombat.TrueMeleeDamageClass;

    public static DamageClass TrueMeleeNoSpeed
    {
        get
        {
            EnsureInitialized();
            return trueMeleeNoSpeedDamageClass ?? DamageClass.MeleeNoSpeed;
        }
    }

    public static bool HasCalamity => ChrysosProgression.IsCalamityLoaded;
    public static bool HasNotQuiteNitrate { get; private set; }

    internal static void Load() => HasNotQuiteNitrate = ModLoader.HasMod("NotQuiteNitrate");

    internal static void Unload()
    {
        HasNotQuiteNitrate = false;
        initialized = false;
        trueMeleeNoSpeedDamageClass = null;
    }

    /// <summary>
    /// Applies ChrysosLib-unified proportional Calamity DR bypass (respecting unbreakableDR,
    /// the shared 30% cap, and the 1.50x combined DR gain ceiling), with Vanilla / 0%-DR armor-penetration fallback matching
    /// <see cref="ChrysosCombatModifiers.ApplyDamageBypassToHit"/>.
    /// </summary>
    public static void ApplyProportionalDrBypass(
        Player? attacker,
        NPC? target,
        ref NPC.HitModifiers modifiers,
        float additionalBypass,
        float priorExtraBypass = 0f
    ) =>
        ChrysosCombatModifiers.ApplyAdditionalDamageBypassToHit(
            attacker,
            target,
            ref modifiers,
            additionalBypass,
            priorExtraBypass
        );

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
}
