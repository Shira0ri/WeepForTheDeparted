using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI;

namespace WeepForTheDeparted.Tests;

internal static class Phase2AuditFixTests
{
    internal static void Run()
    {
        CheckDebuffPropagationFilter();
        CheckCharmStageThresholdUnlocks();
        CheckAllySynergyRoutingAndFallback();
        CheckUltGlowMaxAlphaClamped();
    }

    private static void CheckDebuffPropagationFilter()
    {
        const int testMarkerId = 9001;
        try
        {
            Check(
                !CrimsonKnotSystem.ShouldPropagateDebuff(24, 1, true, false, false)
                    && !CrimsonKnotSystem.ShouldPropagateDebuff(24, 2, true, false, false),
                "<= 2-tick marker debuffs must be skipped."
            );
            Check(
                CrimsonKnotSystem.ShouldPropagateDebuff(24, 3, true, false, false),
                "3-tick non-internal combat debuff should propagate."
            );
            Check(
                !CrimsonKnotSystem.ShouldPropagateDebuff(24, 60, true, true, false),
                "internal Weep debuff must be skipped."
            );
            Check(
                !CrimsonKnotSystem.ShouldPropagateDebuff(24, 60, true, false, true),
                "already-shared debuff must be skipped."
            );

            CrimsonKnotSystem.RegisterNonCombatMarkerDebuff(testMarkerId);
            Check(
                !CrimsonKnotSystem.ShouldPropagateDebuff(testMarkerId, 120, true, false, false),
                "denylisted marker debuff must be skipped."
            );
            CrimsonKnotSystem.UnregisterNonCombatMarkerDebuff(testMarkerId);
            Check(
                CrimsonKnotSystem.ShouldPropagateDebuff(testMarkerId, 120, true, false, false),
                "unregistered debuff should propagate again."
            );
        }
        finally
        {
            CrimsonKnotSystem.UnregisterNonCombatMarkerDebuff(testMarkerId);
        }
    }

    private static void CheckCharmStageThresholdUnlocks()
    {
        Check(
            !NihilityProgression.IsCharmUnlockedForStage("RedOni", ChrysosVanillaStage.PostMoonLord)
                && !NihilityProgression.IsCharmUnlockedForStage(
                    "AbyssGrip",
                    ChrysosVanillaStage.PostMoonLord
                )
                && !NihilityProgression.IsCharmUnlockedForStage(
                    "ThunderCore",
                    ChrysosVanillaStage.PostMoonLord
                )
                && !NihilityProgression.IsCharmUnlockedForStage(
                    "NamelessDecoy",
                    ChrysosVanillaStage.PreBoss
                )
                && NihilityProgression.IsCharmUnlockedForStage(
                    "NamelessDecoy",
                    ChrysosVanillaStage.PostKingSlime
                )
                && !NihilityProgression.IsCharmUnlockedForStage(
                    "MirageWeft",
                    ChrysosVanillaStage.PostWallOfFlesh
                ),
            "PreBoss/early-HM charm unlock thresholds mismatch."
        );

        Check(
            NihilityProgression.IsCharmUnlockedForStage("MirageWeft", ChrysosVanillaStage.PostMech1)
                && !NihilityProgression.IsCharmUnlockedForStage(
                    "ShadowMarionette",
                    ChrysosVanillaStage.PostMech1
                )
                && NihilityProgression.IsCharmUnlockedForStage(
                    "ShadowMarionette",
                    ChrysosVanillaStage.PostMech2
                )
                && NihilityProgression.IsCharmUnlockedForStage(
                    "KarmaSever",
                    ChrysosVanillaStage.PostAllMechs
                )
                && !NihilityProgression.IsCharmUnlockedForStage(
                    "Rainleaf",
                    ChrysosVanillaStage.PostAllMechs
                ),
            "Mech tier mid-game stage override thresholds mismatch."
        );
        Check(
            NihilityProgression.IsCharmUnlockedForCalamityStage(
                "VoidHorizon",
                ChrysosCalamityStage.PostWallOfFlesh
            )
                && !NihilityProgression.IsCharmUnlockedForCalamityStage(
                    "VoidHorizon",
                    ChrysosCalamityStage.PostSkeletron
                )
                && !NihilityProgression.IsCharmUnlockedForCalamityStage(
                    "MirageWeft",
                    ChrysosCalamityStage.PostWallOfFlesh
                ),
            "VoidHorizon Calamity override should unlock at PostWallOfFlesh (pre-Mech1)."
        );
        Check(
            NihilityProgression.IsCharmUnlockedForStage(
                "SynchronizedExecution",
                ChrysosVanillaStage.PreBoss,
                unlockAll: true
            ),
            "unlockAll config must bypass stage threshold."
        );
        CheckRetiredStarterCharmMigration();
    }

