using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.UI;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

public static class Wave6RegressionTests
{
    public static void Run()
    {
        RunCharmCatalogOrderParityTests();
        RunCharmsTabLayoutBoundsTests();
        RunRainbladeFlowerGuardTests();
        RunNaughtSlashArcGeometryTests();
        RunOctoboltParallaxTests();
        RunDismemberGuardTests();
        RunExWaveSplitDenominatorTests();
        RunUiDedicatedServerResetTests();
    }

    private static void RunCharmCatalogOrderParityTests()
    {
        AcheronCharmDef[] catalog = AcheronCharmsCatalog.AllCharms;
        IReadOnlyList<string[]> order = NaughtPlayer.CharmOrderTable;
        Check(order.Count == 3, "CharmOrderTable must contain 3 slots.");
        Check(catalog.Length == 18, "AcheronCharmsCatalog must contain 18 inscriptions.");

        var catalogBySlot = new List<string>[] { new(), new(), new() };
        for (int i = 0; i < catalog.Length; i++)
        {
            AcheronCharmDef def = catalog[i];
            Check(def.Slot is >= 0 and < 3, $"Charm {def.Key} has invalid slot {def.Slot}.");
            catalogBySlot[def.Slot].Add(def.Key);
        }

        for (int slot = 0; slot < 3; slot++)
        {
            string[] netOrder = order[slot];
            Check(
                netOrder.Length == 7 && string.IsNullOrEmpty(netOrder[0]),
                $"CharmOrderTable[{slot}] must start with empty key and have 6 charms."
            );
            Check(catalogBySlot[slot].Count == 6, $"Catalog slot {slot} must have 6 charms.");
            for (int k = 0; k < 6; k++)
            {
                Check(
                    string.Equals(
                        catalogBySlot[slot][k],
                        netOrder[k + 1],
                        StringComparison.Ordinal
                    ),
                    $"Catalog/CharmOrder mismatch at slot {slot}, index {k}."
                );
            }
        }
    }

    private static void RunCharmsTabLayoutBoundsTests()
    {
        Rectangle[] cases =
        [
            new Rectangle(0, 0, 0, 0),
            new Rectangle(12, 24, 50, 50),
            new Rectangle(20, 30, 200, 150),
            new Rectangle(10, 10, 320, 240),
            new Rectangle(0, 0, 600, 400),
            new Rectangle(40, 60, 1024, 720),
        ];

        for (int i = 0; i < cases.Length; i++)
        {
            Rectangle body = cases[i];
            var layout = new AcheronCharmsTab.TabLayout(body);

            Check(
                layout.SocketBar.Width >= 0
                    && layout.SocketBar.Height >= 0
                    && layout.GridPanel.Width >= 0
                    && layout.GridPanel.Height >= 0
                    && layout.InspectorPanel.Width >= 0
                    && layout.InspectorPanel.Height >= 0
                    && layout.GridViewport.Width >= 0
                    && layout.GridViewport.Height >= 0
                    && layout.InspectorBody.Width >= 0
                    && layout.InspectorBody.Height >= 0
                    && layout.CardWidth >= 0,
                $"Negative layout dimensions for body {body}."
            );
            Check(
                layout.GridPanel.Bottom <= body.Bottom
                    && layout.InspectorPanel.Bottom <= body.Bottom
                    && layout.GridViewport.Bottom <= layout.GridPanel.Bottom
                    && layout.InspectorBody.Bottom <= layout.InspectorPanel.Bottom,
                $"Layout overflowed body bottom for {body}."
            );
            Check(
                layout.GridPanel.Right <= body.Right && layout.InspectorPanel.Right <= body.Right,
                $"Layout overflowed body right for {body}."
            );

            for (int slot = 0; slot < 3; slot++)
            {
                Rectangle s = layout.GetSocketRect(slot);
                Rectangle c = layout.GetSocketClearRect(slot);
                Check(
                    s.Width >= 0 && s.Height >= 0 && c.Width >= 0 && c.Height >= 0,
                    $"Negative socket rect at slot {slot} for {body}."
                );
            }
        }
    }

