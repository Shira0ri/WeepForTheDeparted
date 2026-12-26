using System;
using System.Globalization;
using Terraria.Localization;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsCatalog
{
    public static string GetDescription(string key)
    {
        NaughtBalanceProfile p = WeepBalance.Active;

        return GetSoulDescription(key, p)
            ?? GetTideDescription(key, p)
            ?? GetRuinDescription(key, p)
            ?? string.Empty;
    }

    private static string Desc(string key, params object[] args) =>
        Language.GetTextValue($"{InscriptionPrefix}{key}.Description", args);

    private static string FormatFloat(float value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture);

    private static string? GetSoulDescription(string key, NaughtBalanceProfile p) =>
        key switch
        {
            "RedOni" => Desc(key, p.RedOniOpenerFloor, p.RedOniMilestoneDream, 75, 50, 25),
            "NamelessDecoy" => Desc(
                key,
                1,
                p.NamelessDecoyBonusSlashCap,
                ToPercent(
                    NaughtPlayer.HasEidolon5 ? p.E5CycleSlashDamageMult : p.CycleSlashDamageMult
                ),
                1
            ),
            "FleetingStep" => Desc(
                key,
                ToPercent(1f - p.FleetingStepDashCdMult),
                FormatFloat(p.DashCooldownTicks * p.FleetingStepDashCdMult / 60f, "0.##"),
                1,
                FormatSeconds(p.FleetingStepSlowTicks),
                FormatSeconds(p.FleetingStepCooldownTicks)
            ),
            "MirageWeft" => Desc(
                key,
                ToPercent(1f - p.MirageWeftDashCdMult),
                FormatFloat(p.DashCooldownTicks * p.MirageWeftDashCdMult / 60f, "0.##"),
                ToPercent(p.MirageWeftDamageMult),
                FormatSeconds(p.MirageWeftHitCooldownTicks),
                1,
                1,
                FormatSeconds(NaughtPlayer.SelfDebuffGlobalCooldownTicks),
                FormatSeconds(NaughtPlayer.SelfDebuffCooldownTicks)
            ),
            "Rainleaf" => FormatRainleafDescription(p),
            "StillWater" => Desc(
                key,
                15,
                (int)MathF.Round(p.StillWaterCritChance),
                ToPercent(p.StillWaterCritDamage)
            ),
            _ => null,
        };

    private static string FormatRainleafDescription(NaughtBalanceProfile p)
    {
        string lethalClause =
            p.RainleafLethalHpRatio > 0f
                ? Language.GetTextValue(
                    InscriptionPrefix + "Rainleaf.LethalRatio",
                    ToPercent(p.RainleafLethalHpRatio)
                )
                : Language.GetTextValue(InscriptionPrefix + "Rainleaf.LethalFlat", 1);
        return Desc(
            "Rainleaf",
            25,
            lethalClause,
            FormatSeconds(p.RainleafInvulnTicks),
            ToPercent(p.RainleafSpeedMult - 1f),
            p.RainleafDreamGrant,
            FormatSeconds(p.RainleafCooldownTicks)
        );
    }

    private static string? GetTideDescription(string key, NaughtBalanceProfile p) =>
        key switch
        {
            "AbyssGrip" => Desc(
                key,
                FormatFloat(p.AbyssGripPerDebuff * 100f, "0.#"),
                FormatFloat(p.AbyssGripPerDebuff * p.AbyssGripMaxDebuffs * 100f, "0.#"),
                p.AbyssGripMaxDebuffs
            ),
            "BloodLotus" => Desc(
                key,
                2,
                NaughtPlayer.MaxSlashedDream,
                FormatTiles(p.BloodLotusMaxRadiusPx),
                ToPercent(p.BloodLotusBaseMult),
                ToPercent(p.BloodLotusKnotMult),
                FormatSeconds(p.BloodLotusGlobalHitCooldownTicks)
            ),
            "ShadowMarionette" => Desc(
                key,
                NaughtClone.MaxMarionetteClones,
                15,
                3,
                ToPercent(p.MarionetteSharePerClone),
                ToPercent(p.MarionetteShareCap),
                ToPercent(p.MarionetteUltShareScale),
                35
            ),
            "WitheredRiver" => Desc(
                key,
                ToPercent(p.WitheredRiverBossDurationMult - 1f),
                ToPercent(p.WitheredRiverDrPeel)
            ),
            "ShadowCrucible" => FormatCrucibleDescription(p),
            "DepartedSiphon" => Desc(
                key,
                FormatFloat(p.SiphonHealPerKnot * 100f, "0.#"),
                FormatFloat(p.SiphonHealPerKnot * 100f * NaughtPlayer.MaxSlashedDream, "0.#"),
                15,
                8
            ),
            _ => null,
        };

    private static string FormatCrucibleDescription(NaughtBalanceProfile p) =>
        Desc(
            "ShadowCrucible",
            18,
            FormatFloat(AcheronLedgerBuilder.SafeArrayAt(p.CrucibleDotAmps, 0, 0f), "0.##"),
            FormatFloat(AcheronLedgerBuilder.SafeArrayAt(p.CrucibleDotAmps, 1, 0f), "0.##"),
            FormatFloat(AcheronLedgerBuilder.SafeArrayAt(p.CrucibleDotAmps, 2, 0f), "0.##"),
            1,
            3,
            ToPercent(p.CruciblePopRatio),
            ToPercent(p.CrucibleFloorPerDebuff),
            ToPercent(p.CrucibleWeaponCapMult),
            ToPercent(p.CrucibleBossHpCapRatio),
            4
        );

    private static string? GetRuinDescription(string key, NaughtBalanceProfile p) =>
        key switch
        {
            "ThunderCore" => Desc(
                key,
                ToPercent(p.ThunderCoreBuffDamage),
                FormatSeconds(p.ThunderCoreBuffTicks),
                NaughtPlayer.ThunderBoltTotalCount,
                FormatSeconds(NaughtPlayer.ThunderBoltIntervalTicks),
                FormatTiles(ThunderCoreBolt.StrikeRadius),
                ToPercent(p.ThunderCoreBoltMult),
                3,
                1
            ),
            "KarmaSever" => Desc(
                key,
                ToPercent(p.KarmaSeverUltDefPen),
                ToPercent(p.KarmaSeverBossDrPeel),
                ToPercent(p.KarmaSeverE6Scale),
                FormatFloat(p.KarmaSeverBossDrPeel * p.KarmaSeverE6Scale * 100f, "0.#"),
                ToPercent(p.KarmaSeverResurgeBonusMult - 1f)
            ),
            "VoidHorizon" => FormatVoidHorizonDescription(p),
            "BladesongRain" => Desc(
                key,
                35,
                1,
                BloodBlossomNeedle.MaxActivePerPlayer,
                ToPercent(p.BladesongNeedleMult),
                FormatUpdatesSeconds(p.BladesongFlightUpdates),
                p.BladesongMaxHitsPerNpc,
                FormatUpdatesSeconds(p.BladesongHitCooldownUpdates)
            ),
            "SynchronizedExecution" => Desc(
                key,
                ToPercent(p.SyncMirrorRainbladeMult),
                ToPercent(p.SyncCrossSlashMult),
                3,
                FormatFloat(p.SyncSoftCapClones, "0.#")
            ),
            "EmancipatorWill" => Desc(
                key,
                1,
                3,
                p.EmancipatorMaxDreamRefund,
                (int)MathF.Round(p.EmancipatorCritBonus),
                10
            ),
            _ => null,
        };

    private static string FormatVoidHorizonDescription(NaughtBalanceProfile p)
    {
        string driftNote =
            p.VoidHorizonFallbackDriftSpeed > 0f
                ? Language.GetTextValue(
                    InscriptionPrefix + "VoidHorizon.FallbackDrift",
                    FormatFloat(p.VoidHorizonFallbackDriftSpeed * 60f / 16f, "0.#")
                )
                : string.Empty;
        return Desc(
            "VoidHorizon",
            9,
            FormatTiles(VoidFissure.PullRadius),
            ToPercent(VoidFissure.SlowRatio),
            FormatTiles(p.VoidHorizonRadiusPx),
            ToPercent(p.VoidHorizonDamageMult),
            FormatSeconds(VoidFissure.HitCooldownTicks),
            driftNote
        );
    }
}