    private static void CheckRetiredStarterCharmMigration()
    {
        // Retired starter charms migrate cleanly to empty inscription slots on LoadData.
        var migrated = new NaughtPlayer();
        var legacyTag = new TagCompound
        {
            ["EquippedCharms"] = new List<string> { "RedOni", "AbyssGrip", "ThunderCore" },
        };
        migrated.LoadData(legacyTag);
        Check(
            string.IsNullOrEmpty(migrated.EquippedCharms[0])
                && string.IsNullOrEmpty(migrated.EquippedCharms[1])
                && string.IsNullOrEmpty(migrated.EquippedCharms[2]),
            "Retired base-kit charms must clear to empty inscription slots on LoadData."
        );

        var keptTag = new TagCompound
        {
            ["EquippedCharms"] = new List<string> { "NamelessDecoy", "BloodLotus", "KarmaSever" },
        };
        migrated.LoadData(keptTag);
        Check(
            string.Equals(migrated.EquippedCharms[0], "NamelessDecoy", StringComparison.Ordinal)
                && string.Equals(migrated.EquippedCharms[1], "BloodLotus", StringComparison.Ordinal)
                && string.Equals(
                    migrated.EquippedCharms[2],
                    "KarmaSever",
                    StringComparison.Ordinal
                ),
            "Valid equipped inscriptions must round-trip across LoadData."
        );
    }

    private static void CheckAllySynergyRoutingAndFallback()
    {
        var player = new Player();
        var npc = new NPC();
        var sharedBonus = new ChrysosAllyDomainBonuses(0.15f, 0.25f, 0.10f, true);
        var legacyBonus = new ChrysosAllyDomainBonuses(0.05f, 0.05f, 0.02f, false);

        CheckAllySynergyFallback(player, npc, legacyBonus);
        CheckAllySynergyPriority(player, npc, sharedBonus, legacyBonus);
    }

    private static void CheckAllySynergyFallback(
        Player player,
        NPC npc,
        ChrysosAllyDomainBonuses legacyBonus
    )
    {
        bool legacyCalled = false;
        var fallbackRes = LegacyBladeCompatBridge.ResolveDomainBonuses(player, _ =>
        {
            legacyCalled = true;
            return legacyBonus;
        });
        Check(
            legacyCalled && fallbackRes == legacyBonus,
            "Domain bonus did not fall back when ChrysosAllySynergy returned None."
        );

        legacyCalled = false;
        float? peelFallback = LegacyBladeCompatBridge.ResolveIncomingPeel(npc, _ =>
        {
            legacyCalled = true;
            return 0.07f;
        });
        Check(
            legacyCalled
                && peelFallback.HasValue
                && MathF.Abs(peelFallback.Value - 0.07f) < 0.0001f,
            "Incoming peel did not fall back when ChrysosAllySynergy returned null."
        );
    }

