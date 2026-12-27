using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;

namespace WeepForTheDeparted.Tests;

public static class Wave5RegressionTests
{
    public static void Run()
    {
        RunProjectMaskTests();
        RunUlt3DProjectionTests();
        RunUltWaterImpulseTests();
        RunScreenBreakGuardTests();
        RunScreenBreakEnvelopeTests();
        RunVolumetricMistGuardTests();
        RunUlt3DRenderHandleTests();
        RunUlt3DRenderHandleEdgeTickTests();
        RunFilterCountAccessorTest();
        RunUnregisterSceneEffectsTests();
        RunUnregisterEdgeCaseTests();
        RunQueueScreenBreakGuardTests();
    }

    private static void RunProjectMaskTests()
    {
        int savedMode = Main.netMode;
        try
        {
            var zoom2 = Matrix.CreateScale(2f, 2f, 1f);
            var worldCenter = new Vector2(500f, 300f);
            var viewOrigin = new Vector2(100f, 100f);
            var targetSize = new Vector2(1000f, 500f);

            Main.netMode = NetmodeID.SinglePlayer;
            var spResult = NihilityDomainSystem.ProjectMask(
                worldCenter,
                100f,
                viewOrigin,
                targetSize,
                zoom2
            );
            Main.netMode = NetmodeID.MultiplayerClient;
            var mpResult = NihilityDomainSystem.ProjectMask(
                worldCenter,
                100f,
                viewOrigin,
                targetSize,
                zoom2
            );

            Check(
                Vector2.Distance(spResult.Center, mpResult.Center) < 0.0001f
                    && MathF.Abs(spResult.Radius - mpResult.Radius) < 0.0001f,
                "ProjectMask must apply matrix identically in SP and MP."
            );
            Check(
                Vector2.Distance(spResult.Center, new Vector2(0.8f, 0.8f)) < 0.0001f
                    && MathF.Abs(spResult.Radius - 0.4f) < 0.0001f,
                "ProjectMask zoom2 projection mismatch."
            );

            var badSize = NihilityDomainSystem.ProjectMask(
                worldCenter,
                100f,
                viewOrigin,
                Vector2.Zero,
                zoom2
            );
            Check(
                badSize.Center == new Vector2(0.5f, 0.5f) && badSize.Radius == 0f,
                "ProjectMask did not guard zero targetSize."
            );

            var badNan = NihilityDomainSystem.ProjectMask(
                new Vector2(float.NaN, 0f),
                float.PositiveInfinity,
                viewOrigin,
                targetSize,
                zoom2
            );
            Check(
                float.IsFinite(badNan.Center.X)
                    && float.IsFinite(badNan.Center.Y)
                    && badNan.Radius == 0f,
                "ProjectMask did not guard NaN/Infinity inputs."
            );
        }
        finally
        {
            Main.netMode = savedMode;
        }
    }

    private static void RunUlt3DProjectionTests()
    {
        Check(
            MathF.Abs(Ult3DProjection.GetPerspectiveScale(float.NaN) - 1f) < 0.0001f
                && MathF.Abs(Ult3DProjection.GetPerspectiveScale(float.PositiveInfinity) - 1f)
                    < 0.0001f
                && MathF.Abs(Ult3DProjection.GetPerspectiveScale(float.NegativeInfinity) - 1f)
                    < 0.0001f,
            "Ult3DProjection.GetPerspectiveScale did not guard non-finite Z."
        );

        Vector2 projected = Ult3DProjection.Project(
            new UltCoord3D(float.NaN, float.PositiveInfinity, float.NegativeInfinity),
            new Vector2(float.NaN, 50f),
            1,
            out float persp
        );
        Check(
            float.IsFinite(projected.X) && float.IsFinite(projected.Y) && float.IsFinite(persp),
            "Ult3DProjection.Project emitted non-finite values."
        );

        var screenSize = new Vector2(1920f, 1080f);
        var origin = new Vector2(10000f, 10000f);
        Vector2 zoomedOut = Ult3DProjection.ComputeSafeFrameOrigin(
            origin,
            Vector2.Zero,
            screenSize,
            new Vector2(1f, 1f)
        );
        Vector2 zoomedIn = Ult3DProjection.ComputeSafeFrameOrigin(
            origin,
            Vector2.Zero,
            screenSize,
            new Vector2(2f, 2f)
        );
        Check(
            zoomedIn.X < zoomedOut.X && zoomedIn.Y < zoomedOut.Y,
            "ComputeSafeFrameOrigin did not shrink visible clamp bounds when zoomed in."
        );

        Vector2 badZoom = Ult3DProjection.ComputeSafeFrameOrigin(
            new Vector2(float.NaN, float.PositiveInfinity),
            new Vector2(100f, 200f),
            screenSize,
            new Vector2(0f, float.NaN)
        );
        Check(
            float.IsFinite(badZoom.X) && float.IsFinite(badZoom.Y),
            "ComputeSafeFrameOrigin did not guard non-finite origin or zoom."
        );
    }

