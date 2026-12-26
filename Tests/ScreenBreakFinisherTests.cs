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
        CheckPresentationEnvelope();
        CheckSnapshotQualityAndCoverage();
        CheckFocal();
        CheckFractureSettings();
        CheckLifecycle(false);
        CheckLifecycle(true);
        CheckTimeoutAndCancel();
        CheckHeldDomainSnapshot();
        CheckV70MeshData();
        CheckHotMixEnvelope();
        CheckSnapSeconds();
        CheckMeshResourceCleanup();
        CheckOffscreenReset();
        CheckShardClipTransform();
        CheckCenteredDomainSplit();
        CheckLosslessTexturePack();
        CheckRidgeSurge();
        CheckDetonationJuiceAndMaskGuards();
    }

    private static void CheckPresentationEnvelope()
    {
        var initial = new ScreenBreakEnvelope(0f, new Vector2(3f, 4f), false, true, true);
        Check(initial.UseGrabPass && !initial.ShowCrater, "initial grab pass");
        var crater = initial with { Progress = ScreenBreakFinisherTuning.CraterStart };
        Check(crater.UseGrabPass && crater.ShowCrater, "crater boundary");
        var crimson = initial with { Progress = ScreenBreakFinisherTuning.CrimsonStart };
        Check(!crimson.UseGrabPass && !crimson.ShowCrater, "crimson boundary");
        var aftermath = crater with { Aftermath = true };
        Check(!aftermath.UseGrabPass && !aftermath.ShowCrater, "aftermath phase");
        Check(
            initial.FocalWorld == new Vector2(3f, 4f) && initial.Fast && initial.SoftenFlashes,
            "presentation flags"
        );
        Check(initial.Progress == 0f && !initial.Aftermath, "envelope is unchanged by copies");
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
        Check(ScreenBreakFinisherSystem.ClampFocal() == new Vector2(.5f, .5f), "focal centered");
    }

    private static void CheckLifecycle(bool fast)
    {
        try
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
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
        }
    }

    private static void CheckTimeoutAndCancel()
    {
        try
        {
            ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
            for (int i = 0; i < ScreenBreakFinisherTuning.StaleTicks; i++)
                ScreenBreakFinisherSystem.Tick();
            Check(!ScreenBreakFinisherSystem.IsHoldingDomainFull(), "stale fracture expires");
            ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
            ScreenBreakFinisherSystem.Cancel(0);
            Check(!ScreenBreakFinisherSystem.IsHoldingDomainFull(), "cancel fracture");
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
        }
    }

    private static void CheckHeldDomainSnapshot()
    {
        Vector2 oldOrigin = NihilityDomainSystem.DomainRevealOrigin;
        try
        {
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
            Check(
                ScreenBreakFinisherSystem.IsHoldingDomainFull(),
                "other owner cannot cancel hold"
            );
            ScreenBreakFinisherSystem.Cancel(0);
            Check(!ScreenBreakFinisherSystem.IsHoldingDomainFull(), "owner cancels hold");
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            NihilityDomainSystem.DomainRevealOrigin = oldOrigin;
        }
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
        bool foundJitter = false;
        for (int i = 0; i < geometry.ShardCount; i++)
        {
            ChrysosPrismAnimMeta meta = geometry.GetAnimationMeta(i);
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
            foreach (
                float seconds in new[]
                {
                    ScreenBreakMeshTuning.AnimationStartSec,
                    13.4f,
                    ScreenBreakFinisherTuning.Snap2EndSec,
                }
            )
            {
                ChrysosPrismTransform transform = ScreenBreakFinisherSystem.EvaluateTransform(
                    meta,
                    seconds
                );
                Check(
                    float.IsFinite(transform.Translation.X)
                        && float.IsFinite(transform.Translation.Y)
                        && float.IsFinite(transform.Translation.Z)
                        && float.IsFinite(transform.Rotation.X)
                        && float.IsFinite(transform.Rotation.Y)
                        && float.IsFinite(transform.Rotation.Z),
                    "v70 shard transform remains finite"
                );
            }
            foundJitter |= meta.JitterAmplitude > 0f;
        }
        Check(foundJitter, "v70 includes jitter");
    }

    private static void CheckHotMixEnvelope()
    {
        float dark = ScreenBreakFinisherSystem.EvaluateHotMix(
            ScreenBreakFinisherTuning.Snap2StartSec
        );
        float hot = ScreenBreakFinisherSystem.EvaluateHotMix(ScreenBreakMeshTuning.HotRiseEndSec);
        float crimson = ScreenBreakFinisherSystem.EvaluateHotMix(
            ScreenBreakMeshTuning.HotCoolEndSec
        );
        Check(dark >= 0f && dark < hot && hot <= 1f, "hot mix rises into white ignition");
        Check(crimson >= 0f && crimson < hot, "hot mix cools back to crimson");
        Check(
            ScreenBreakFinisherTuning.Snap2StartSec < ScreenBreakMeshTuning.HotRiseEndSec
                && ScreenBreakMeshTuning.HotRiseEndSec < ScreenBreakMeshTuning.HotCoolStartSec
                && ScreenBreakMeshTuning.HotCoolStartSec < ScreenBreakMeshTuning.HotCoolEndSec,
            "v70 time mapping anchors"
        );
    }

    private static void CheckSnapSeconds()
    {
        Check(
            MathF.Abs(
                ScreenBreakFinisherSystem.GetSnapSeconds(0f)
                    - ScreenBreakFinisherTuning.Snap2StartSec
            ) < 0.0001f,
            "snap lower clamp"
        );
        Check(
            MathF.Abs(
                ScreenBreakFinisherSystem.GetSnapSeconds(ScreenBreakFinisherTuning.CraterStart)
                    - ScreenBreakFinisherTuning.Snap2StartSec
            ) < 0.0001f,
            "snap start"
        );
        Check(
            MathF.Abs(
                ScreenBreakFinisherSystem.GetSnapSeconds(ScreenBreakFinisherTuning.CrimsonStart)
                    - ScreenBreakFinisherTuning.Snap2EndSec
            ) < 0.0001f,
            "snap end"
        );
        Check(
            MathF.Abs(
                ScreenBreakFinisherSystem.GetSnapSeconds(1f) - ScreenBreakFinisherTuning.Snap2EndSec
            ) < 0.0001f,
            "snap upper clamp"
        );
    }

    private static void CheckMeshResourceCleanup()
    {
        try
        {
            string path = Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "Data",
                "ScreenBreakShards.bin"
            );
            var geometry = ChrysosPrismShardGeometry.LoadFromBytes(File.ReadAllBytes(path));
            ScreenBreakFinisherSystem.ResetMeshResources();
            ScreenBreakFinisherSystem.SetShardGeometry(geometry);
            Check(ScreenBreakFinisherSystem.HasMeshResources, "mesh resources populated");
            ScreenBreakFinisherSystem.ResetMeshResources();
            Check(!ScreenBreakFinisherSystem.HasMeshResources, "mesh resources reset");
            ScreenBreakFinisherSystem.SetShardGeometry(geometry);
            Check(ScreenBreakFinisherSystem.HasMeshResources, "mesh resources repopulated");
            ScreenBreakFinisherSystem.ResetResources();
            Check(
                !ScreenBreakFinisherSystem.HasMeshResources,
                "ResetResources delegates to ResetMeshResources"
            );
        }
        finally
        {
            ScreenBreakFinisherSystem.ResetMeshResources();
        }
    }

    private static void CheckOffscreenReset()
    {
        ScreenBreakFinisherSystem.OffscreenReady = true;
        ScreenBreakFinisherSystem.ClearAll();
        Check(!ScreenBreakFinisherSystem.OffscreenReady, "clear resets offscreen readiness");
    }

    private static void CheckShardClipTransform()
    {
        Check(
            ScreenBreakFinisherSystem.CreateShardClipTransform(Vector2.Zero) == Matrix.Identity,
            "zero size clip transform"
        );
        foreach (
            Vector2 size in new[]
            {
                new Vector2(1920, 1080),
                new Vector2(2520, 1080),
                new Vector2(1440, 1080),
            }
        )
        {
            foreach (float angle in new[] { 0f, 0.7f, -1.1f })
                CheckClipParity(size, angle);
        }
    }

    private static void CheckClipParity(Vector2 size, float angle)
    {
        Vector4 line = new(.37f, .62f, MathF.Cos(angle), MathF.Sin(angle));
        Matrix transform = ScreenBreakFinisherSystem.CreateShardClipTransform(size, line);
        float aspect = size.X / size.Y;
        float cover = MathF.Min(1f, (16f / 9f) / MathF.Max(aspect, .001f));
        foreach (
            Vector2 art in new[]
            {
                Vector2.Zero,
                Vector2.UnitX,
                Vector2.UnitY,
                Vector2.One,
                new Vector2(.23f, .71f),
            }
        )
        {
            Vector2 clip = new(2f * art.X - 1f, 1f - 2f * art.Y);
            var screenClip = Vector2.Transform(clip, transform);
            Vector2 uv = new((screenClip.X + 1f) * .5f, (1f - screenClip.Y) * .5f);
            Vector2 delta = uv - new Vector2(line.X, line.Y);
            delta.X *= aspect;
            Vector2 direction = new(line.Z, line.W);
            Vector2 recovered = new(
                Vector2.Dot(delta, direction) / aspect,
                Vector2.Dot(delta, new Vector2(-direction.Y, direction.X))
            );
            recovered = recovered * cover + new Vector2(.5f);
            Check(Vector2.Distance(recovered, art) < .0001f, "clip transform inverts ScreenUV");
        }
    }

    private static void CheckCenteredDomainSplit()
    {
        bool prevDedServ = Terraria.Main.dedServ,
            prevMenu = Terraria.Main.gameMenu;
        try
        {
            Terraria.Main.dedServ = Terraria.Main.gameMenu = false;
            Vector2 far = new(9000f, -4000f);
            ScreenBreakFinisherSystem.Start(0, far, ushort.MaxValue, 0);
            ScreenBreakFinisherSystem.UpdateProgress(0, 0.6f, far, false);
            var (line, splitParams) = ScreenBreakFinisherSystem.GetDomainSplit(new(1920, 1080));
            Check(
                line == new Vector4(0.5f, 0.5f, 1f, 0f)
                    && MathF.Abs(splitParams.Y - 1f) < 0.0001f
                    && splitParams.X > 0f,
                "domain split stays centered and unrotated"
            );
            Check(
                ScreenBreakFinisherSystem.GetDomainSplit(Vector2.Zero).Line == Vector4.Zero,
                "zero viewport returns zero split"
            );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            Terraria.Main.dedServ = prevDedServ;
            Terraria.Main.gameMenu = prevMenu;
        }
    }

    private static void CheckLosslessTexturePack()
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Data",
            "ScreenBreakTextures.bin"
        );
        byte[][] layers = ScreenBreakTexturePack.DecompressRaw(
            File.ReadAllBytes(path),
            out int width,
            out int height
        );
        Check(
            layers.Length == ScreenBreakTexturePack.ExpectedCount
                && width == ScreenBreakTexturePack.ExpectedWidth
                && height == ScreenBreakTexturePack.ExpectedHeight,
            "CSBT dimensions and layer count"
        );
        int zeroAlphaRgbCount = 0;
        byte[] cavity = layers[2];
        for (int i = 0; i < cavity.Length; i += 4)
        {
            if (cavity[i + 3] == 0 && (cavity[i] != 0 || cavity[i + 1] != 0 || cavity[i + 2] != 0))
                zeroAlphaRgbCount++;
        }
        Check(zeroAlphaRgbCount > 1000, "CSBT preserves RGB when A == 0");
    }

    private static void CheckRidgeSurge()
    {
        float before = ScreenBreakFinisherSystem.EvaluateRidgeSurge(
            ScreenBreakMeshTuning.CollapseStartSec
        );
        float peak = ScreenBreakFinisherSystem.EvaluateRidgeSurge(ScreenBreakMeshTuning.MeltEndSec);
        Check(MathF.Abs(before - 1f) < 0.0001f && peak > before, "ridge surge ramps in phase 6");
    }

    private static void CheckDetonationJuiceAndMaskGuards()
    {
        Check(
            ScreenBreakFinisherSystem.ShouldTriggerDetonationJuice(
                false,
                false,
                false,
                out float spRumble,
                out float spBlur,
                out int spHitStop
            )
                && MathF.Abs(spRumble - 1f) < 0.0001f
                && MathF.Abs(spBlur - 1f) < 0.0001f
                && spHitStop == ScreenBreakFinisherTuning.DetonationHitStopTicks,
            "SP detonation juice full"
        );
        Check(
            !ScreenBreakFinisherSystem.ShouldTriggerDetonationJuice(
                true,
                false,
                false,
                out _,
                out _,
                out _
            ),
            "MP outside audience suppresses detonation juice"
        );
        Check(
            ScreenBreakFinisherSystem.ShouldTriggerDetonationJuice(
                true,
                true,
                true,
                out float softRumble,
                out float softBlur,
                out int softHitStop
            )
                && softRumble < 1f
                && softBlur < 1f
                && softHitStop == 0,
            "softened detonation scales rumble/blur and zeroes hitstop"
        );
        var pixels = new[] { new Color(255, 0, 0, 255) };
        Check(
            !ScreenBreakFinisherSystem.SampleMaskTear(null, 1, 1, new Vector2(0.5f), Vector4.One)
                && !ScreenBreakFinisherSystem.SampleMaskTear(
                    pixels,
                    1,
                    1,
                    new Vector2(float.NaN, 0.5f),
                    Vector4.One
                )
                && !ScreenBreakFinisherSystem.SampleMaskTear(
                    pixels,
                    1,
                    1,
                    new Vector2(1.1f, 0.5f),
                    Vector4.One
                )
                && ScreenBreakFinisherSystem.SampleMaskTear(
                    pixels,
                    1,
                    1,
                    new Vector2(0.5f),
                    Vector4.One
                ),
            "mask tear guard validation"
        );
        Check(
            !ScreenBreakFinisherSystem.AudienceContainsScreen(Vector2.Zero)
                && !ScreenBreakFinisherSystem.AudienceContainsScreen(new Vector2(float.NaN, 1080f)),
            "audience contains screen rejects invalid size"
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
