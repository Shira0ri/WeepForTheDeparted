using System;
using System.Collections.Generic;
using System.IO;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI;

namespace WeepForTheDeparted.Tests;

public static class AcheronUiTests
{
    public static void Run()
    {
        TestTabLayout();
        TestCatalogInvariants();
        TestUltOrbAnimation();
        TestTruncateAndSafeArray();
        TestInspectorHoverPreviewScroll();
        TestLiveLocalizationResolvers();
        TestNihilityLedgerWeaponOnlyLocalization();
    }

    private static void TestTabLayout()
    {
        var wide = new AcheronCharmsTab.TabLayout(new Rectangle(10, 20, 1000, 600));
        Check(wide.Columns == 2 && wide.CardWidth > 0);
        Check(wide.GridViewport.Width > 0 && wide.GridViewport.Height > 0);
        Check(wide.InspectorBody.Width > 0 && wide.InspectorBody.Height > 0);
        Rectangle s0 = wide.GetSocketRect(0);
        Rectangle s2 = wide.GetSocketRect(2);
        Check(s0.Left == wide.SocketBar.Left && s2.Right == wide.SocketBar.Right);
        Check(s0.Contains(wide.GetSocketClearRect(0)));
        Check(!wide.GetCardRect(0, 0f).Intersects(wide.GetCardRect(1, 0f)));
        Check(wide.ComputeGridContentHeight(0) == 0);
        Check(wide.ComputeGridContentHeight(1) > 0);
        Check(wide.ComputeGridContentHeight(6) > wide.ComputeGridContentHeight(1));

        var narrow = new AcheronCharmsTab.TabLayout(new Rectangle(0, 0, 300, 400));
        Check(narrow.Columns == 1 && narrow.CardWidth >= 0);

        var empty = new AcheronCharmsTab.TabLayout(new Rectangle(0, 0, 0, 0));
        Check(empty.GridViewport.Width == 0 && empty.InspectorBody.Height == 0);
        Check(empty.GetSocketClearRect(0) == Rectangle.Empty);
    }

    private static void TestCatalogInvariants()
    {
        AcheronCharmDef[] all = AcheronCharmsCatalog.AllCharms;
        Check(all.Length == 15);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int[] counts = new int[3];
        foreach (AcheronCharmDef charm in all)
        {
            Check(!string.IsNullOrEmpty(charm.Key) && seen.Add(charm.Key));
            Check((uint)charm.Slot < 3);
            counts[charm.Slot]++;
        }

        Check(counts[0] == 5 && counts[1] == 5 && counts[2] == 5);
        Check(
            AcheronCharmsCatalog.TryFind("NamelessDecoy", out AcheronCharmDef found)
                && found.Slot == 0
        );
        Check(!AcheronCharmsCatalog.TryFind("RedOni", out _));
        Check(!AcheronCharmsCatalog.TryFind("AbyssGrip", out _));
        Check(!AcheronCharmsCatalog.TryFind("ThunderCore", out _));
        Check(!AcheronCharmsCatalog.TryFind("Missing", out _));
        Check(!AcheronCharmsCatalog.TryFind(string.Empty, out _));
        Check(AcheronCharmsCatalog.ToPercent(0.35f) == 35);
        Check(string.Equals(AcheronCharmsCatalog.FormatSeconds(60), "1", StringComparison.Ordinal));
        Check(
            string.Equals(AcheronCharmsCatalog.FormatSeconds(90), "1.5", StringComparison.Ordinal)
        );
        Check(
            string.Equals(
                AcheronCharmsCatalog.FormatUpdatesSeconds(120),
                "1",
                StringComparison.Ordinal
            )
        );
        Check(string.Equals(AcheronCharmsCatalog.FormatTiles(16f), "1", StringComparison.Ordinal));
    }