    private static void RunUltWaterImpulseTests()
    {
        Vector2 savedScreenPos = Main.screenPosition;
        try
        {
            Main.screenPosition = Vector2.Zero;
            var ripple = new UltWaterRipple3D
            {
                Center3D = new UltCoord3D(0f, 0f, 0f),
                MaxRadius = 100f,
                Age = 10,
                MaxAge = 20,
                Opacity = 1f,
            };
            var screenSize = new Vector2(1000f, 500f);
            bool ok1 = UltWaterImpulse.TryPackRipple(
                ripple,
                new Vector2(500f, 250f),
                1,
                screenSize,
                Matrix.Identity,
                out Vector4 packed1
            );
            bool ok2 = UltWaterImpulse.TryPackRipple(
                ripple,
                new Vector2(500f, 250f),
                1,
                screenSize,
                Matrix.CreateScale(2f, 2f, 1f),
                out Vector4 packed2
            );
            Check(
                ok1 && ok2 && MathF.Abs(packed2.Z - packed1.Z * 2f) < 0.0001f,
                "UltWaterImpulse.TryPackRipple did not scale radiusPx by zoom."
            );

            var expired = ripple with { Age = 20 };
            bool okExp = UltWaterImpulse.TryPackRipple(
                expired,
                new Vector2(500f, 250f),
                1,
                screenSize,
                Matrix.Identity,
                out Vector4 packedExp
            );
            Check(!okExp && packedExp == Vector4.Zero, "Expired water ripple was not rejected.");
        }
        finally
        {
            Main.screenPosition = savedScreenPos;
        }
    }

    private static void RunScreenBreakGuardTests()
    {
        bool savedDedServ = Main.dedServ;
        bool savedMenu = Main.gameMenu;
        Vector2 savedScreenPos = Main.screenPosition;
        Vector2 savedOrigin = NihilityDomainSystem.DomainRevealOrigin;
        float savedRadius = NihilityDomainSystem.DomainRevealRadius;
        try
        {
            Main.dedServ = false;
            Main.gameMenu = false;
            Main.screenPosition = Vector2.Zero;

            Check(
                !ScreenBreakFinisherSystem.SampleMaskTear(
                    null,
                    4,
                    4,
                    new Vector2(0.5f, 0.5f),
                    Vector4.One
                )
                    && !ScreenBreakFinisherSystem.SampleMaskTear(
                        new Color[16],
                        0,
                        4,
                        new Vector2(0.5f, 0.5f),
                        Vector4.One
                    )
                    && !ScreenBreakFinisherSystem.SampleMaskTear(
                        new Color[16],
                        4,
                        4,
                        new Vector2(float.NaN, 0.5f),
                        Vector4.One
                    )
                    && !ScreenBreakFinisherSystem.SampleMaskTear(
                        new Color[2],
                        4,
                        4,
                        new Vector2(0.9f, 0.9f),
                        Vector4.One
                    ),
                "SampleMaskTear did not guard null/bounds/NaN inputs."
            );

            var pixels = new Color[4];
            pixels[3] = new Color(byte.MaxValue, 0, 0, byte.MaxValue);
            Check(
                ScreenBreakFinisherSystem.SampleMaskTear(
                    pixels,
                    2,
                    2,
                    new Vector2(0.75f, 0.75f),
                    new Vector4(1f, 0f, 0f, 1f)
                ),
                "SampleMaskTear failed valid tear hit."
            );

            ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
            ScreenBreakFinisherSystem.UpdateProgress(0, 0.5f, Vector2.Zero, false);
            Check(
                !ScreenBreakFinisherSystem.IsPointInDomainTear(
                    new Vector2(100f, 100f),
                    Vector2.Zero
                )
                    && !ScreenBreakFinisherSystem.IsPointInDomainTear(
                        new Vector2(float.NaN, 100f),
                        new Vector2(1920f, 1080f)
                    ),
                "IsPointInDomainTear did not guard invalid screen coords/size."
            );

            Check(
                !ScreenBreakFinisherSystem.AudienceContainsScreen(Vector2.Zero)
                    && !ScreenBreakFinisherSystem.AudienceContainsScreen(new Vector2(-10f, 100f))
                    && !ScreenBreakFinisherSystem.AudienceContainsScreen(
                        new Vector2(float.NaN, 1f)
                    ),
                "AudienceContainsScreen did not guard non-positive/NaN sizes."
            );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            NihilityDomainSystem.DomainRevealOrigin = savedOrigin;
            NihilityDomainSystem.DomainRevealRadius = savedRadius;
            Main.screenPosition = savedScreenPos;
            Main.gameMenu = savedMenu;
            Main.dedServ = savedDedServ;
        }
    }

