using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Systems;

/// <summary>
/// Routes cross-mod ally synergy through <see cref="ChrysosAllySynergy"/> first,
/// keeping a thin temporary fallback for legacy <c>NowIAmBecomeBlade</c> builds.
/// </summary>
public sealed class LegacyBladeCompatBridge : ModSystem
{
    private const string LegacyModName = "NowIAmBecomeBlade";
    private static int legacyBalefireBindType;

    public override void PostSetupContent()
    {
        if (
            ModLoader.TryGetMod(LegacyModName, out Mod blade)
            && blade.TryFind<ModBuff>("BalefireBindDebuff", out ModBuff? bind)
        )
        {
            legacyBalefireBindType = bind.Type;
        }
    }

    public override void Unload() => legacyBalefireBindType = 0;

    internal static bool IsLegacyBalefireBind(int buffType) =>
        legacyBalefireBindType > 0 && buffType == legacyBalefireBindType;

    internal static bool IsSharedDebuff(int buffType) =>
        ChrysosAllySynergy.IsSharedDebuff(buffType) || IsLegacyBalefireBind(buffType);

    internal static bool HasSharedDebuff(NPC? target)
    {
        if (target is null)
            return false;

        if (ChrysosAllySynergy.HasSharedDebuff(target))
            return true;

        return legacyBalefireBindType > 0 && target.HasBuff(legacyBalefireBindType);
    }

    internal static ChrysosAllyDomainBonuses GetDomainBonuses(Player player) =>
        ResolveDomainBonuses(player, TryLegacyGetDomainBonuses);

    internal static ChrysosAllyDomainBonuses ResolveDomainBonuses(
        Player player,
        Func<Player, ChrysosAllyDomainBonuses> legacyFallback
    )
    {
        if (ChrysosAllySynergy.HasDomainBonusProviders)
            return ChrysosAllySynergy.GetCombinedDomainBonuses(player);

        return legacyFallback(player);
    }

    internal static float? ConsumeIncomingPeel(NPC target) =>
        ResolveIncomingPeel(target, TryLegacyConsumeIncomingPeel);

    internal static float? ResolveIncomingPeel(NPC target, Func<NPC, float?> legacyFallback)
    {
        if (ChrysosAllySynergy.HasIncomingPeelConsumers)
            return ChrysosAllySynergy.ConsumeIncomingPeel(target);

        return legacyFallback(target);
    }

    internal static void NotifyAllyUltCast(Player caster, Vector2 worldPosition, int castId) =>
        DispatchAllyUltCast(caster, worldPosition, castId, TryLegacyNotifyAllyUltCast);

    internal static void DispatchAllyUltCast(
        Player caster,
        Vector2 worldPosition,
        int castId,
        Action<Player, Vector2, int> legacyFallback
    )
    {
        if (ChrysosAllySynergy.HasAllyUltCastListeners)
        {
            ChrysosAllySynergy.NotifyAllyUltCast(caster, worldPosition, castId);
            return;
        }

        legacyFallback(caster, worldPosition, castId);
    }

    private static ChrysosAllyDomainBonuses TryLegacyGetDomainBonuses(Player player)
    {
        if (!ModLoader.TryGetMod(LegacyModName, out Mod blade))
            return ChrysosAllyDomainBonuses.None;

        try
        {
            if (
                blade.Call("GetAllyDomainBonusesV1", player)
                    is ValueTuple<float, float, float, bool> value
                && float.IsFinite(value.Item1)
                && float.IsFinite(value.Item2)
                && float.IsFinite(value.Item3)
                && value.Item1 >= 0f
                && value.Item2 >= 0f
                && value.Item3 >= 0f
            )
                return new ChrysosAllyDomainBonuses(
                    value.Item1,
                    value.Item2,
                    value.Item3,
                    value.Item4
                );
        }
        catch (Exception ex)
            when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Optional legacy cross-mod call; ignore incompatible Blade mod versions.
        }

        return ChrysosAllyDomainBonuses.None;
    }

    private static float? TryLegacyConsumeIncomingPeel(NPC target)
    {
        if (!ModLoader.TryGetMod(LegacyModName, out Mod blade))
            return null;

        try
        {
            if (
                blade.Call("ConsumeIncomingPeelV2", target) is float value
                && float.IsFinite(value)
                && value >= 0f
            )
                return value;
        }
        catch (Exception ex)
            when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Optional legacy cross-mod call; ignore incompatible Blade mod versions.
        }

        return null;
    }

    private static void TryLegacyNotifyAllyUltCast(Player caster, Vector2 worldPos, int castId)
    {
        if (!ModLoader.TryGetMod(LegacyModName, out Mod blade))
            return;

        try
        {
            _ = blade.Call("NotifyAllyUltimateCastV2", caster, worldPos, castId);
        }
        catch (Exception ex)
            when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Optional legacy cross-mod call; ignore incompatible Blade mod versions.
        }
    }
}