    private static void TestUltOrbAnimation()
    {
        try
        {
            Check(AcheronUltOrbTuning.RingDiameterToOrbRadius * 0.5f > 1f);
            AcheronUltOrbRenderer.ResetRuntimeState();
            Check(
                MathF.Abs(
                    AcheronUltOrbRenderer.GetSlotFlashTimer(AcheronUltOrbTuning.PetalCount - 1)
                ) < 0.001f
            );

            AcheronUltOrbRenderer.StepAnimation(0, 9, true, true, true, 1f / 60f);
            Check(MathF.Abs(AcheronUltOrbRenderer.ReadyBlend - 1f) < 0.001f);
            Check(MathF.Abs(AcheronUltOrbRenderer.UltBlend - 1f) < 0.001f);
            Check(MathF.Abs(AcheronUltOrbRenderer.DomainCoreBlend - 1f) < 0.001f);

            AcheronUltOrbRenderer.StepAnimation(1, 0, false, false, false, 1f / 60f);
            AcheronUltOrbRenderer.StepAnimation(1, 5, false, false, false, 1f / 60f);
            Check(AcheronUltOrbRenderer.GetSlotFlashTimer(4) > 0.5f);

            AcheronUltOrbRenderer.StepAnimation(1, 2, false, false, false, 1f / 60f);
            Check(MathF.Abs(AcheronUltOrbRenderer.GetSlotFlashTimer(4)) < 0.001f);
            Check(AcheronUltOrbRenderer.GetSlotFlashTimer(1) > 0.5f);

            AcheronUltOrbRenderer.StepAnimation(1, 9, true, false, false, 1f / 60f);
            AcheronUltOrbRenderer.StepAnimation(1, 0, false, true, true, 1f / 60f);
            Check(
                AcheronUltOrbRenderer.ConsumeBurst > 0.5f && AcheronUltOrbRenderer.ConsumeBurst < 1f
            );
            Check(MathF.Abs(AcheronUltOrbRenderer.GetSlotFlashTimer(0)) < 0.001f);
        }
        finally
        {
            AcheronUltOrbRenderer.ResetRuntimeState();
        }
    }

    private static void TestTruncateAndSafeArray()
    {
        Check(
            string.Equals(
                AcheronCharmsTab.TruncateWithEllipsis("hello", 10f, s => s.Length),
                "hello",
                StringComparison.Ordinal
            )
        );
        Check(
            string.IsNullOrEmpty(AcheronCharmsTab.TruncateWithEllipsis("hello", 2f, s => s.Length))
        );

        const string emoji = "a\uD83D\uDE00bcd";
        string truncated = AcheronCharmsTab.TruncateWithEllipsis(emoji, 5f, s => s.Length);
        Check(string.Equals(truncated, "a...", StringComparison.Ordinal));

        float[] sample = [1f, 2f];
        Check(MathF.Abs(AcheronLedgerBuilder.SafeArrayAt(sample, 1, 9f) - 2f) < 0.001f);
        Check(MathF.Abs(AcheronLedgerBuilder.SafeArrayAt(sample, 5, 9f) - 9f) < 0.001f);
        Check(MathF.Abs(AcheronLedgerBuilder.SafeArrayAt(null, 0, 9f) - 9f) < 0.001f);

        Check(
            AcheronLedgerBuilder
                .GetBalanceProfileLabelKey(true)
                .Contains("Calamity", StringComparison.Ordinal)
        );
        Check(
            AcheronLedgerBuilder
                .GetBalanceProfileLabelKey(false)
                .Contains("Vanilla", StringComparison.Ordinal)
        );
        Check(!AcheronChrysosRegistration.IsDomainActiveFor(null));
        Check(AcheronChrysosRegistration.CountActiveClones(null!) == 0);
    }