    private static void RunScreenBreakEnvelopeTests()
    {
        var start = new ScreenBreakEnvelope(0f, Vector2.Zero, false, false, false);
        Check(start.UseGrabPass && !start.ShowCrater, "Envelope start flags mismatch.");
        var crater = start with { Progress = ScreenBreakEnvelope.CraterStart };
        Check(crater.UseGrabPass && crater.ShowCrater, "Envelope crater boundary mismatch.");
        var end = start with { Progress = ScreenBreakEnvelope.CrimsonStart };
        Check(!end.UseGrabPass && !end.ShowCrater, "Envelope crimson boundary mismatch.");
        var aftermath = crater with { Aftermath = true };
        Check(!aftermath.UseGrabPass && !aftermath.ShowCrater, "Envelope aftermath mismatch.");
    }

    private static void RunVolumetricMistGuardTests()
    {
        Check(
            WeepVolumetricMist.IsValidCircle(new Vector2(100f, 200f), 50f),
            "IsValidCircle rejected a valid circle."
        );
        Check(
            !WeepVolumetricMist.IsValidCircle(new Vector2(float.NaN, 0f), 50f)
                && !WeepVolumetricMist.IsValidCircle(new Vector2(0f, float.PositiveInfinity), 50f)
                && !WeepVolumetricMist.IsValidCircle(Vector2.Zero, float.NaN)
                && !WeepVolumetricMist.IsValidCircle(Vector2.Zero, float.PositiveInfinity)
                && !WeepVolumetricMist.IsValidCircle(Vector2.Zero, 0f)
                && !WeepVolumetricMist.IsValidCircle(Vector2.Zero, -10f),
            "IsValidCircle did not reject non-finite or non-positive inputs."
        );

        Check(
            !WeepVolumetricMist.TryComputeDomainStripBounds(
                float.NaN,
                1920f,
                limited: true,
                new Vector2(500f, 500f),
                100f,
                out _,
                out _
            )
                && !WeepVolumetricMist.TryComputeDomainStripBounds(
                    500f,
                    1920f,
                    limited: true,
                    new Vector2(500f, 500f),
                    float.NaN,
                    out _,
                    out _
                )
                && !WeepVolumetricMist.TryComputeDomainStripBounds(
                    600f,
                    1920f,
                    limited: true,
                    new Vector2(500f, 500f),
                    100f,
                    out _,
                    out _
                )
                && !WeepVolumetricMist.TryComputeDomainStripBounds(
                    500f,
                    1920f,
                    limited: true,
                    new Vector2(float.PositiveInfinity, 500f),
                    100f,
                    out _,
                    out _
                ),
            "TryComputeDomainStripBounds did not reject NaN/Infinity/edge strips."
        );

        bool validStrip = WeepVolumetricMist.TryComputeDomainStripBounds(
            500f,
            1920f,
            limited: true,
            new Vector2(50f, 500f),
            100f,
            out float left,
            out float right
        );
        Check(
            validStrip && left == 0f && MathF.Abs(right - 150f) < 0.001f,
            "TryComputeDomainStripBounds valid strip clamping mismatch."
        );
    }

