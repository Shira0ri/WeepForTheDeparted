using System;
using System.IO;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class ScreenBreakFinisherTests
{
    internal static void Run()
    {
        var config = new WeepClientConfig();
        Check(
            !config.UseClassicSheathFinisher && !config.SoftenScreenBreakFlashes,
            "config defaults"
        );
        Check(!ScreenBreakFinisherSystem.IsClassicSheathEnabled(), "headless classic default");
        Check(!ScreenBreakFinisherSystem.ClassicSheath(config), "screen break selected");
        config.UseClassicSheathFinisher = true;
        Check(ScreenBreakFinisherSystem.ClassicSheath(config), "classic sheath selected");
        Check(!ScreenBreakFinisherSystem.IsSoftenFlashesEnabled(), "headless softening default");
        config.SoftenScreenBreakFlashes = true;
        Check(ScreenBreakFinisherSystem.SoftenFlashes(config), "softening enabled");
        CheckSnapshotQualityAndCoverage();
        CheckFocal();
        CheckFractureSettings();
        CheckLifecycle(false);
        CheckLifecycle(true);
        CheckTimeoutAndCancel();
        CheckHeldDomainSnapshot();
        CheckV70MeshData();
        CheckHotMixEnvelope();
        CheckMeshResourceCleanup();
    }

    private static void CheckSnapshotQualityAndCoverage()
    {
        Check(
            ScreenBreakFinisherSystem.ShouldUseSnapshot(ChrysosVfxQuality.High, true),
            "high full coverage"
        );
        Check(
            ScreenBreakFinisherSystem.ShouldUseSnapshot(ChrysosVfxQuality.Medium, true),
            "medium full coverage"
        );
        Check(
            !ScreenBreakFinisherSystem.ShouldUseSnapshot(ChrysosVfxQuality.Low, true),
            "low fallback"
        );
        Check(
            !ScreenBreakFinisherSystem.ShouldUseSnapshot(ChrysosVfxQuality.High, false),
            "partial audience fallback"
        );
    }

    private static void CheckFractureSettings()
    {
        var settings = ScreenBreakFinisherSystem.CreateFractureSettings(
            new Vector2(30f, 40f),
            Matrix.Identity,
            false,
            -0.5f
        );
        Check(settings.Origin == new Vector2(30f, 40f), "fracture origin");
        Check(
            MathF.Abs(settings.SlashDirection.X - MathF.Cos(-0.5f)) < .0001f
                && MathF.Abs(settings.SlashDirection.Y - MathF.Sin(-0.5f)) < .0001f,
            "fracture follows supplied seam angle"
        );
        Check(
            ScreenBreakFinisherSystem
                .CreateFractureSettings(Vector2.Zero, Matrix.Identity, false)
                .SlashDirection == Vector2.UnitX,
            "missing angle uses horizontal fallback"
        );
        Check(
            settings.HoldTicks == 0
                && settings.Gravity == 0f
                && MathF.Abs(settings.Drag - ScreenBreakFinisherTuning.SnapshotDrag) < .0001f
                && settings.StylizedGlass,
            "snapshot shard motion"
        );
        Check(
            ScreenBreakFinisherSystem
                .CreateFractureSettings(Vector2.Zero, Matrix.Identity, true)
                .DurationTicks == ScreenBreakFinisherTuning.FastAftermathTicks,
            "fast fracture duration"
        );
    }

    private static void CheckFocal()
    {
        Vector2 size = new(100, 100);
        Check(
            ScreenBreakFinisherSystem.ClampFocal(
                new Vector2(-20, 200),
                Vector2.Zero,
                size,
                Matrix.Identity
            ) == new Vector2(.25f, .75f),
            "focal clamp"
        );
        Check(
            ScreenBreakFinisherSystem.ClampFocal(
                new Vector2(float.NaN, 0),
                Vector2.Zero,
                size,
                Matrix.Identity
            ) == new Vector2(.5f),
            "focal fallback"
        );
    }

    private static void CheckLifecycle(bool fast)
    {
        ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
        ScreenBreakFinisherSystem.UpdateProgress(0, .78f, Vector2.Zero, fast);
        Check(
            MathF.Abs(ScreenBreakFinisherSystem.Progress - .78f) < .0001f
                && ScreenBreakFinisherSystem.IsHoldingDomainFull(),
            "fracture progression"
        );
        ScreenBreakFinisherSystem.UpdateProgress(1, .9f, Vector2.Zero, fast);
        Check(MathF.Abs(ScreenBreakFinisherSystem.Progress - .78f) < .0001f, "owner isolation");
        ScreenBreakFinisherSystem.TriggerDetonation(0, Vector2.Zero);
        Check(
            ScreenBreakFinisherSystem.InAftermath
                && ScreenBreakFinisherSystem.ActiveShardCount
                    == ScreenBreakFinisherTuning.ShardCount,
            "burst spawn"
        );
        ScreenBreakFinisherSystem.Cancel(0);
        Check(ScreenBreakFinisherSystem.InAftermath, "aftermath survives cancellation");
        int hold = fast
            ? ScreenBreakFinisherTuning.FastDomainHoldTicks
            : ScreenBreakFinisherTuning.DomainHoldTicks;
        for (int i = 0; i < hold; i++)
            ScreenBreakFinisherSystem.Tick();
        Check(
            !ScreenBreakFinisherSystem.IsHoldingDomainFull()
                && ScreenBreakFinisherSystem.InAftermath,
            "domain release under washout"
        );
        int duration = fast
            ? ScreenBreakFinisherTuning.FastAftermathTicks
            : ScreenBreakFinisherTuning.AftermathTicks;
        for (int i = hold; i < duration; i++)
            ScreenBreakFinisherSystem.Tick();
        Check(
            !ScreenBreakFinisherSystem.InAftermath
                && ScreenBreakFinisherSystem.ActiveShardCount == 0,
            "aftermath expiry"
        );
    }

    private static void CheckTimeoutAndCancel()
    {
        ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
        for (int i = 0; i < ScreenBreakFinisherTuning.StaleTicks; i++)
            ScreenBreakFinisherSystem.Tick();
        Check(!ScreenBreakFinisherSystem.IsHoldingDomainFull(), "stale fracture expires");
        ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
        ScreenBreakFinisherSystem.Cancel(0);
        Check(!ScreenBreakFinisherSystem.IsHoldingDomainFull(), "cancel fracture");
    }

    private static void CheckHeldDomainSnapshot()
    {
        Vector2 oldOrigin = NihilityDomainSystem.DomainRevealOrigin;
        float expectedRadius = NihilityDomainSystem.ActiveAudienceMaxRadius;
        NihilityDomainSystem.DomainRevealOrigin = new Vector2(123f, 456f);
        ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
        NihilityDomainSystem.DomainRevealOrigin = Vector2.Zero;
        Check(
            ScreenBreakFinisherSystem.HeldDomainOrigin == new Vector2(123f, 456f),
            "held domain origin snapshot"
        );
        Check(
            MathF.Abs(ScreenBreakFinisherSystem.HeldDomainRadius - expectedRadius) < .0001f,
            "held domain radius snapshot"
        );
        ScreenBreakFinisherSystem.Cancel(1);
        Check(ScreenBreakFinisherSystem.IsHoldingDomainFull(), "other owner cannot cancel hold");
        ScreenBreakFinisherSystem.Cancel(0);
        Check(!ScreenBreakFinisherSystem.IsHoldingDomainFull(), "owner cancels hold");
        NihilityDomainSystem.DomainRevealOrigin = oldOrigin;
    }

    private static void CheckV70MeshData()
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Data",
            "ScreenBreakShards.bin"
        );
        var bytes = File.ReadAllBytes(path);
        var geometry = ChrysosPrismShardGeometry.LoadFromBytes(bytes);
        Check(geometry.ShardCount == ScreenBreakMeshTuning.ShardCount, "v70 shard count");
        Check(geometry.IndexCount > 0, "v70 indexed mesh data");
        var transforms = new ChrysosPrismTransform[geometry.ShardCount];
        var lighting = new ChrysosPrismLightingParams(
            Vector3.UnitZ,
            Vector3.Zero,
            Vector3.One,
            Vector3.One,
            Vector3.One,
            Vector3.One,
            Vector3.One,
            Vector3.One,
            1f,
            1f,
            1f,
            1f,
            1f,
            ScreenBreakFinisherTuning.HdrEncodeScale
        );
        geometry.BuildLitVertices(transforms, lighting);
        CheckV70Animation(geometry);
    }

    private static void CheckV70Animation(ChrysosPrismShardGeometry geometry)
    {
        ChrysosPrismAnimMeta meta = geometry.GetAnimationMeta(0);
        ChrysosPrismTransform initial = ScreenBreakFinisherSystem.EvaluateTransform(
            meta,
            ScreenBreakMeshTuning.AnimationStartSec
        );
        Check(
            initial.Translation.LengthSquared() < 0.000001f
                && MathF.Abs(initial.Rotation.X) < 0.0001f
                && MathF.Abs(initial.Rotation.Y) < 0.0001f
                && MathF.Abs(initial.Rotation.Z - meta.BaseRotationZ) < 0.0001f,
            "v70 animation has zero initial pull"
        );
        bool foundJitter = false;
        for (int i = 0; i < geometry.ShardCount; i++)
        {
            meta = geometry.GetAnimationMeta(i);
            if (meta.JitterAmplitude <= 0f)
                continue;
            ChrysosPrismTransform jittered = ScreenBreakFinisherSystem.EvaluateTransform(
                meta,
                13.4f
            );
            foundJitter =
                float.IsFinite(jittered.Translation.X)
                && float.IsFinite(jittered.Translation.Y)
                && float.IsFinite(jittered.Translation.Z)
                && float.IsFinite(jittered.Rotation.X)
                && float.IsFinite(jittered.Rotation.Y)
                && float.IsFinite(jittered.Rotation.Z);
            if (foundJitter)
                break;
        }
        Check(foundJitter, "v70 multi-axis jitter remains finite");
    }

    private static void CheckHotMixEnvelope()
    {
        float dark = ScreenBreakFinisherSystem.EvaluateHotMix(
            ScreenBreakFinisherTuning.Snap2StartSec
        );
        float hot = ScreenBreakFinisherSystem.EvaluateHotMix(
            ScreenBreakFinisherTuning.HotRiseEndSec
        );
        float crimson = ScreenBreakFinisherSystem.EvaluateHotMix(
            ScreenBreakFinisherTuning.HotCoolEndSec
        );
        Check(dark >= 0f && dark < hot && hot <= 1f, "hot mix rises into white ignition");
        Check(crimson >= 0f && crimson < hot, "hot mix cools back to crimson");
        Check(
            ScreenBreakFinisherTuning.Snap2StartSec < ScreenBreakFinisherTuning.HotRiseEndSec
                && ScreenBreakFinisherTuning.HotRiseEndSec
                    < ScreenBreakFinisherTuning.HotCoolStartSec
                && ScreenBreakFinisherTuning.HotCoolStartSec
                    < ScreenBreakFinisherTuning.HotCoolEndSec,
            "v70 time mapping anchors"
        );
    }

    private static void CheckMeshResourceCleanup()
    {
        ScreenBreakFinisherSystem.ResetMeshResources();
        Check(!ScreenBreakFinisherSystem.HasMeshResources, "mesh resources reset");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
