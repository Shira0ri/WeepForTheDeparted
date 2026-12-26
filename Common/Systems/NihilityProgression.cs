using System;
using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common.Systems;

/// <summary>
/// Progression bridge between ChrysosLib's global stage tracker and WeepForTheDeparted's
/// weapon scaling, Ascension Traces (A2/A4/A6), Eidolons (E1-E6 + EX), and 15 Nihility Inscriptions.
/// </summary>
public static class NihilityProgression
{
    public const string AcheronHeirKey = "Acheron";

    public static bool IsAscensionUnlocked(int index) =>
        index switch
        {
            0 => ChrysosLedgerSystem.IsA2Unlocked,
            1 => ChrysosLedgerSystem.IsA4Unlocked,
            2 => ChrysosLedgerSystem.IsA6Unlocked,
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
            return ChrysosLedgerSystem.IsCalamityLoaded
                ? IsCharmUnlockedForCalamityStage(charmId, ChrysosLedgerSystem.CalamityStage)
                : IsCharmUnlockedForStage(charmId, ChrysosLedgerSystem.VanillaStage);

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
            0 => ChrysosLedgerSystem.IsE1Unlocked,
            1 => ChrysosLedgerSystem.IsE2Unlocked,
            2 => ChrysosLedgerSystem.IsE3Unlocked,
            3 => ChrysosLedgerSystem.IsE4Unlocked,
            4 => ChrysosLedgerSystem.IsE5Unlocked,
            5 => ChrysosLedgerSystem.IsE6Unlocked,
            6 => ChrysosLedgerSystem.IsPostMoonLordUnlocked,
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
            return ChrysosLedgerSystem.GetProgressionValue(vanillaTable, ReadOnlySpan<int>.Empty);

        if (mode == WeepBalanceMode.Calamity && !ChrysosLedgerSystem.IsCalamityLoaded)
            return calamityTable[
                Math.Clamp(
                    MapVanillaToCalamityStageIndex(ChrysosLedgerSystem.VanillaStage),
                    0,
                    calamityTable.Length - 1
                )
            ];

        return ChrysosLedgerSystem.GetProgressionValue(vanillaTable, calamityTable);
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
            if (WeepCompatibility.IsCalamityBalanceActive && ChrysosLedgerSystem.IsCalamityLoaded)
            {
                return ChrysosLedgerSystem.CalamityStage switch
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

            return ChrysosLedgerSystem.VanillaStage switch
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