    private static void RunUlt3DRenderHandleTests()
    {
        try
        {
            Ult3DRenderHandle.ResetSessionHealth();

            Ult3DRenderHandle.MarkRibbonCacheFrame(renderId: 1, index: 0, currentTick: 100);
            Check(
                Ult3DRenderHandle.RibbonCacheEntryCount == 1
                    && Ult3DRenderHandle.RibbonCacheValidForFrame,
                "Failed to seed ribbon cache for regression test."
            );

            Ult3DRenderHandle.RecordUltRenderFailure(
                "TestPass",
                new InvalidOperationException(),
                currentTick: 100
            );
            Check(
                Ult3DRenderHandle.RibbonCacheEntryCount == 0
                    && !Ult3DRenderHandle.RibbonCacheValidForFrame
                    && Ult3DRenderHandle.RenderErrorCooldown == 60,
                "RecordUltRenderFailure did not clear ribbon cache and arm cooldown."
            );

            bool sameTickFirst = Ult3DRenderHandle.CanAttemptUltRender(100);
            bool sameTickSecond = Ult3DRenderHandle.CanAttemptUltRender(100);
            Check(
                !sameTickFirst && !sameTickSecond && Ult3DRenderHandle.RenderErrorCooldown == 60,
                "CanAttemptUltRender decremented cooldown on the failure tick."
            );

            bool nextTickBefore = Ult3DRenderHandle.CanAttemptUltRender(101);
            bool nextTickAfter = Ult3DRenderHandle.CanAttemptUltRender(101);
            Check(
                !nextTickBefore && !nextTickAfter && Ult3DRenderHandle.RenderErrorCooldown == 59,
                "CanAttemptUltRender decremented cooldown more than once in the same tick."
            );

            for (uint t = 102; t <= 159; t++)
                _ = Ult3DRenderHandle.CanAttemptUltRender(t);

            Check(
                Ult3DRenderHandle.RenderErrorCooldown == 1,
                "Expected cooldown == 1 before final decrement tick."
            );

            bool decrementFirst = Ult3DRenderHandle.CanAttemptUltRender(160);
            bool decrementSecond = Ult3DRenderHandle.CanAttemptUltRender(160);
            Check(
                !decrementFirst && !decrementSecond && Ult3DRenderHandle.RenderErrorCooldown == 0,
                "CanAttemptUltRender allowed a same-tick retry after decrementing 1 -> 0."
            );

            Check(
                Ult3DRenderHandle.CanAttemptUltRender(161),
                "Ult3DRenderHandle did not recover on the tick after cooldown reached 0."
            );

            Ult3DRenderHandle.ResetSessionHealth();
            uint failTick = 200;
            for (int failure = 1; failure <= 5; failure++)
            {
                Ult3DRenderHandle.RecordUltRenderFailure(
                    "BreakerTest",
                    new InvalidOperationException(),
                    failTick
                );
                if (failure < 5)
                {
                    for (uint t = failTick + 1; t < failTick + 60; t++)
                        Check(
                            !Ult3DRenderHandle.CanAttemptUltRender(t),
                            "Circuit breaker allowed attempt during cooldown."
                        );
                    uint zeroTick = failTick + 60;
                    bool zeroFirst = Ult3DRenderHandle.CanAttemptUltRender(zeroTick);
                    bool zeroSecond = Ult3DRenderHandle.CanAttemptUltRender(zeroTick);
                    Check(
                        !zeroFirst && !zeroSecond,
                        "Circuit breaker allowed half-frame retry on 1 -> 0 tick."
                    );
                    failTick = zeroTick + 1;
                    Check(
                        Ult3DRenderHandle.CanAttemptUltRender(failTick),
                        "Expected clean retry tick after cooldown."
                    );
                }
            }
            Check(
                !Ult3DRenderHandle.IsUltShaderAndRenderHealthy
                    && !Ult3DRenderHandle.CanAttemptUltRender(failTick + 1000),
                "Circuit breaker failed to trip after 5 consecutive failures."
            );
        }
        finally
        {
            Ult3DRenderHandle.ResetSessionHealth();
        }
    }