    private static void RunRainbladeFlowerGuardTests()
    {
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            Check(
                !RainbladeFlowerSystem.ShouldCreate(9, 1, true),
                "RainbladeFlowerSystem.ShouldCreate must return false on dedicated server."
            );

            Main.dedServ = false;
            Check(
                RainbladeFlowerSystem.ShouldCreate(9, 1, true),
                "RainbladeFlowerSystem.ShouldCreate rejected valid client cue."
            );

            float durZero = RainbladeFlowerSystem.ComputeTotalDuration(1, 0f);
            float durNeg = RainbladeFlowerSystem.ComputeTotalDuration(1, -5f);
            float durNan = RainbladeFlowerSystem.ComputeTotalDuration(2, float.NaN);
            float durInf = RainbladeFlowerSystem.ComputeTotalDuration(2, float.PositiveInfinity);
            float durTiny = RainbladeFlowerSystem.ComputeTotalDuration(3, 1e-6f);
            Check(
                float.IsFinite(durZero)
                    && durZero > 0f
                    && float.IsFinite(durNeg)
                    && durNeg > 0f
                    && float.IsFinite(durNan)
                    && durNan > 0f
                    && float.IsFinite(durInf)
                    && durInf > 0f
                    && float.IsFinite(durTiny)
                    && durTiny > 0f,
                "RainbladeFlowerSystem did not clamp invalid/non-positive speed scales."
            );

            var zeroDurState = RainbladeFlowerSystem.EvaluateTimelineAtAge(1f, 0f);
            var negDurState = RainbladeFlowerSystem.EvaluateTimelineAtAge(1f, -1f);
            var nanState = RainbladeFlowerSystem.EvaluateTimelineAtAge(float.NaN, float.NaN);
            var infState = RainbladeFlowerSystem.EvaluateTimelineAtAge(
                float.PositiveInfinity,
                2.5f
            );
            var negAgeState = RainbladeFlowerSystem.EvaluateTimelineAtAge(-0.1f, 2.5f);
            Check(
                !zeroDurState.Active
                    && !negDurState.Active
                    && !nanState.Active
                    && !infState.Active
                    && !negAgeState.Active,
                "RainbladeFlowerSystem.EvaluateTimelineAtAge admitted invalid age/duration."
            );
        }
        finally
        {
            Main.dedServ = savedDedServ;
        }
    }

    private static void RunNaughtSlashArcGeometryTests()
    {
        bool savedDedServ = Main.dedServ;
        bool savedMenu = Main.gameMenu;
        try
        {
            Main.dedServ = false;
            Main.gameMenu = false;

            var def = new NaughtSlashArcDef
            {
                SweepFrames = 8,
                Life = 20,
                Rot = 0.2f,
                Span = 2.4f,
                Thick = 0.35f,
                HalfX = 120f,
                HalfY = 80f,
                Flip = 1f,
                Opacity = 1f,
            };

            NaughtSlashBandSample negSample = NaughtSlashArcRenderer.SampleBand(
                in def,
                Vector2.Zero,
                -0.5f,
                4f
            );
            NaughtSlashBandSample overSample = NaughtSlashArcRenderer.SampleBand(
                in def,
                Vector2.Zero,
                1.5f,
                4f
            );
            Vector2 negStatic = NaughtSlashArcRenderer.StaticPointAt(in def, Vector2.Zero, -0.25f);
            Check(
                float.IsFinite(negSample.Center.X)
                    && float.IsFinite(negSample.Center.Y)
                    && float.IsFinite(negSample.Width)
                    && negSample.Width >= 0f
                    && float.IsFinite(overSample.Center.X)
                    && float.IsFinite(overSample.Width)
                    && float.IsFinite(negStatic.X)
                    && float.IsFinite(negStatic.Y),
                "NaughtSlashArcRenderer.Geometry produced NaN for out-of-range u."
            );

            NaughtSlashRenderSystem.ClearAll();
            NaughtSlashRenderSystem.AddLingering(in def, Vector2.Zero, float.NaN, 1f, 0);
            NaughtSlashRenderSystem.AddLingering(in def, new Vector2(float.NaN, 0f), 1f, 1f, 0);
            NaughtSlashRenderSystem.AddLingering(
                in def,
                Vector2.Zero,
                1f,
                float.PositiveInfinity,
                0
            );
            Check(
                !NaughtSlashRenderSystem.HasAnyDrawable(),
                "NaughtSlashRenderSystem admitted NaN/Infinity lingering slash."
            );
        }
        finally
        {
            NaughtSlashRenderSystem.ClearAll();
            Main.gameMenu = savedMenu;
            Main.dedServ = savedDedServ;
        }
    }

    private static void RunOctoboltParallaxTests()
    {
        Vector2 savedPos = Main.screenPosition;
        int savedW = Main.screenWidth;
        int savedH = Main.screenHeight;
        try
        {
            Main.screenWidth = 1920;
            Main.screenHeight = 1080;
            Main.screenPosition = new Vector2(100000f, -100000f);

            Vector2 zeroHalf = OctoboltVfxRenderer.ComputeRiftParallax(Vector2.Zero, 0f);
            Vector2 negHalf = OctoboltVfxRenderer.ComputeRiftParallax(Vector2.Zero, -50f);
            Check(
                float.IsFinite(zeroHalf.X)
                    && float.IsFinite(zeroHalf.Y)
                    && MathF.Abs(zeroHalf.X) <= WeepOctoboltTuning.RiftParallaxMaxShiftX + 0.001f
                    && MathF.Abs(zeroHalf.Y) <= WeepOctoboltTuning.RiftParallaxMaxShiftY + 0.001f
                    && float.IsFinite(negHalf.X)
                    && float.IsFinite(negHalf.Y),
                "OctoboltVfxRenderer.ComputeRiftParallax failed zero/negative halfSize bounds."
            );
        }
        finally
        {
            Main.screenPosition = savedPos;
            Main.screenWidth = savedW;
            Main.screenHeight = savedH;
        }
    }

    private static void RunDismemberGuardTests()
    {
        bool savedDedServ = Main.dedServ;
        UnifiedRandom savedRand = Main.rand;
        try
        {
            Main.dedServ = false;
            Main.rand = new UnifiedRandom(77);
            NihilityDismember.ResetSession();

            var npc = new NPC
            {
                active = true,
                whoAmI = 3,
                type = NPCID.BlueSlime,
                width = 32,
                height = 24,
                Center = new Vector2(200f, 300f),
            };

            Check(
                !NihilityDismember.Trigger(npc, new Vector2(float.NaN, 300f), 0f)
                    && !NihilityDismember.Trigger(npc, npc.Center, float.NaN)
                    && !NihilityDismember.Trigger(
                        npc,
                        npc.Center,
                        0f,
                        seamIntensity: float.PositiveInfinity
                    )
                    && !NihilityDismember.TriggerMiniCut(npc, float.NaN, 20)
                    && NihilityDismember.Actors.Count == 0,
                "NihilityDismember admitted non-finite cut parameters."
            );

            Check(
                NihilityDismember.Trigger(npc, npc.Center, 0f),
                "Valid primary Dismember trigger failed."
            );
            Check(
                NihilityDismember.Trigger(npc, npc.Center, 0.0001f),
                "Valid coincident Dismember trigger failed."
            );
            Check(
                NihilityDismember.Trigger(npc, npc.Center, MathHelper.PiOver2),
                "Valid orthogonal Dismember trigger failed."
            );
            Check(NihilityDismember.Actors.Count == 1, "Expected 1 severed actor.");
            SeveredActor actor = NihilityDismember.Actors[0];
            Check(
                actor.Shards.Count is >= 1 and <= NihilityDismember.MaxShardCount,
                "Unexpected shard count after coincident/orthogonal cuts."
            );
            foreach (SeverShard shard in actor.Shards)
            {
                foreach (Vector2 v in shard.Polygon)
                    Check(
                        float.IsFinite(v.X) && float.IsFinite(v.Y),
                        "Dismember plane split emitted non-finite vertex."
                    );
            }
        }
        finally
        {
            NihilityDismember.ResetSession();
            Main.rand = savedRand;
            Main.dedServ = savedDedServ;
        }
    }

    private static void RunExWaveSplitDenominatorTests()
    {
        float holdBoundary = NaughtExWave.ComputeSplitCollapseProgress(40, 60, 40f);
        float zeroDenom = NaughtExWave.ComputeSplitCollapseProgress(80, 60, 60f);
        float negDenom = NaughtExWave.ComputeSplitCollapseProgress(100, 60, 90f);
        Check(
            MathF.Abs(holdBoundary) < 0.0001f
                && float.IsFinite(zeroDenom)
                && MathF.Abs(zeroDenom - 1f) < 0.0001f
                && float.IsFinite(negDenom)
                && MathF.Abs(negDenom - 1f) < 0.0001f,
            "NaughtExWave.ComputeSplitCollapseProgress failed denominator guard."
        );
    }

    private static void RunUiDedicatedServerResetTests()
    {
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var reg = new AcheronChrysosRegistration();
            reg.OnWorldUnload();
            reg.ClearWorld();
            reg.Unload();
        }
        finally
        {
            Main.dedServ = savedDedServ;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