    private static void TestInspectorHoverPreviewScroll()
    {
        try
        {
            AcheronCharmsTab.ResetSessionState();
            AcheronCharmsTab.SetInspectorScrollStateForTest(
                scroll: 48f,
                maxScroll: 120f,
                isHoverPreview: true
            );
            Check(!AcheronCharmsTab.TryScrollInspector(34f));
            Check(MathF.Abs(AcheronCharmsTab.InspectorScrollForTest - 48f) < 0.001f);

            AcheronCharmsTab.SetInspectorScrollStateForTest(
                scroll: 48f,
                maxScroll: 120f,
                isHoverPreview: false
            );
            Check(AcheronCharmsTab.TryScrollInspector(34f));
            Check(MathF.Abs(AcheronCharmsTab.InspectorScrollForTest - 82f) < 0.001f);
            Check(AcheronCharmsTab.TryScrollInspector(200f));
            Check(MathF.Abs(AcheronCharmsTab.InspectorScrollForTest - 120f) < 0.001f);

            AcheronCharmsTab.SetInspectorScrollStateForTest(
                scroll: 0f,
                maxScroll: 0f,
                isHoverPreview: false
            );
            Check(!AcheronCharmsTab.TryScrollInspector(34f));
        }
        finally
        {
            AcheronCharmsTab.ResetSessionState();
        }
    }