    private static void RunUlt3DRenderHandleEdgeTickTests()
    {
        try
        {
            Ult3DRenderHandle.ResetSessionHealth();
            Check(
                Ult3DRenderHandle.CanAttemptUltRender(0)
                    && Ult3DRenderHandle.BeforePassSucceededTick == -1,
                "Tick 0 must be allowed after ResetSessionHealth."
            );

            Ult3DRenderHandle.RecordUltRenderFailure(
                "TickZeroTest",
                new InvalidOperationException(),
                currentTick: 0
            );
            Check(
                !Ult3DRenderHandle.CanAttemptUltRender(0)
                    && Ult3DRenderHandle.RenderErrorCooldown == 60,
                "Failure on tick 0 must stay blocked without decrementing on tick 0."
            );
            Check(
                !Ult3DRenderHandle.CanAttemptUltRender(1)
                    && Ult3DRenderHandle.RenderErrorCooldown == 59,
                "Cooldown after tick 0 failure must decrement on tick 1."
            );

            Ult3DRenderHandle.ResetSessionHealth();
            Ult3DRenderHandle.RecordUltRenderFailure(
                "WrapTest",
                new InvalidOperationException(),
                currentTick: uint.MaxValue
            );
            Check(
                !Ult3DRenderHandle.CanAttemptUltRender(uint.MaxValue)
                    && Ult3DRenderHandle.RenderErrorCooldown == 60,
                "Failure on uint.MaxValue must stay blocked without decrementing on same tick."
            );
            Check(
                !Ult3DRenderHandle.CanAttemptUltRender(0)
                    && Ult3DRenderHandle.RenderErrorCooldown == 59,
                "Tick wrap uint.MaxValue -> 0 must decrement cooldown once."
            );
            for (uint t = 1; t <= 58; t++)
                _ = Ult3DRenderHandle.CanAttemptUltRender(t);
            Check(
                Ult3DRenderHandle.RenderErrorCooldown == 1,
                "Expected cooldown == 1 before wrap recovery tick 59."
            );
            bool tick59First = Ult3DRenderHandle.CanAttemptUltRender(59);
            bool tick59Second = Ult3DRenderHandle.CanAttemptUltRender(59);
            Check(
                !tick59First
                    && !tick59Second
                    && Ult3DRenderHandle.RenderErrorCooldown == 0
                    && Ult3DRenderHandle.CanAttemptUltRender(60),
                "Cooldown wrap sequence from uint.MaxValue did not recover cleanly."
            );

            Ult3DRenderHandle.ResetSessionHealth();
            RunUlt3DBeforePassTickTests();
        }
        finally
        {
            Ult3DRenderHandle.ResetSessionHealth();
        }
    }

    private static void RunUlt3DBeforePassTickTests()
    {
        Ult3DRenderHandle.RecordUltRenderFailure(
            "BeforePassSeed",
            new InvalidOperationException(),
            currentTick: 10
        );
        Check(
            Ult3DRenderHandle.ConsecutiveRenderErrors == 1
                && Ult3DRenderHandle.BeforePassSucceededTick == -1,
            "Failure must increment consecutive errors and clear beforePassSucceededTick."
        );
        Ult3DRenderHandle.RecordBeforePassSuccess(0);
        Check(
            Ult3DRenderHandle.BeforePassSucceededTick == 0,
            "beforePassSucceededTick must record tick 0 distinctly from sentinel -1."
        );
        Ult3DRenderHandle.RecordAfterPassSuccess(1);
        Check(
            Ult3DRenderHandle.ConsecutiveRenderErrors == 1
                && Ult3DRenderHandle.BeforePassSucceededTick == 0,
            "Mismatched after-pass tick must not clear consecutive errors."
        );
        Ult3DRenderHandle.RecordAfterPassSuccess(0);
        Check(
            Ult3DRenderHandle.ConsecutiveRenderErrors == 0
                && Ult3DRenderHandle.BeforePassSucceededTick == -1,
            "Matching after-pass tick 0 must reset consecutive errors and sentinel."
        );

        Ult3DRenderHandle.RecordUltRenderFailure(
            "BeforePassClearedSeed",
            new InvalidOperationException(),
            currentTick: 11
        );
        Ult3DRenderHandle.RecordBeforePassSuccess(12);
        Ult3DRenderHandle.RecordUltRenderFailure(
            "BeforePassInvalidated",
            new InvalidOperationException(),
            currentTick: 12
        );
        Ult3DRenderHandle.RecordAfterPassSuccess(12);
        Check(
            Ult3DRenderHandle.ConsecutiveRenderErrors == 2
                && Ult3DRenderHandle.BeforePassSucceededTick == -1,
            "Failure after before-pass must prevent same-tick after-pass from resetting errors."
        );
    }

