using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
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
        TestCharmsTabNotificationIntegration();
    }

    private static void TestTabLayout()
    {
        var wide = new AcheronCharmsLayout(new Rectangle(10, 20, 1000, 600));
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

        var narrow = new AcheronCharmsLayout(new Rectangle(0, 0, 300, 400));
        Check(narrow.Columns == 1 && narrow.CardWidth >= 0);

        var empty = new AcheronCharmsLayout(new Rectangle(0, 0, 0, 0));
        Check(empty.GridViewport.Width == 0 && empty.InspectorBody.Height == 0);
        Check(empty.GetSocketClearRect(0) == Rectangle.Empty);
    }

    private static void TestCatalogInvariants()
    {
        AcheronCharmDef[] all = AcheronCharmsCatalog.AllCharms;
        Check(all.Length > 0);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int[] counts = new int[3];
        var catalogEntries = new List<object>(all.Length);
        ChrysosCalamityStage[] calamityStages = Enum.GetValues<ChrysosCalamityStage>()
            .OrderBy(static s => (int)s)
            .ToArray();

        foreach (AcheronCharmDef charm in all)
        {
            Check(!string.IsNullOrEmpty(charm.Key) && seen.Add(charm.Key));
            Check((uint)charm.Slot < 3);
            counts[charm.Slot]++;
            Check(
                AcheronCharmsCatalog.TryFind(charm.Key, out AcheronCharmDef found)
                    && string.Equals(found.Key, charm.Key, StringComparison.Ordinal)
                    && found.Slot == charm.Slot
            );
            catalogEntries.Add(
                new
                {
                    charm.Key,
                    charm.Slot,
                    VanillaStage = NihilityProgression.GetCharmRequiredStage(charm.Key),
                    CalamityStage = FindFirstCalamityUnlockStage(charm.Key, calamityStages),
                }
            );
        }

        Check(counts[0] == counts[1] && counts[1] == counts[2]);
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

        SnapshotAssert.MatchJson(
            "AcheronCatalog",
            new
            {
                PerSlotCounts = counts,
                Charms = catalogEntries,
                NetOrderTable = NaughtCharmRuntime.CharmOrderTable,
            }
        );
    }

    private static ChrysosCalamityStage FindFirstCalamityUnlockStage(
        string charmKey,
        ChrysosCalamityStage[] sortedStages
    )
    {
        int index = Array.FindIndex(sortedStages, stage =>
            NihilityProgression.IsCharmUnlockedForCalamityStage(charmKey, stage)
        );
        if (index >= 0)
            return sortedStages[index];

        throw new InvalidOperationException(
            $"Charm '{charmKey}' never unlocked at any ChrysosCalamityStage."
        );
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
            TestPyramidHudCellStates();
        }
        finally
        {
            AcheronUltOrbRenderer.ResetRuntimeState();
        }
    }

    private static void TestPyramidHudCellStates()
    {
        bool savedDowned1 = Terraria.NPC.downedBoss1;
        bool savedDowned2 = Terraria.NPC.downedBoss2;
        bool savedDowned3 = Terraria.NPC.downedBoss3;
        bool savedHardMode = Terraria.Main.hardMode;
        bool savedMech1 = Terraria.NPC.downedMechBoss1;
        bool savedMech2 = Terraria.NPC.downedMechBoss2;
        bool savedMech3 = Terraria.NPC.downedMechBoss3;
        bool savedPlantera = Terraria.NPC.downedPlantBoss;
        bool savedEmpress = Terraria.NPC.downedEmpressOfLight;
        bool savedMoonlord = Terraria.NPC.downedMoonlord;
        try
        {
            Terraria.NPC.downedBoss1 = true;
            Terraria.NPC.downedBoss2 = true;
            Terraria.NPC.downedBoss3 = true;
            Terraria.Main.hardMode = true;
            Terraria.NPC.downedMechBoss1 = true;
            Terraria.NPC.downedMechBoss2 = true;
            Terraria.NPC.downedMechBoss3 = true;
            Terraria.NPC.downedPlantBoss = true;
            Terraria.NPC.downedEmpressOfLight = true;
            Terraria.NPC.downedMoonlord = true;

            AssertPyramidCharmCells();
            TestPyramidDebuffTrackerAndSync();
        }
        finally
        {
            Terraria.NPC.downedBoss1 = savedDowned1;
            Terraria.NPC.downedBoss2 = savedDowned2;
            Terraria.NPC.downedBoss3 = savedDowned3;
            Terraria.Main.hardMode = savedHardMode;
            Terraria.NPC.downedMechBoss1 = savedMech1;
            Terraria.NPC.downedMechBoss2 = savedMech2;
            Terraria.NPC.downedMechBoss3 = savedMech3;
            Terraria.NPC.downedPlantBoss = savedPlantera;
            Terraria.NPC.downedEmpressOfLight = savedEmpress;
            Terraria.NPC.downedMoonlord = savedMoonlord;
        }
    }

    private static void AssertPyramidCharmCells()
    {
        var mp = new NaughtPlayer();
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0).Kind
                == AcheronPyramidHudState.CellKind.Empty
        );

        mp.EquippedCharms[0] = "Rainleaf";
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0).Kind
                == AcheronPyramidHudState.CellKind.Ready
        );

        mp.VoidPhasingCooldown = 120;
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0).Kind
                == AcheronPyramidHudState.CellKind.Cooldown
        );

        mp.VoidPhasingTimer = 30;
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0).Kind
                == AcheronPyramidHudState.CellKind.Active
        );

        mp.EquippedCharms[0] = "StillWater";
        mp.StillWaterFocusTimer = WeepBalance.StillWaterFocusDurationTicks / 2;
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0).Kind
                == AcheronPyramidHudState.CellKind.Charging
        );

        mp.StillWaterFocusTimer = WeepBalance.StillWaterFocusDurationTicks;
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0).Kind
                == AcheronPyramidHudState.CellKind.ChargeFull
        );

        mp.EquippedCharms[1] = "ShadowMarionette";
        mp.Charms.MarionetteCycleTimer = 150;
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 1).Kind
                == AcheronPyramidHudState.CellKind.Charging
        );

        mp.EquippedCharms[2] = "KarmaSever";
        Check(
            AcheronPyramidHudState.BuildCharmCellState(mp, 2).Kind
                == AcheronPyramidHudState.CellKind.Passive
        );
    }

    private static void TestPyramidDebuffTrackerAndSync()
    {
        var tracker = new NaughtDebuffTracker();
        const ulong t0 = 500;
        ulong selfGlobalCd = (ulong)NaughtPlayer.SelfDebuffGlobalCooldownTicks;
        ulong alliedGlobalCd = (ulong)NaughtPlayer.AlliedDebuffGlobalCooldownTicks;

        tracker.RecordDebuffApplication(isSelf: true, Terraria.ID.BuffID.OnFire, t0);
        tracker.TryConsumeDreamCooldown(isSelf: true, Terraria.ID.BuffID.OnFire, false, t0);
        tracker.RecordDebuffApplication(isSelf: true, Terraria.ID.BuffID.ShadowFlame, t0);
        tracker.RecordDebuffApplication(isSelf: true, Terraria.ID.BuffID.OnFire, t0);
        Check(tracker.LastHitReadyDebuffCount == 2);
        uint seqAfterHit1 = tracker.LastHitUpdateSequence;

        Check(tracker.GetSelfGlobalCooldownRemaining(t0 + 10) == (int)selfGlobalCd - 10);
        tracker.TryConsumeDreamCooldown(isSelf: false, Terraria.ID.BuffID.Frostburn, false, t0);
        Check(tracker.GetAlliedGlobalCooldownRemaining(t0 + 10) == (int)alliedGlobalCd - 10);
        tracker.MirageWeftDebuffReadyAt = t0 + 30;
        Check(tracker.GetMirageWeftCooldownRemaining(t0 + 10) == 20);

        tracker.RecordDebuffApplication(isSelf: true, Terraria.ID.BuffID.OnFire, t0 + 60);
        tracker.RecordDebuffApplication(isSelf: true, Terraria.ID.BuffID.ShadowFlame, t0 + 60);
        Check(tracker.LastHitReadyDebuffCount == 1 && tracker.LastHitUpdateSequence > seqAfterHit1);

        tracker.RecordDebuffApplication(isSelf: true, Terraria.ID.BuffID.OnFire, t0 + 90);
        Check(tracker.LastHitReadyDebuffCount == 0);

        tracker.ReplicaSelfGlobalCooldown = 5;
        tracker.ReplicaAlliedGlobalCooldown = 8;
        tracker.ReplicaMirageWeftCooldown = 3;
        tracker.TickReplicaTimers(frozen: true);
        Check(tracker.ReplicaSelfGlobalCooldown == 5);
        tracker.TickReplicaTimers(frozen: false);
        Check(
            tracker.ReplicaSelfGlobalCooldown == 4
                && tracker.ReplicaAlliedGlobalCooldown == 7
                && tracker.ReplicaMirageWeftCooldown == 2
        );
        tracker.ClearLastHitCount();
        Check(tracker.LastHitReadyDebuffCount == 0);

        var charms = new NaughtCharmRuntime { MarionetteCycleTimer = 310 };
        var dash = new NaughtDashState();
        var extraSrc = new NaughtNetSyncState.ExtraHudSyncState(120, 240, 45, 3);
        Span<ushort> timers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];
        NaughtNetSyncState.CaptureTimers(timers, dash, charms, 0, 0, 0, extraSrc);
        Check(
            timers[(int)NaughtNetSyncState.SyncTimer.MarionetteCycle] == 310
                && NaughtNetSyncState.ReadExtraHudState(timers) == extraSrc
        );

        var sync = new NaughtNetSyncState();
        _ = sync.TryPrepareStatePublish(
            -1,
            force: true,
            10u,
            true,
            false,
            false,
            charms,
            1,
            0,
            dash,
            0,
            0,
            0,
            out _,
            out _,
            extraSrc
        );
        Check(
            sync.TryPrepareStatePublish(
                -1,
                force: false,
                11u,
                true,
                false,
                false,
                charms,
                1,
                0,
                dash,
                0,
                0,
                0,
                out _,
                out _,
                extraSrc with
                {
                    LastHitReadyDebuffs = 2,
                }
            )
        );
    }

    private static void TestTruncateAndSafeArray()
    {
        Check(
            string.Equals(
                AcheronCharmsRichText.TruncateWithEllipsis("hello", 10f, s => s.Length),
                "hello",
                StringComparison.Ordinal
            )
        );
        Check(
            string.IsNullOrEmpty(
                AcheronCharmsRichText.TruncateWithEllipsis("hello", 2f, s => s.Length)
            )
        );

        const string emoji = "a\uD83D\uDE00bcd";
        string truncated = AcheronCharmsRichText.TruncateWithEllipsis(emoji, 5f, s => s.Length);
        Check(string.Equals(truncated, "a...", StringComparison.Ordinal));

        float[] sample = [1f, 2f];
        Check(MathF.Abs(WeepTextFormatting.SafeArrayAt(sample, 1, 9f) - 2f) < 0.001f);
        Check(MathF.Abs(WeepTextFormatting.SafeArrayAt(sample, 5, 9f) - 9f) < 0.001f);
        Check(MathF.Abs(WeepTextFormatting.SafeArrayAt(null, 0, 9f) - 9f) < 0.001f);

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
        Check(!AcheronHudQueries.IsDomainActiveFor(null));
        Check(AcheronHudQueries.CountActiveClones(null!) == 0);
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
        Check(hud.SuppressDefaultPipTooltips);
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

        SnapshotAssert.MatchJson(
            "AcheronLedger",
            new
            {
                ledger.HeirKey,
                Traces = ledger.Traces!.Select(static t => new { t.Id, t.Kind }).ToArray(),
                MiniStatTraces = ledger
                    .MiniStatTraces!.Select(static m => new { m.Id, m.StatKind })
                    .ToArray(),
                EidolonCount = ledger.Eidolons.Count,
                CustomStatCount = ledger.CustomStats.Count,
            }
        );
    }

    private static HashSet<string> VerifyTraceNodes(
        IReadOnlyList<ChrysosLedgerTraceNode>? traces,
        Player dummy
    )
    {
        var traceIds = new HashSet<string>(StringComparer.Ordinal);
        Check(traces is { Count: > 0 });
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
                Check(
                    trace.GetBriefDescription is not null
                        && !string.IsNullOrEmpty(trace.GetBriefDescription(dummy))
                );
            }
        }

        Check(kitCount > 0 && ascCount > 0);

        return traceIds;
    }

    private static void VerifyMiniStatTraces(
        IReadOnlyList<ChrysosLedgerMiniTrace>? minis,
        HashSet<string> existingIds,
        Player dummy
    )
    {
        Check(minis is { Count: > 0 });
        var miniIds = new HashSet<string>(StringComparer.Ordinal);
        int dmgCount = 0;
        int critCount = 0;
        int defPenCount = 0;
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
                        or ChrysosLedgerMiniStatKind.DefPen
            );
            switch (mini.StatKind)
            {
                case ChrysosLedgerMiniStatKind.Damage:
                    dmgCount++;
                    break;
                case ChrysosLedgerMiniStatKind.CritDamage:
                    critCount++;
                    break;
                case ChrysosLedgerMiniStatKind.DefPen:
                    defPenCount++;
                    break;
            }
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

        Check(dmgCount == 5 && critCount == 3 && defPenCount == 2);
        VerifyMinorTraceProgressionTotals();
        VerifyStageTableValueParity();
    }

    private static void VerifyMinorTraceProgressionTotals()
    {
        NihilityProgression.MinorTraceTotals preBoss =
            NihilityProgression.GetMinorTraceTotalsForStage(ChrysosVanillaStage.PreBoss);
        Check(
            preBoss.DamageBonus == 0f && preBoss.CritDamageBonus == 0f && preBoss.DefPenBonus == 0f
        );

        NihilityProgression.MinorTraceTotals wof = NihilityProgression.GetMinorTraceTotalsForStage(
            ChrysosVanillaStage.PostWallOfFlesh
        );
        Check(MathF.Abs(wof.DamageBonus - 0.04f) < 0.0001f);
        Check(MathF.Abs(wof.CritDamageBonus - 0.03f) < 0.0001f);
        Check(MathF.Abs(wof.DefPenBonus - 0.02f) < 0.0001f);

        NihilityProgression.MinorTraceTotals postMl =
            NihilityProgression.GetMinorTraceTotalsForStage(ChrysosVanillaStage.PostMoonLord);
        Check(MathF.Abs(postMl.DamageBonus - 0.15f) < 0.0001f);
        Check(MathF.Abs(postMl.CritDamageBonus - 0.12f) < 0.0001f);
        Check(MathF.Abs(postMl.DefPenBonus - 0.06f) < 0.0001f);

        NihilityProgression.MinorTraceTotals calPostMl =
            NihilityProgression.GetMinorTraceTotalsForCalamityStage(
                ChrysosCalamityStage.PostMoonLord
            );
        Check(
            MathF.Abs(calPostMl.DamageBonus - 0.15f) < 0.0001f
                && MathF.Abs(calPostMl.CritDamageBonus - 0.12f) < 0.0001f
                && MathF.Abs(calPostMl.DefPenBonus - 0.06f) < 0.0001f
        );
    }

    private static void VerifyStageTableValueParity()
    {
        foreach (ChrysosVanillaStage stage in Enum.GetValues<ChrysosVanillaStage>())
        {
            int idx = (int)stage;
            Check(
                AcheronLedgerBuilder.GetStageTableValue(isCalamity: false, stage, isCrit: false)
                    == WeepBalance.VanillaBaseDamageTable[idx]
            );
            Check(
                AcheronLedgerBuilder.GetStageTableValue(isCalamity: false, stage, isCrit: true)
                    == WeepBalance.VanillaBonusCritTable[idx]
            );

            int calRaw = NihilityProgression.MapVanillaToCalamityStageIndex(stage);
            int calDmgIdx = Math.Clamp(calRaw, 0, WeepBalance.CalamityBaseDamageTable.Length - 1);
            int calCritIdx = Math.Clamp(calRaw, 0, WeepBalance.CalamityBonusCritTable.Length - 1);
            Check(
                AcheronLedgerBuilder.GetStageTableValue(isCalamity: true, stage, isCrit: false)
                    == WeepBalance.CalamityBaseDamageTable[calDmgIdx]
            );
            Check(
                AcheronLedgerBuilder.GetStageTableValue(isCalamity: true, stage, isCrit: true)
                    == WeepBalance.CalamityBonusCritTable[calCritIdx]
            );
        }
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

    private static void TestCharmsTabNotificationIntegration()
    {
        ChrysosLedgerCustomTab tab = AcheronCharmsTab.CreateTab();
        Check(tab.GetUnlockables is not null);
        Check(tab.IsUnlockOverrideActive is not null);
        Check(tab.SelectNode is not null);

        IReadOnlyList<ChrysosLedgerUnlockable> unlockables = tab.GetUnlockables!(new Player());
        Check(unlockables.Count == AcheronCharmsCatalog.AllCharms.Length);
        Check(unlockables.Count == 15);
        for (int i = 0; i < unlockables.Count; i++)
        {
            Check(!string.IsNullOrEmpty(unlockables[i].Id));
            Check(unlockables[i].Category == ChrysosUnlockCategory.Inscription);
            Check(unlockables[i].TargetTab == LedgerTab.Custom);
        }

        AcheronCharmsTab.ResetSessionState();
        tab.SelectNode!("WitheredRiver");
        AcheronCharmsTab.ResetSessionState();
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