    private static void TestLiveLocalizationResolvers()
    {
        ChrysosHudDescriptor hud = AcheronChrysosRegistration.BuildHudDescriptor();
        Check(hud.GetUltChargeLabel is not null && hud.UltChargeLabel is null);
        Check(!string.IsNullOrEmpty(hud.GetUltChargeLabel!()));

        ChrysosLedgerCustomTab tab = AcheronCharmsTab.CreateTab();
        Check(!string.IsNullOrEmpty(tab.Id));
        Check(tab.GetLabel is not null && tab.Label is null);
        Check(tab.GetScreenTitle is not null && tab.ScreenTitle is null);
        Check(
            !string.IsNullOrEmpty(tab.GetLabel!()) && !string.IsNullOrEmpty(tab.GetScreenTitle!())
        );

        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            ChrysosLedgerDescriptor ledger = AcheronLedgerBuilder.BuildDescriptor();
            VerifyLedgerLiveLocalization(ledger);
        }
        finally
        {
            Main.dedServ = prevDedServ;
            AcheronLedgerBuilder.Unload();
        }
    }

    private static void VerifyLedgerLiveLocalization(ChrysosLedgerDescriptor ledger)
    {
        Check(ledger.GetDisplayName is not null && ledger.DisplayName is null);
        Check(ledger.GetEpithet is not null && ledger.Epithet is null);
        Check(ledger.GetRoleTag is not null && ledger.RoleTag is null);
        Check(ledger.GetPathName is not null && ledger.PathName is null);
        Check(ledger.GetCombatType is not null && ledger.CombatType is null);
        Check(ledger.GetIntroduction is not null && ledger.Introduction is null);
        Check(ledger.GetWeaponAcquisitionText is not null && ledger.WeaponAcquisitionText is null);
        Check(ledger.GetEmblemTexture is null);
        Check(
            string.Equals(
                ledger.HeirKey,
                NihilityProgression.AcheronHeirKey,
                StringComparison.Ordinal
            )
        );
        Check(!string.IsNullOrEmpty(ledger.GetDisplayName!()));
        Check(!string.IsNullOrEmpty(ledger.GetPathName!()));
        Check(!string.IsNullOrEmpty(ledger.GetCombatType!()));
        Check(!string.IsNullOrEmpty(ledger.GetEpithet!()));
        Check(!string.IsNullOrEmpty(ledger.GetRoleTag!()));
        Check(!string.IsNullOrEmpty(ledger.GetIntroduction!()));
        Check(!string.IsNullOrEmpty(ledger.GetWeaponAcquisitionText!()));

        ChrysosLedgerLightConeInfo? lc = ledger.LightCone;
        Check(lc is not null);
        Check(lc!.GetName is not null && lc.Name is null);
        Check(lc.GetSubtitle is not null && lc.Subtitle is null);
        Check(lc.GetAcquisitionText is not null && lc.AcquisitionText is null);
        Check(!string.IsNullOrEmpty(lc.GetName!()));
        Check(!string.IsNullOrEmpty(lc.GetSubtitle!()));
        Check(!string.IsNullOrEmpty(lc.GetAcquisitionText!()));

        Check(ledger.CustomStats is { Count: > 0 });
        foreach (ChrysosLedgerStatLine stat in ledger.CustomStats!)
            Check(
                stat.GetLabel is not null
                    && stat.Label is null
                    && !string.IsNullOrEmpty(stat.GetLabel())
            );

        Player dummy = new();
        HashSet<string> traceIds = VerifyTraceNodes(ledger.Traces, dummy);
        VerifyMiniStatTraces(ledger.MiniStatTraces, traceIds, dummy);

        Check(ledger.Eidolons is { Count: > 0 });
        foreach (ChrysosLedgerEidolonNode eidolon in ledger.Eidolons!)
        {
            Check(
                eidolon.GetTitle is not null
                    && eidolon.Title is null
                    && !string.IsNullOrEmpty(eidolon.GetTitle())
            );
            Check(
                eidolon.GetUnlockBossName is not null
                    && eidolon.UnlockBossName is null
                    && !string.IsNullOrEmpty(eidolon.GetUnlockBossName())
            );
        }

        Check(ledger.CustomTab is { GetLabel: not null, GetScreenTitle: not null });
    }

    private static HashSet<string> VerifyTraceNodes(
        IReadOnlyList<ChrysosLedgerTraceNode>? traces,
        Player dummy
    )
    {
        var traceIds = new HashSet<string>(StringComparer.Ordinal);
        Check(traces is { Count: 8 });
        int kitCount = 0;
        int ascCount = 0;
        foreach (ChrysosLedgerTraceNode trace in traces!)
        {
            Check(!string.IsNullOrEmpty(trace.Id) && traceIds.Add(trace.Id));
            Check(trace.RelatedEidolons is null || trace.RelatedEidolons.Count == 0);
            Check(
                trace.GetName is not null
                    && trace.Name is null
                    && !string.IsNullOrEmpty(trace.GetName())
            );
            Check(
                trace.GetBadge is not null
                    && trace.Badge is null
                    && !string.IsNullOrEmpty(trace.GetBadge())
            );
            if (trace.Kind == ChrysosLedgerTraceKind.Kit)
            {
                kitCount++;
                Check(
                    trace.GetCategoryLabel is not null
                        && !string.IsNullOrEmpty(trace.GetCategoryLabel())
                );
                Check(trace.GetTagLabel is not null && !string.IsNullOrEmpty(trace.GetTagLabel()));
                Check(
                    trace.GetMetaLabel is not null && !string.IsNullOrEmpty(trace.GetMetaLabel())
                );
                Check(
                    trace.GetMetaValue is not null
                        && !string.IsNullOrEmpty(trace.GetMetaValue(dummy))
                );
                Check(
                    trace.GetBriefDescription is not null
                        && !string.IsNullOrEmpty(trace.GetBriefDescription(dummy))
                );
            }
            else if (trace.Kind == ChrysosLedgerTraceKind.Ascension)
            {
                ascCount++;
                Check(
                    trace.IsUnlocked is not null
                        && trace.GetUnlockBossName is not null
                        && !string.IsNullOrEmpty(trace.GetUnlockBossName())
                );
            }
        }

        Check(kitCount == 5 && ascCount == 3);
        Check(
            string.Equals(traces[0].Id, "Combo", StringComparison.Ordinal)
                && string.Equals(traces[1].Id, "FlashStep", StringComparison.Ordinal)
                && string.Equals(traces[2].Id, "Ultimate", StringComparison.Ordinal)
                && string.Equals(traces[3].Id, "CrimsonKnot", StringComparison.Ordinal)
                && string.Equals(traces[4].Id, "Domain", StringComparison.Ordinal)
                && string.Equals(traces[5].Id, "RedOni", StringComparison.Ordinal)
                && string.Equals(traces[6].Id, "AbyssGrip", StringComparison.Ordinal)
                && string.Equals(traces[7].Id, "ThunderCore", StringComparison.Ordinal)
        );

        return traceIds;
    }

    private static void VerifyMiniStatTraces(
        IReadOnlyList<ChrysosLedgerMiniTrace>? minis,
        HashSet<string> existingIds,
        Player dummy
    )
    {
        Check(minis is { Count: 10 });
        var miniIds = new HashSet<string>(StringComparer.Ordinal);
        int dmgCount = 0;
        int critCount = 0;
        foreach (ChrysosLedgerMiniTrace mini in minis!)
        {
            Check(
                !string.IsNullOrEmpty(mini.Id)
                    && miniIds.Add(mini.Id)
                    && !existingIds.Contains(mini.Id)
            );
            Check(
                mini.StatKind
                    is ChrysosLedgerMiniStatKind.Damage
                        or ChrysosLedgerMiniStatKind.CritDamage
            );
            if (mini.StatKind == ChrysosLedgerMiniStatKind.Damage)
                dmgCount++;
            else
                critCount++;
            Check(mini.GetName is not null && !string.IsNullOrEmpty(mini.GetName()));
            Check(mini.GetBonusLabel is not null && !string.IsNullOrEmpty(mini.GetBonusLabel()));
            Check(
                mini.GetUnlockBossName is not null
                    && !string.IsNullOrEmpty(mini.GetUnlockBossName())
            );
            Check(mini.IsUnlocked is not null);
            Check(
                mini.GetDescription is not null && !string.IsNullOrEmpty(mini.GetDescription(dummy))
            );
        }

        Check(dmgCount == 5 && critCount == 5);
        Check(
            AcheronLedgerBuilder.GetStageTableValue(
                isCalamity: false,
                ChrysosVanillaStage.PostPlantera,
                isCrit: false
            ) == 53
        );
        Check(
            AcheronLedgerBuilder.GetStageTableValue(
                isCalamity: false,
                ChrysosVanillaStage.PostMoonLord,
                isCrit: true
            ) == 7
        );
    }

    private static void TestNihilityLedgerWeaponOnlyLocalization()
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Localization",
            "en-US_Mods.WeepForTheDeparted.hjson"
        );
        Check(File.Exists(path));
        string[] lines = File.ReadAllLines(path);
        bool inLedger = false;
        bool sawDisplayName = false;
        bool sawPathName = false;
        bool sawCombatType = false;
        int depth = 0;
        foreach (string raw in lines)
        {
            string trimmed = raw.Trim();
            if (!inLedger && trimmed.StartsWith("NihilityLedger:", StringComparison.Ordinal))
            {
                inLedger = true;
                depth = CountBraceDelta(trimmed);
                continue;
            }

            if (!inLedger)
                continue;

            Check(!trimmed.Contains("Acheron", StringComparison.OrdinalIgnoreCase));
            sawDisplayName |= string.Equals(
                trimmed,
                "DisplayName: Naught",
                StringComparison.Ordinal
            );
            sawPathName |= string.Equals(trimmed, "PathName: Nihility", StringComparison.Ordinal);
            sawCombatType |= string.Equals(
                trimmed,
                "CombatType: True Melee",
                StringComparison.Ordinal
            );
            depth += CountBraceDelta(trimmed);
            if (depth <= 0)
                break;
        }

        Check(inLedger && sawDisplayName && sawPathName && sawCombatType);
    }

    private static int CountBraceDelta(string line)
    {
        int delta = 0;
        foreach (char c in line)
        {
            if (c == '{')
                delta++;
            else if (c == '}')
                delta--;
        }

        return delta;
    }

    private static void Check(bool condition)
    {
        if (!condition)
            throw new InvalidOperationException("Acheron UI test assertion failed.");
    }
}