    private static void RunFilterCountAccessorTest()
    {
        var manager = new FilterManager();
        ref int count = ref NihilityDomainSystem.GetActiveFilterCount(manager);
        Check(count == 0, "GetActiveFilterCount did not return initial 0.");
        count = 2;
        Check(
            NihilityDomainSystem.GetActiveFilterCount(manager) == 2,
            "GetActiveFilterCount did not return a writable field ref."
        );
    }

    private static void RunUnregisterSceneEffectsTests()
    {
        const string filterKey = "Wave5TestFilter";
        const string lowFilterKey = "Wave5TestLowFilter";
        const string skyKey = "Wave5TestSky";

        var filterManager = new FilterManager();
        var skyManager = new SkyManager();
        var countedFilter = new Filter(new ScreenShaderData("TestPass"), EffectPriority.VeryHigh);
        var lowFilter = new Filter(new ScreenShaderData("TestPass"), EffectPriority.VeryLow);
        var sky = new TestCustomSky();

        try
        {
            ref EffectPriority threshold = ref NihilityDomainSystem.GetPriorityThreshold(
                filterManager
            );
            threshold = EffectPriority.Medium;

            filterManager[filterKey] = countedFilter;
            filterManager.Activate(filterKey, Vector2.Zero);
            filterManager[lowFilterKey] = lowFilter;
            filterManager.Activate(lowFilterKey, Vector2.Zero);

            Check(
                NihilityDomainSystem.GetActiveFilterCount(filterManager) == 1
                    && NihilityDomainSystem.GetEffects(filterManager)?.ContainsKey(filterKey)
                        == true
                    && NihilityDomainSystem.GetActiveFilters(filterManager)?.Contains(countedFilter)
                        == true
                    && NihilityDomainSystem.GetActiveFilters(filterManager)?.Contains(lowFilter)
                        == true,
                "Failed to seed FilterManager for UnregisterFilter regression test."
            );

            NihilityDomainSystem.UnregisterFilter(filterManager, lowFilterKey);
            Check(
                !lowFilter.IsActive()
                    && NihilityDomainSystem.GetEffects(filterManager)?.ContainsKey(lowFilterKey)
                        == false
                    && NihilityDomainSystem.GetActiveFilters(filterManager)?.Contains(lowFilter)
                        == false
                    && NihilityDomainSystem.GetActiveFilterCount(filterManager) == 1,
                "UnregisterFilter mishandled below-threshold active filter removal."
            );

            NihilityDomainSystem.UnregisterFilter(filterManager, filterKey);
            Check(
                !countedFilter.IsActive()
                    && NihilityDomainSystem.GetEffects(filterManager)?.ContainsKey(filterKey)
                        == false
                    && NihilityDomainSystem.GetActiveFilters(filterManager)?.Contains(countedFilter)
                        == false
                    && NihilityDomainSystem.GetActiveFilterCount(filterManager) == 0,
                "UnregisterFilter did not remove counted active filter or decrement count."
            );

            skyManager[skyKey] = sky;
            skyManager.Activate(skyKey, Vector2.Zero);
            Check(
                sky.IsActive()
                    && NihilityDomainSystem.GetEffects(skyManager)?.ContainsKey(skyKey) == true
                    && NihilityDomainSystem.GetActiveSkies(skyManager)?.Contains(sky) == true,
                "Failed to seed SkyManager for UnregisterSky regression test."
            );

            NihilityDomainSystem.UnregisterSky(skyManager, skyKey);
            Check(
                !sky.IsActive()
                    && sky.ResetCalls == 1
                    && NihilityDomainSystem.GetEffects(skyManager)?.ContainsKey(skyKey) == false
                    && NihilityDomainSystem.GetActiveSkies(skyManager)?.Contains(sky) == false,
                "UnregisterSky did not reset/deactivate/remove sky entry."
            );
        }
        finally
        {
            NihilityDomainSystem.UnregisterFilter(filterManager, lowFilterKey);
            NihilityDomainSystem.UnregisterFilter(filterManager, filterKey);
            NihilityDomainSystem.UnregisterSky(skyManager, skyKey);
        }
    }

