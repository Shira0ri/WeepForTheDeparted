using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common.Systems;

/// <summary>
/// Progression bridge between ChrysosLib's global stage tracker and WeepForTheDeparted's
/// weapon scaling, Ascension Traces (A2/A4/A6), Minor Traces, Eidolons (E1-E6 + EX), and 15 Nihility Inscriptions.
/// </summary>
public static class NihilityProgression
{
    public const string AcheronHeirKey = "Acheron";

    internal enum MinorTraceStat
    {
        Damage = 0,
        CritDamage = 1,
        DefPen = 2,
    }

    internal readonly record struct MinorTraceDefinition(
        string Id,
        MinorTraceStat Stat,
        ChrysosVanillaStage RequiredStage,
        string UnlockBossName,
        float Bonus
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct MinorTraceTotals(
        float DamageBonus,
        float CritDamageBonus,
        float DefPenBonus
    );

    internal static readonly MinorTraceDefinition[] MinorTraces =
    [
        // Left A2 branch (indices 0..2)
        new(
            "MiniCrit_EoC",
            MinorTraceStat.CritDamage,
            ChrysosVanillaStage.PostEoC,
            "Eye of Cthulhu",
            0.05f
        ),
        new(
            "MiniDmg_Skeletron",
            MinorTraceStat.Damage,
            ChrysosVanillaStage.PostSkeletron,
            "Skeletron",
            0.04f
        ),
        new(
            "MiniPen_WoF",
            MinorTraceStat.DefPen,
            ChrysosVanillaStage.PostWallOfFlesh,
            "Wall of Flesh",
            0.05f
        ),
        // Right A4 branch (indices 3..5)
        new(
            "MiniDmg_WoF",
            MinorTraceStat.Damage,
            ChrysosVanillaStage.PostWallOfFlesh,
            "Wall of Flesh",
            0.05f
        ),
        new(
            "MiniCrit_Mech2",
            MinorTraceStat.CritDamage,
            ChrysosVanillaStage.PostMech2,
            "2nd Mechanical Boss",
            0.08f
        ),
        new(
            "MiniDmg_AllMechs",
            MinorTraceStat.Damage,
            ChrysosVanillaStage.PostAllMechs,
            "All 3 Mechanical Bosses",
            0.06f
        ),
        // Top A6 branch (indices 6..7)
        new(
            "MiniPen_Plantera",
            MinorTraceStat.DefPen,
            ChrysosVanillaStage.PostPlantera,
            "Plantera",
            0.07f
        ),
        new(
            "MiniCrit_Golem",
            MinorTraceStat.CritDamage,
            ChrysosVanillaStage.PostGolem,
            "Golem",
            0.11f
        ),
        // Bottom Domain branch (indices 8..9)
        new(
            "MiniDmg_Cultist",
            MinorTraceStat.Damage,
            ChrysosVanillaStage.PostCultist,
            "Lunatic Cultist",
            0.07f
        ),
        new(
            "MiniDmg_MoonLord",
            MinorTraceStat.Damage,
            ChrysosVanillaStage.PostMoonLord,
            "Moon Lord",
            0.08f
        ),
    ];

    internal static bool IsMinorTraceUnlocked(ChrysosVanillaStage reqVanilla)
    {
        if (ChrysosProgression.IsCalamityLoaded)
        {
            return (int)ChrysosProgression.CalamityStage
                >= MapVanillaToCalamityStageIndex(reqVanilla);
        }

        return ChrysosProgression.VanillaStage >= reqVanilla;
    }

    internal static MinorTraceTotals GetActiveMinorTraceTotals() =>
        GetMinorTraceTotalsForUnlocked(IsMinorTraceUnlocked);

    internal static MinorTraceTotals GetMinorTraceTotalsForStage(ChrysosVanillaStage stage) =>
        GetMinorTraceTotalsForUnlocked(req => stage >= req);

    internal static MinorTraceTotals GetMinorTraceTotalsForCalamityStage(
        ChrysosCalamityStage stage
    ) => GetMinorTraceTotalsForUnlocked(req => (int)stage >= MapVanillaToCalamityStageIndex(req));

    private static MinorTraceTotals GetMinorTraceTotalsForUnlocked(
        Func<ChrysosVanillaStage, bool> isUnlocked
    )
    {
        float dmg = 0f;
        float critDmg = 0f;
        float defPen = 0f;
        foreach (MinorTraceDefinition trace in MinorTraces)
        {
            if (!isUnlocked(trace.RequiredStage))
                continue;

            switch (trace.Stat)
            {
                case MinorTraceStat.Damage:
                    dmg += trace.Bonus;
                    break;
                case MinorTraceStat.CritDamage:
                    critDmg += trace.Bonus;
                    break;
                case MinorTraceStat.DefPen:
                    defPen += trace.Bonus;
                    break;
            }
        }

        return new MinorTraceTotals(dmg, critDmg, defPen);
    }

    public static bool IsAscensionUnlocked(int index) =>
        index switch
        {
            0 => ChrysosProgression.IsA2Unlocked,
            1 => ChrysosProgression.IsA4Unlocked,
            2 => ChrysosProgression.IsA6Unlocked,
            _ => false,
        };

    public static string GetAscensionUnlockHint(int index) =>
        index switch
        {
            0 => "Eye of Cthulhu",
            1 => "Eater of Worlds or Brain of Cthulhu",
            2 => "Skeletron",
            _ => "World Progression",
        };

    internal static ChrysosVanillaStage GetCharmRequiredStage(string charmId) =>
        charmId switch
        {
            // Pre-Hardmode
            "NamelessDecoy" => ChrysosVanillaStage.PostKingSlime,
            "FleetingStep" => ChrysosVanillaStage.PostEoC,
            "BloodLotus" => ChrysosVanillaStage.PostEvilBoss,
            "DepartedSiphon" => ChrysosVanillaStage.PostQueenBee,
            "BladesongRain" => ChrysosVanillaStage.PostSkeletron,
            "WitheredRiver" => ChrysosVanillaStage.PostWallOfFlesh,

            // Early-Mid Hardmode
            "VoidHorizon" => ChrysosVanillaStage.PostQueenSlime,
            "MirageWeft" => ChrysosVanillaStage.PostMech1,
            "ShadowMarionette" => ChrysosVanillaStage.PostMech2,
            "KarmaSever" => ChrysosVanillaStage.PostAllMechs,

            // Late Hardmode
            "Rainleaf" => ChrysosVanillaStage.PostPlantera,
            "ShadowCrucible" => ChrysosVanillaStage.PostGolem,
            "EmancipatorWill" => ChrysosVanillaStage.PostFishron,
            "StillWater" => ChrysosVanillaStage.PostEmpress,
            "SynchronizedExecution" => ChrysosVanillaStage.PostCultist,

            _ => (ChrysosVanillaStage)int.MaxValue,
        };

    internal static bool IsCharmUnlockedForStage(
        string charmId,
        ChrysosVanillaStage resolvedStage,
        bool unlockAll = false
    ) =>
        string.IsNullOrEmpty(charmId)
        || unlockAll
        || resolvedStage >= GetCharmRequiredStage(charmId);

    internal static bool IsCharmUnlockedForCalamityStage(
        string charmId,
        ChrysosCalamityStage resolvedStage,
        bool unlockAll = false
    )
    {
        if (string.IsNullOrEmpty(charmId) || unlockAll)
            return true;

        ChrysosVanillaStage reqVanilla = GetCharmRequiredStage(charmId);
        if ((int)reqVanilla == int.MaxValue)
            return false;

        int reqCalamity = MapVanillaToCalamityStageIndex(reqVanilla);
        return (int)resolvedStage >= reqCalamity;
    }

    private static bool IsCharmUnlockedByBossFlags(string charmId) =>
        charmId switch
        {
            // Pre-Hardmode
            "NamelessDecoy" => NPC.downedSlimeKing,
            "FleetingStep" => NPC.downedBoss1,
            "BloodLotus" => NPC.downedBoss2,
            "DepartedSiphon" => NPC.downedQueenBee,
            "BladesongRain" => NPC.downedBoss3,
            "WitheredRiver" => Main.hardMode,

            // Early-Mid Hardmode
            "VoidHorizon" => NPC.downedQueenSlime,
            "MirageWeft" => NPC.downedMechBoss1,
            "ShadowMarionette" => NPC.downedMechBoss2,
            "KarmaSever" => NPC.downedMechBoss3,

            // Late Hardmode
            "Rainleaf" => NPC.downedPlantBoss,
            "ShadowCrucible" => NPC.downedGolemBoss,
            "EmancipatorWill" => NPC.downedFishron,
            "StillWater" => NPC.downedEmpressOfLight,
            "SynchronizedExecution" => NPC.downedAncientCultist,

            _ => false,
        };

    public static bool IsCharmUnlocked(string charmId)
    {
        if (string.IsNullOrEmpty(charmId) || WeepConfig.Instance?.UnlockAllInscriptions == true)
            return true;

        int stageOverride = ModContent.GetInstance<ChrysosLedgerConfig>()?.ProgressionStageOverride
            ?? -1;
        if (stageOverride >= 0)
            return ChrysosProgression.IsCalamityLoaded
                ? IsCharmUnlockedForCalamityStage(charmId, ChrysosProgression.CalamityStage)
                : IsCharmUnlockedForStage(charmId, ChrysosProgression.VanillaStage);

        return IsCharmUnlockedByBossFlags(charmId);
    }

    public static string GetCharmUnlockHint(string charmId)
    {
        return charmId switch
        {
            "NamelessDecoy" => "Defeat King Slime to unseal",
            "FleetingStep" => "Defeat Eye of Cthulhu to unseal",
            "BloodLotus" => "Defeat Eater of Worlds or Brain of Cthulhu to unseal",
            "DepartedSiphon" => "Defeat Queen Bee to unseal",
            "BladesongRain" => "Defeat Skeletron to unseal",
            "WitheredRiver" => "Defeat Wall of Flesh to unseal",
            "VoidHorizon" => "Defeat Queen Slime to unseal",
            "MirageWeft" => "Defeat The Destroyer to unseal",
            "ShadowMarionette" => "Defeat The Twins to unseal",
            "KarmaSever" => "Defeat Skeletron Prime to unseal",
            "Rainleaf" => "Defeat Plantera to unseal",
            "ShadowCrucible" => "Defeat Golem to unseal",
            "EmancipatorWill" => "Defeat Duke Fishron to unseal",
            "StillWater" => "Defeat Empress of Light to unseal",
            "SynchronizedExecution" => "Defeat Lunatic Cultist to unseal",
            _ => "Sealed by world progression",
        };
    }

    public static bool IsEidolonUnlocked(int index)
    {
        return index switch
        {
            0 => ChrysosProgression.IsE1Unlocked,
            1 => ChrysosProgression.IsE2Unlocked,
            2 => ChrysosProgression.IsE3Unlocked,
            3 => ChrysosProgression.IsE4Unlocked,
            4 => ChrysosProgression.IsE5Unlocked,
            5 => ChrysosProgression.IsE6Unlocked,
            6 => ChrysosProgression.IsPostMoonLordUnlocked,
            _ => false,
        };
    }

    public static string GetEidolonUnlockHint(int index)
    {
        return index switch
        {
            0 => "Wall of Flesh",
            1 => "1st Mechanical Boss",
            2 => "All 3 Mechanical Bosses",
            3 => "Plantera",
            4 => "Golem",
            5 => "Lunatic Cultist",
            6 => "Moon Lord",
            _ => "World Progression",
        };
    }

    internal static int MapVanillaToCalamityStageIndex(ChrysosVanillaStage stage)
    {
        return stage switch
        {
            ChrysosVanillaStage.PreBoss => (int)ChrysosCalamityStage.PreBoss,
            ChrysosVanillaStage.PostKingSlime => (int)ChrysosCalamityStage.PostDesertScourge,
            ChrysosVanillaStage.PostEoC => (int)ChrysosCalamityStage.PostEoC,
            ChrysosVanillaStage.PostEvilBoss => (int)ChrysosCalamityStage.PostEvilBoss,
            ChrysosVanillaStage.PostQueenBee => (int)ChrysosCalamityStage.PostEvilBoss,
            ChrysosVanillaStage.PostSkeletron => (int)ChrysosCalamityStage.PostSkeletron,
            ChrysosVanillaStage.PostWallOfFlesh => (int)ChrysosCalamityStage.PostWallOfFlesh,
            ChrysosVanillaStage.PostQueenSlime => (int)ChrysosCalamityStage.PostWallOfFlesh,
            ChrysosVanillaStage.PostMech1 => (int)ChrysosCalamityStage.PostMech1,
            ChrysosVanillaStage.PostMech2 => (int)ChrysosCalamityStage.PostMech2,
            ChrysosVanillaStage.PostAllMechs => (int)ChrysosCalamityStage.PostAllMechs,
            ChrysosVanillaStage.PostPlantera => (int)ChrysosCalamityStage.PostPlantera,
            ChrysosVanillaStage.PostGolem => (int)ChrysosCalamityStage.PostGolem,
            ChrysosVanillaStage.PostFishron => (int)ChrysosCalamityStage.PostGolem,
            ChrysosVanillaStage.PostEmpress => (int)ChrysosCalamityStage.PostGolem,
            ChrysosVanillaStage.PostCultist => (int)ChrysosCalamityStage.PostCultist,
            _ => (int)ChrysosCalamityStage.PostMoonLord,
        };
    }

    private static int GetProfileProgressionValue(int[] vanillaTable, int[] calamityTable)
    {
        WeepBalanceMode mode = WeepConfig.Instance?.BalanceMode ?? WeepBalanceMode.Auto;
        if (mode == WeepBalanceMode.Vanilla)
            return ChrysosProgression.GetProgressionValue(vanillaTable, ReadOnlySpan<int>.Empty);

        if (mode == WeepBalanceMode.Calamity && !ChrysosProgression.IsCalamityLoaded)
            return calamityTable[
                Math.Clamp(
                    MapVanillaToCalamityStageIndex(ChrysosProgression.VanillaStage),
                    0,
                    calamityTable.Length - 1
                )
            ];

        return ChrysosProgression.GetProgressionValue(vanillaTable, calamityTable);
    }

    public static int GetScaledBaseDamage() =>
        GetProfileProgressionValue(
            WeepBalance.VanillaBaseDamageTable,
            WeepBalance.CalamityBaseDamageTable
        );

    public static int GetScaledBonusCrit() =>
        GetProfileProgressionValue(
            WeepBalance.VanillaBonusCritTable,
            WeepBalance.CalamityBonusCritTable
        );

    public static string ProgressionStageName
    {
        get
        {
            if (WeepCompatibility.IsCalamityBalanceActive && ChrysosProgression.IsCalamityLoaded)
            {
                return ChrysosProgression.CalamityStage switch
                {
                    ChrysosCalamityStage.PreBoss => "Pre-Boss",
                    ChrysosCalamityStage.PostDesertScourge => "Post-Desert Scourge",
                    ChrysosCalamityStage.PostEoC => "Post-Eye of Cthulhu",
                    ChrysosCalamityStage.PostEvilBoss => "Post-Evil Boss",
                    ChrysosCalamityStage.PostCalamityEvil => "Post-Calamity Evil",
                    ChrysosCalamityStage.PostSkeletron => "Post-Skeletron",
                    ChrysosCalamityStage.PostWallOfFlesh => "Hardmode",
                    ChrysosCalamityStage.PostMech1 => "Post-1st Mech",
                    ChrysosCalamityStage.PostMech2 => "Post-2nd Mech",
                    ChrysosCalamityStage.PostAllMechs => "Post-All Mechs",
                    ChrysosCalamityStage.PostPlantera => "Post-Plantera",
                    ChrysosCalamityStage.PostGolem => "Post-Golem",
                    ChrysosCalamityStage.PostPlaguebringer => "Post-Plaguebringer",
                    ChrysosCalamityStage.PostCultist => "Post-Cultist",
                    ChrysosCalamityStage.PostMoonLord => "Post-Moon Lord",
                    ChrysosCalamityStage.PostProvidence => "Post-Providence",
                    ChrysosCalamityStage.PostPolterghast => "Post-Polterghast",
                    ChrysosCalamityStage.PostDoG => "Post-Devourer of Gods",
                    ChrysosCalamityStage.PostYharon => "Post-Yharon",
                    ChrysosCalamityStage.PostCalamitas => "Post-Calamitas",
                    ChrysosCalamityStage.PostExoMechs => "Post-Exo Mechs",
                    _ => "Endgame",
                };
            }

            return ChrysosProgression.VanillaStage switch
            {
                ChrysosVanillaStage.PreBoss => "Pre-Boss",
                ChrysosVanillaStage.PostKingSlime => "Post-King Slime",
                ChrysosVanillaStage.PostEoC => "Post-Eye of Cthulhu",
                ChrysosVanillaStage.PostEvilBoss => "Post-Evil Boss",
                ChrysosVanillaStage.PostQueenBee => "Post-Queen Bee",
                ChrysosVanillaStage.PostSkeletron => "Post-Skeletron",
                ChrysosVanillaStage.PostWallOfFlesh => "Hardmode",
                ChrysosVanillaStage.PostQueenSlime => "Post-Queen Slime",
                ChrysosVanillaStage.PostMech1 => "Post-1st Mech",
                ChrysosVanillaStage.PostMech2 => "Post-2nd Mech",
                ChrysosVanillaStage.PostAllMechs => "Post-All Mechs",
                ChrysosVanillaStage.PostPlantera => "Post-Plantera",
                ChrysosVanillaStage.PostGolem => "Post-Golem",
                ChrysosVanillaStage.PostFishron => "Post-Duke Fishron",
                ChrysosVanillaStage.PostEmpress => "Post-Empress of Light",
                ChrysosVanillaStage.PostCultist => "Post-Cultist",
                _ => "Post-Moon Lord",
            };
        }
    }
}
