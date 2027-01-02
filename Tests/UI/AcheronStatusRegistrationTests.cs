using System;
using System.Collections.Generic;
using ChrysosLib;
using Terraria;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI;

namespace WeepForTheDeparted.Tests;

internal static class AcheronStatusRegistrationTests
{
    private static readonly AcheronStatusRegistration.StatusBuffTypes TestBuffTypes = new(
        AbyssGrip: 9001,
        WitheredRiver: 9002,
        NihilityDomain: 9003,
        MirageFizzle: 9004,
        ShadowCrucible: 9005
    );

    internal static void Run()
    {
        VerifyRegistrationMetadata();
        VerifyNullAndFreshNpcSafety();
        VerifySummaryAndDisplayNameAccuracy();
        VerifyTimedReadingHelpersAndSegments();
        VerifyUnloadCleansRegistry();
    }

    private static void VerifyRegistrationMetadata()
    {
        AcheronStatusRegistration.Unload();
        try
        {
            AcheronStatusRegistration.RegisterAllForTest(TestBuffTypes);

            IReadOnlyList<ChrysosEnemyStatusDescriptor> heirEntries =
                ChrysosStatusRegistry.GetDescriptorsForHeir(NihilityProgression.AcheronHeirKey);
            Check(
                heirEntries.Count == 9,
                $"Expected 9 registered statuses for Acheron, found {heirEntries.Count}."
            );

            int debuffCount = 0;
            int markCount = 0;
            bool sawCrimsonKnot = false;

            for (int i = 0; i < AcheronStatusRegistration.AllIds.Length; i++)
            {
                string id = AcheronStatusRegistration.AllIds[i];
                Check(
                    ChrysosStatusRegistry.TryGetById(id, out ChrysosEnemyStatusDescriptor? desc)
                        && desc is not null,
                    $"Missing registered status descriptor '{id}'."
                );
                Check(
                    string.Equals(
                        desc!.HeirKey,
                        NihilityProgression.AcheronHeirKey,
                        StringComparison.Ordinal
                    ),
                    $"Descriptor '{id}' has wrong HeirKey '{desc.HeirKey}'."
                );
                Check(
                    desc.CalamityCategory == ChrysosCalamityCategory.None,
                    $"Descriptor '{id}' must have CalamityCategory.None."
                );
                Check(
                    !desc.RegisterCalamityDotScaling,
                    $"Descriptor '{id}' must have RegisterCalamityDotScaling == false."
                );

                if (desc.Group == ChrysosStatusGroup.Debuff)
                {
                    debuffCount++;
                    Check(desc.BuffType > 0, $"Debuff '{id}' must bind a positive BuffType.");
                    Check(
                        ChrysosStatusRegistry.TryGetByBuffType(desc.BuffType, out var byBuff)
                            && ReferenceEquals(byBuff, desc),
                        $"Debuff '{id}' failed reverse lookup by BuffType {desc.BuffType}."
                    );
                    if (
                        string.Equals(
                            id,
                            AcheronStatusRegistration.WitheredRiverId,
                            StringComparison.Ordinal
                        )
                    )
                    {
                        Check(
                            desc.ReadCustomState is not null,
                            "WitheredRiver descriptor must provide ReadCustomState for fallback timer."
                        );
                    }
                }
                else
                {
                    markCount++;
                    Check(desc.BuffType == 0, $"Custom mark '{id}' must have BuffType == 0.");
                    Check(
                        desc.ReadCustomState is not null,
                        $"Custom mark '{id}' must provide ReadCustomState."
                    );
                }

                if (
                    string.Equals(
                        id,
                        AcheronStatusRegistration.CrimsonKnotId,
                        StringComparison.Ordinal
                    )
                )
                {
                    sawCrimsonKnot = true;
                    Check(desc.Unremovable, "CrimsonKnot must have Unremovable == true.");
                }
            }

            Check(debuffCount == 5, $"Expected 5 debuffs, found {debuffCount}.");
            Check(markCount == 4, $"Expected 4 custom marks, found {markCount}.");
            Check(sawCrimsonKnot, "CrimsonKnot descriptor not checked.");
        }
        finally
        {
            AcheronStatusRegistration.Unload();
        }
    }