    private static void RunUnregisterEdgeCaseTests()
    {
        const string nullSkyKey = "Wave5NullSky";
        const string nullFilterKey = "Wave5NullFilter";
        const string throwingSkyKey = "Wave5ThrowingSky";

        var filterManager = new FilterManager();
        var skyManager = new SkyManager();
        try
        {
            NihilityDomainSystem.UnregisterSky(skyManager, null);
            NihilityDomainSystem.UnregisterSky(skyManager, "");
            NihilityDomainSystem.UnregisterSky(skyManager, "MissingSkyKey");
            NihilityDomainSystem.UnregisterFilter(filterManager, null);
            NihilityDomainSystem.UnregisterFilter(filterManager, "");
            NihilityDomainSystem.UnregisterFilter(filterManager, "MissingFilterKey");

            NihilityDomainSystem.GetEffects(skyManager)![nullSkyKey] = null!;
            NihilityDomainSystem.GetEffects(filterManager)![nullFilterKey] = null!;
            NihilityDomainSystem.UnregisterSky(skyManager, nullSkyKey);
            NihilityDomainSystem.UnregisterFilter(filterManager, nullFilterKey);
            Check(
                NihilityDomainSystem.GetEffects(skyManager)?.ContainsKey(nullSkyKey) == false
                    && NihilityDomainSystem.GetEffects(filterManager)?.ContainsKey(nullFilterKey)
                        == false,
                "UnregisterSky/UnregisterFilter did not remove null effect entries."
            );

            var throwingSky = new ThrowingResetSky();
            skyManager[throwingSkyKey] = throwingSky;
            skyManager.Activate(throwingSkyKey, Vector2.Zero);
            bool threw = false;
            try
            {
                NihilityDomainSystem.UnregisterSky(skyManager, throwingSkyKey);
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }
            Check(
                threw
                    && NihilityDomainSystem.GetEffects(skyManager)?.ContainsKey(throwingSkyKey)
                        == false
                    && NihilityDomainSystem.GetActiveSkies(skyManager)?.Contains(throwingSky)
                        == false,
                "UnregisterSky leaked sky entry when Reset() threw."
            );
        }
        finally
        {
            NihilityDomainSystem.UnregisterFilter(filterManager, nullFilterKey);
            NihilityDomainSystem.UnregisterSky(skyManager, nullSkyKey);
            NihilityDomainSystem.UnregisterSky(skyManager, throwingSkyKey);
        }

        RunUnregisterFilterEdgeCases();
    }

    private static void RunUnregisterFilterEdgeCases()
    {
        const string inactiveListedKey = "Wave5InactiveListedFilter";
        const string underflowKey = "Wave5UnderflowFilter";
        var filterManager = new FilterManager();
        try
        {
            NihilityDomainSystem.GetPriorityThreshold(filterManager) = EffectPriority.Medium;

            var inactiveListed = new Filter(
                new ScreenShaderData("TestPass"),
                EffectPriority.VeryHigh
            );
            filterManager[inactiveListedKey] = inactiveListed;
            NihilityDomainSystem.GetActiveFilters(filterManager)!.AddLast(inactiveListed);
            NihilityDomainSystem.GetActiveFilterCount(filterManager) = 1;
            NihilityDomainSystem.UnregisterFilter(filterManager, inactiveListedKey);
            Check(
                NihilityDomainSystem.GetEffects(filterManager)?.ContainsKey(inactiveListedKey)
                    == false
                    && NihilityDomainSystem
                        .GetActiveFilters(filterManager)
                        ?.Contains(inactiveListed) == false
                    && NihilityDomainSystem.GetActiveFilterCount(filterManager) == 0,
                "UnregisterFilter did not clean up inactive-but-listed filter and decrement count."
            );

            var underflowFilter = new Filter(
                new ScreenShaderData("TestPass"),
                EffectPriority.VeryHigh
            );
            filterManager[underflowKey] = underflowFilter;
            NihilityDomainSystem.GetActiveFilters(filterManager)!.AddLast(underflowFilter);
            NihilityDomainSystem.GetActiveFilterCount(filterManager) = 0;
            NihilityDomainSystem.UnregisterFilter(filterManager, underflowKey);
            Check(
                NihilityDomainSystem.GetEffects(filterManager)?.ContainsKey(underflowKey) == false
                    && NihilityDomainSystem
                        .GetActiveFilters(filterManager)
                        ?.Contains(underflowFilter) == false
                    && NihilityDomainSystem.GetActiveFilterCount(filterManager) == 0,
                "UnregisterFilter allowed _activeFilterCount to underflow below 0."
            );
        }
        finally
        {
            NihilityDomainSystem.UnregisterFilter(filterManager, inactiveListedKey);
            NihilityDomainSystem.UnregisterFilter(filterManager, underflowKey);
        }
    }

