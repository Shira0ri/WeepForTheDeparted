using System;
using System.Collections.Generic;
using System.Linq;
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
        ChrysosCalamityStage[] calamityStages = Enum.GetValues<ChrysosCalamityStage>()
            .OrderBy(static s => (int)s)
            .ToArray();
        ChrysosCalamityStage maxCalamityStage = calamityStages[^1];

        foreach (string charmKey in AcheronCharmsCatalog.AllCharms.Select(static c => c.Key))
        {
            ChrysosVanillaStage req = NihilityProgression.GetCharmRequiredStage(charmKey);
            Check(
                (int)req != int.MaxValue && Enum.IsDefined(req),
                $"Charm '{charmKey}' has undefined required stage {req}."
            );
            Check(
                NihilityProgression.IsCharmUnlockedForStage(charmKey, req)
                    && NihilityProgression.IsCharmUnlockedForStage(
                        charmKey,
                        ChrysosVanillaStage.PostMoonLord
                    ),
                $"Charm '{charmKey}' must unlock at {req} and PostMoonLord."
            );
            if (req > ChrysosVanillaStage.PreBoss)
            {
                Check(
                    !NihilityProgression.IsCharmUnlockedForStage(
                        charmKey,
                        (ChrysosVanillaStage)((int)req - 1)
                    ),
                    $"Charm '{charmKey}' unlocked before required stage {req}."
                );
            }

            Check(
                NihilityProgression.IsCharmUnlockedForStage(
                    charmKey,
                    ChrysosVanillaStage.PreBoss,
                    unlockAll: true
                )
                    && NihilityProgression.IsCharmUnlockedForCalamityStage(
                        charmKey,
                        ChrysosCalamityStage.PreBoss,
                        unlockAll: true
                    ),
                $"unlockAll must bypass stage thresholds for '{charmKey}'."
            );

            bool unlockedYet = false;
            foreach (ChrysosCalamityStage calStage in calamityStages)
            {
                bool unlocked = NihilityProgression.IsCharmUnlockedForCalamityStage(
                    charmKey,
                    calStage
                );
                if (unlockedYet)
                {
                    Check(
                        unlocked,
                        $"Calamity unlock curve regressed for '{charmKey}' at {calStage}."
                    );
                }

                unlockedYet = unlocked;
            }

            Check(
                unlockedYet,
                $"Charm '{charmKey}' must be unlocked at max Calamity stage {maxCalamityStage}."
            );
        }

        string[] retiredOrUnknown = ["RedOni", "AbyssGrip", "ThunderCore", "__UnknownCharm__"];
        foreach (string id in retiredOrUnknown)
        {
            Check(
                !NihilityProgression.IsCharmUnlockedForStage(id, ChrysosVanillaStage.PostMoonLord)
                    && !NihilityProgression.IsCharmUnlockedForCalamityStage(id, maxCalamityStage),
                $"Retired/unknown charm '{id}' must stay locked when unlockAll is false."
            );
        }

        Check(
            NihilityProgression.IsCharmUnlockedForStage(string.Empty, ChrysosVanillaStage.PreBoss)
                && NihilityProgression.IsCharmUnlockedForCalamityStage(
                    string.Empty,
                    ChrysosCalamityStage.PreBoss
                ),
            "Empty charm ID must always be unlocked."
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

        string slot0 = AcheronCharmsCatalog.AllCharms.First(static c => c.Slot == 0).Key;
        string slot1 = AcheronCharmsCatalog.AllCharms.First(static c => c.Slot == 1).Key;
        string slot2 = AcheronCharmsCatalog.AllCharms.First(static c => c.Slot == 2).Key;
        var keptTag = new TagCompound
        {
            ["EquippedCharms"] = new List<string> { slot0, slot1, slot2 },
        };
        migrated.LoadData(keptTag);
        Check(
            string.Equals(migrated.EquippedCharms[0], slot0, StringComparison.Ordinal)
                && string.Equals(migrated.EquippedCharms[1], slot1, StringComparison.Ordinal)
                && string.Equals(migrated.EquippedCharms[2], slot2, StringComparison.Ordinal),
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