    private static void CheckAllySynergyPriority(
        Player player,
        NPC npc,
        ChrysosAllyDomainBonuses sharedBonus,
        ChrysosAllyDomainBonuses legacyBonus
    )
    {
        int notifiedCastId = -1;
        const int sharedDebuffId = 7777;
        Func<Player, ChrysosAllyDomainBonuses> bonusProvider = _ => sharedBonus;
        Func<NPC, float?> peelConsumer = _ => 0.22f;
        Action<Player, Vector2, int> ultListener = (_, _, id) => notifiedCastId = id;

        try
        {
            ChrysosAllySynergy.RegisterDomainBonusProvider(bonusProvider);
            ChrysosAllySynergy.RegisterIncomingPeelConsumer(peelConsumer);
            ChrysosAllySynergy.RegisterAllyUltCastListener(ultListener);
            ChrysosAllySynergy.RegisterSharedDebuff(sharedDebuffId);

            bool legacyCalled = false;
            var synergyRes = LegacyBladeCompatBridge.ResolveDomainBonuses(player, _ =>
            {
                legacyCalled = true;
                return legacyBonus;
            });
            Check(
                !legacyCalled && synergyRes == sharedBonus,
                "Domain bonus did not prefer ChrysosAllySynergy over legacy fallback."
            );

            legacyCalled = false;
            float? peelSynergy = LegacyBladeCompatBridge.ResolveIncomingPeel(npc, _ =>
            {
                legacyCalled = true;
                return 0.07f;
            });
            Check(
                !legacyCalled
                    && peelSynergy.HasValue
                    && MathF.Abs(peelSynergy.Value - 0.22f) < 0.0001f,
                "Incoming peel did not prefer ChrysosAllySynergy over legacy fallback."
            );

            LegacyBladeCompatBridge.DispatchAllyUltCast(
                player,
                new Vector2(12f, 34f),
                42,
                (_, _, _) => legacyCalled = true
            );
            Check(
                !legacyCalled && notifiedCastId == 42,
                "Ally ult cast notification missed ChrysosAllySynergy or double-called legacy."
            );
            Check(
                LegacyBladeCompatBridge.IsSharedDebuff(sharedDebuffId),
                "Shared debuff lookup missed ChrysosAllySynergy registration."
            );
            npc.buffType[0] = sharedDebuffId;
            npc.buffTime[0] = 60;
            Check(
                LegacyBladeCompatBridge.HasSharedDebuff(npc),
                "NPC shared debuff scan missed ChrysosAllySynergy registration."
            );
        }
        finally
        {
            ChrysosAllySynergy.UnregisterDomainBonusProvider(bonusProvider);
            ChrysosAllySynergy.UnregisterIncomingPeelConsumer(peelConsumer);
            ChrysosAllySynergy.UnregisterAllyUltCastListener(ultListener);
            ChrysosAllySynergy.UnregisterSharedDebuff(sharedDebuffId);
        }

        CheckRegisteredEmptySuppressesLegacyFallback(player, npc, legacyBonus);
    }

    private static void CheckRegisteredEmptySuppressesLegacyFallback(
        Player player,
        NPC npc,
        ChrysosAllyDomainBonuses legacyBonus
    )
    {
        Func<Player, ChrysosAllyDomainBonuses> emptyBonusProvider = _ =>
            ChrysosAllyDomainBonuses.None;
        Func<NPC, float?> nullPeelConsumer = _ => null;
        try
        {
            ChrysosAllySynergy.RegisterDomainBonusProvider(emptyBonusProvider);
            ChrysosAllySynergy.RegisterIncomingPeelConsumer(nullPeelConsumer);
            bool fallbackInvoked = false;
            var res = LegacyBladeCompatBridge.ResolveDomainBonuses(player, _ =>
            {
                fallbackInvoked = true;
                return legacyBonus;
            });
            Check(
                res == ChrysosAllyDomainBonuses.None && !fallbackInvoked,
                "Registered None domain bonus provider must suppress legacy fallback."
            );
            float? peel = LegacyBladeCompatBridge.ResolveIncomingPeel(npc, _ =>
            {
                fallbackInvoked = true;
                return 0.09f;
            });
            Check(
                peel is null && !fallbackInvoked,
                "Registered null peel consumer must suppress legacy fallback."
            );
        }
        finally
        {
            ChrysosAllySynergy.UnregisterDomainBonusProvider(emptyBonusProvider);
            ChrysosAllySynergy.UnregisterIncomingPeelConsumer(nullPeelConsumer);
        }
    }

    private static void CheckUltGlowMaxAlphaClamped()
    {
        Check(
            AcheronUltOrbTuning.UltGlowMaxAlpha <= 1.0f
                && AcheronUltOrbTuning.ReadyGlowMaxAlpha <= 1.0f,
            "Ult orb glow max alpha must stay <= 1.0f."
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