    private static bool CanBuildRing(int width, int height, float progress) =>
        WeepDualFieldDistortionSystem.TryBuildScreenBreakRing(
            width,
            height,
            progress,
            out _,
            out _,
            out _,
            out _
        );

    private static void RunQueueScreenBreakGuardTests()
    {
        bool savedDedServ = Main.dedServ;
        bool savedMenu = Main.gameMenu;
        int savedWidth = Main.screenWidth;
        int savedHeight = Main.screenHeight;
        try
        {
            Check(
                !CanBuildRing(0, 1080, 0.5f)
                    && !CanBuildRing(1920, 0, 0.5f)
                    && !CanBuildRing(1920, -10, 0.5f)
                    && !CanBuildRing(1920, 1080, float.NaN)
                    && !CanBuildRing(1920, 1080, float.PositiveInfinity)
                    && !CanBuildRing(1920, 1080, 0f)
                    && !CanBuildRing(1920, 1080, -0.25f)
                    && !CanBuildRing(1920, 1080, ScreenBreakEnvelope.CrimsonStart),
                "TryBuildScreenBreakRing accepted degenerate, non-finite, or zero-radius inputs."
            );

            Check(
                WeepDualFieldDistortionSystem.TryBuildScreenBreakRing(
                    1920,
                    1080,
                    0.25f,
                    out Vector2 center,
                    out float radius,
                    out float thickness,
                    out float strength
                )
                    && WeepVolumetricMist.IsValidCircle(center, radius)
                    && float.IsFinite(thickness)
                    && thickness > 0f
                    && float.IsFinite(strength)
                    && strength > 0f,
                "TryBuildScreenBreakRing rejected a valid screen-break ring."
            );

            Main.dedServ = false;
            Main.gameMenu = false;
            ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
            Main.screenWidth = 0;
            Main.screenHeight = 1080;
            ScreenBreakFinisherSystem.UpdateProgress(0, 0.25f, Vector2.Zero, false);
            Check(
                !WeepDualFieldDistortionSystem.QueueScreenBreak(),
                "QueueScreenBreak did not reject zero screenWidth."
            );

            Main.screenWidth = 1920;
            Main.screenHeight = 1080;
            ScreenBreakFinisherSystem.UpdateProgress(0, float.NaN, Vector2.Zero, false);
            Check(
                !WeepDualFieldDistortionSystem.QueueScreenBreak(),
                "QueueScreenBreak did not reject NaN progress."
            );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            Main.screenWidth = savedWidth;
            Main.screenHeight = savedHeight;
            Main.gameMenu = savedMenu;
            Main.dedServ = savedDedServ;
        }
    }

    private sealed class ThrowingResetSky : CustomSky
    {
        private bool _active;

        public override void Activate(Vector2 position, params object[] args) => _active = true;

        public override void Deactivate(params object[] args) => _active = false;

        public override bool IsActive() => _active;

        public override void Reset() => throw new InvalidOperationException("reset boom");

        public override void Update(GameTime gameTime) { }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth) { }
    }

    private sealed class TestCustomSky : CustomSky
    {
        private bool _active;

        internal int ResetCalls { get; private set; }

        public override void Activate(Vector2 position, params object[] args) => _active = true;

        public override void Deactivate(params object[] args) => _active = false;

        public override bool IsActive() => _active;

        public override void Reset()
        {
            _active = false;
            ResetCalls++;
        }

        public override void Update(GameTime gameTime) { }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth) { }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