    private static void VerifyNullAndFreshNpcSafety()
    {
        AcheronStatusRegistration.Unload();
        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            AcheronStatusRegistration.RegisterAllForTest(TestBuffTypes);

            var inactiveNpc = new NPC { active = false };
            var activeFreshNpc = new NPC { active = true };
            NPC?[] targets = [null, inactiveNpc, activeFreshNpc];

            for (int i = 0; i < AcheronStatusRegistration.AllIds.Length; i++)
            {
                string id = AcheronStatusRegistration.AllIds[i];
                Check(
                    ChrysosStatusRegistry.TryGetById(id, out ChrysosEnemyStatusDescriptor? desc)
                        && desc is not null,
                    $"Missing descriptor '{id}' during null-safety check."
                );

                string displayName = desc!.GetDisplayName!();
                Check(
                    !string.IsNullOrWhiteSpace(displayName),
                    $"Descriptor '{id}' returned empty display name."
                );

                if (desc.GetIconTexture is not null)
                {
                    Check(
                        desc.GetIconTexture() is null,
                        $"Descriptor '{id}' icon must be null on dedicated server / headless."
                    );
                }

                for (int t = 0; t < targets.Length; t++)
                {
                    NPC? target = targets[t];
                    ChrysosCustomStatusReading reading =
                        desc.ReadCustomState is not null && target is not null
                            ? desc.ReadCustomState(target)
                            : default;
                    if (target is null || !target.active)
                    {
                        Check(
                            !reading.Active,
                            $"Descriptor '{id}' reported active on null/inactive NPC."
                        );
                    }

                    string summary = desc.GetEffectSummary!(target, reading);
                    Check(
                        !string.IsNullOrWhiteSpace(summary),
                        $"Descriptor '{id}' returned empty effect summary."
                    );
                }
            }
        }
        finally
        {
            Main.dedServ = prevDedServ;
            AcheronStatusRegistration.Unload();
        }
    }

    private static void VerifySummaryAndDisplayNameAccuracy()
    {
        AcheronStatusRegistration.Unload();
        try
        {
            AcheronStatusRegistration.RegisterAllForTest(TestBuffTypes);

            Check(
                ChrysosStatusRegistry.TryGetById(
                    AcheronStatusRegistration.AbyssGripId,
                    out var abyss
                ) && abyss is not null,
                "Missing AbyssGrip descriptor."
            );
            string abyssName = abyss!.GetDisplayName!();
            Check(
                string.Equals(abyssName, "The Abyss", StringComparison.Ordinal),
                $"Expected AbyssGrip display name 'The Abyss', got '{abyssName}'."
            );

            string crucibleZero = AcheronStatusSummaries.FormatShadowCrucibleSummary(overlap: 0);
            Check(
                crucibleZero.StartsWith("Void Affliction · 1x DoT amp;", StringComparison.Ordinal),
                $"ShadowCrucible summary at overlap 0 must report Void Affliction · 1x DoT amp, got '{crucibleZero}'."
            );
            string crucibleOne = AcheronStatusSummaries.FormatShadowCrucibleSummary(overlap: 1);
            Check(
                crucibleOne.StartsWith(
                    "Void Affliction · 1.75x DoT amp;",
                    StringComparison.Ordinal
                ),
                $"ShadowCrucible summary at overlap 1 must report Void Affliction · 1.75x DoT amp, got '{crucibleOne}'."
            );

            string mirage = AcheronStatusSummaries.GetMirageFizzleSummary(null, default);
            Check(
                mirage.Contains("Up to +", StringComparison.Ordinal)
                    && mirage.Contains("Final Melee DMG", StringComparison.Ordinal)
                    && mirage.Contains("close proximity", StringComparison.Ordinal),
                $"MirageFizzle summary missing proximity/Final Melee DMG wording: '{mirage}'."
            );

            string withered = AcheronStatusSummaries.GetWitheredRiverSummary(null, default);
            Check(
                withered.StartsWith("Void Affliction ·", StringComparison.Ordinal)
                    && withered.Contains("Incoming Naught hits", StringComparison.Ordinal)
                    && withered.Contains("DR Bypass", StringComparison.Ordinal)
                    && withered.Contains("cap", StringComparison.Ordinal)
                    && !withered.Contains("armor-pen fallback", StringComparison.Ordinal)
                    && !withered.Contains("Proportional", StringComparison.Ordinal),
                $"WitheredRiver summary missing Void Affliction / Naught-only DR Bypass wording: '{withered}'."
            );

            string abyssSummary = AcheronStatusSummaries.GetAbyssGripSummary(null, default);
            Check(
                abyssSummary.StartsWith("Void Affliction ·", StringComparison.Ordinal),
                $"AbyssGrip summary must start with Void Affliction label: '{abyssSummary}'."
            );

            string domainSummary = AcheronStatusSummaries.GetNihilityDomainSummary(null, default);
            Check(
                domainSummary.StartsWith("Void Affliction ·", StringComparison.Ordinal),
                $"NihilityDomain summary must start with Void Affliction label: '{domainSummary}'."
            );
        }
        finally
        {
            AcheronStatusRegistration.Unload();
        }
    }

    private static void VerifyTimedReadingHelpersAndSegments()
    {
        ChrysosCustomStatusReading wrFallback = AcheronStatusRegistration.BuildWitheredRiverReading(
            buffRemainingTicks: 0,
            fallbackTimerTicks: 120
        );
        Check(
            wrFallback.Active
                && wrFallback.RemainingTicks == 120
                && wrFallback.MaxTicks
                    == AcheronStatusRegistration.DefaultWitheredRiverDurationTicks
                && wrFallback.MaxTicks >= wrFallback.RemainingTicks,
            "WitheredRiver reading must honor fallback timer and keep MaxTicks >= default duration."
        );

        ChrysosCustomStatusReading wrExtended = AcheronStatusRegistration.BuildWitheredRiverReading(
            buffRemainingTicks: 0,
            fallbackTimerTicks: 540
        );
        Check(
            wrExtended.Active && wrExtended.RemainingTicks == 540 && wrExtended.MaxTicks == 540,
            "WitheredRiver reading must expand MaxTicks when remaining exceeds default duration."
        );

        ChrysosCustomStatusReading wrEmpty = AcheronStatusRegistration.BuildWitheredRiverReading(
            buffRemainingTicks: 0,
            fallbackTimerTicks: 0
        );
        Check(
            !wrEmpty.Active && wrEmpty.RemainingTicks == 0 && wrEmpty.MaxTicks == 0,
            "WitheredRiver reading must be inactive with zero MaxTicks when both timers are 0."
        );

        ChrysosCustomStatusReading cbDraining = AcheronStatusRegistration.BuildCrucibleBrandReading(
            overlapCount: 1,
            remainingTicks: 180,
            activeOverride: false
        );
        Check(
            cbDraining.Active
                && cbDraining.RemainingTicks == 180
                && cbDraining.MaxTicks == AcheronStatusRegistration.DefaultCrucibleDurationTicks
                && cbDraining.MaxTicks > cbDraining.RemainingTicks,
            "CrucibleBrand reading must use DefaultCrucibleDurationTicks as MaxTicks floor."
        );

        ChrysosCustomStatusReading cbExpired = AcheronStatusRegistration.BuildCrucibleBrandReading(
            overlapCount: 0,
            remainingTicks: 0,
            activeOverride: false
        );
        Check(
            !cbExpired.Active && cbExpired.RemainingTicks == 0 && cbExpired.MaxTicks == 0,
            "CrucibleBrand reading must report MaxTicks == 0 when remainingTicks == 0."
        );

        ChrysosCustomStatusReading cbMpActive = AcheronStatusRegistration.BuildCrucibleBrandReading(
            overlapCount: 0,
            remainingTicks: 90,
            activeOverride: AcheronStatusRegistration.IsCrucibleBrandServerActive(
                isAuthority: false,
                chargeRatio: 0f,
                accumulatedDot: 0f,
                exposedThisCycle: false
            )
        );
        Check(
            cbMpActive.Active
                && cbMpActive.RemainingTicks == 90
                && cbMpActive.MaxTicks == AcheronStatusRegistration.DefaultCrucibleDurationTicks,
            "CrucibleBrand must stay active on MP clients when ShadowCrucible buff remains."
        );

        Check(
            !AcheronStatusRegistration.IsCrucibleBrandServerActive(
                isAuthority: false,
                chargeRatio: 0f,
                accumulatedDot: 50f,
                exposedThisCycle: true
            ),
            "CrucibleBrand must not rely on unsynced server-only fields on MP clients."
        );

        VerifyWormSegmentMaxBuffRead();
    }

    private static void VerifyWormSegmentMaxBuffRead()
    {
        NPC[]? prevNpcs = Main.npc;
        try
        {
            var npcs = new NPC[Main.maxNPCs];
            for (int i = 0; i < npcs.Length; i++)
                npcs[i] = new NPC { whoAmI = i };

            npcs[10].active = true;
            npcs[10].realLife = -1;
            npcs[10].buffType[0] = TestBuffTypes.ShadowCrucible;
            npcs[10].buffTime[0] = 90;

            npcs[11].active = true;
            npcs[11].realLife = 10;
            npcs[11].buffType[0] = TestBuffTypes.ShadowCrucible;
            npcs[11].buffTime[0] = 275;

            Main.npc = npcs;

            int fromHead = AcheronStatusRegistration.ReadMaxSegmentBuffRemaining(
                npcs[10],
                TestBuffTypes.ShadowCrucible
            );
            int fromSegment = AcheronStatusRegistration.ReadMaxSegmentBuffRemaining(
                npcs[11],
                TestBuffTypes.ShadowCrucible
            );
            Check(
                fromHead == 275 && fromSegment == 275,
                $"Expected worm max buff time 275 from head/segment, got {fromHead}/{fromSegment}."
            );
        }
        finally
        {
            Main.npc = prevNpcs;
        }
    }

    private static void VerifyUnloadCleansRegistry()
    {
        AcheronStatusRegistration.RegisterAllForTest(TestBuffTypes);
        AcheronStatusRegistration.Unload();

        for (int i = 0; i < AcheronStatusRegistration.AllIds.Length; i++)
        {
            string id = AcheronStatusRegistration.AllIds[i];
            Check(
                !ChrysosStatusRegistry.TryGetById(id, out _),
                $"Descriptor '{id}' leaked after Unload()."
            );
        }

        IReadOnlyList<ChrysosEnemyStatusDescriptor> remaining =
            ChrysosStatusRegistry.GetDescriptorsForHeir(NihilityProgression.AcheronHeirKey);
        Check(
            remaining.Count == 0,
            $"Expected 0 descriptors after Unload(), found {remaining.Count}."
        );
        Check(
            !ChrysosStatusRegistry.TryGetByBuffType(TestBuffTypes.AbyssGrip, out _)
                && !ChrysosStatusRegistry.TryGetByBuffType(TestBuffTypes.WitheredRiver, out _)
                && !ChrysosStatusRegistry.TryGetByBuffType(TestBuffTypes.NihilityDomain, out _)
                && !ChrysosStatusRegistry.TryGetByBuffType(TestBuffTypes.MirageFizzle, out _)
                && !ChrysosStatusRegistry.TryGetByBuffType(TestBuffTypes.ShadowCrucible, out _),
            "One or more buff-type reverse mappings leaked after Unload()."
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
