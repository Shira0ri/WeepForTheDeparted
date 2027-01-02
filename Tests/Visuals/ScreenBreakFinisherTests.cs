using System;
using System.IO;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Projectiles;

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
        CheckOffcenterEpicenterAndIsotropicAngle();
        CheckLeftSlashEpicenterAndDistortionParity();
        CheckResurgeCameraFramingAndFacingCodec();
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
            ScreenBreakGlassShards.ShouldUseSnapshot(ChrysosVfxQuality.High, true),
            "high full coverage"
        );
        Check(
            ScreenBreakGlassShards.ShouldUseSnapshot(ChrysosVfxQuality.Medium, true),
            "medium full coverage"
        );
        Check(
            !ScreenBreakGlassShards.ShouldUseSnapshot(ChrysosVfxQuality.Low, true),
            "low fallback"
        );
        Check(
            !ScreenBreakGlassShards.ShouldUseSnapshot(ChrysosVfxQuality.High, false),
            "partial audience fallback"
        );
    }

    private static void CheckFractureSettings()
    {
        var settings = ScreenBreakGlassShards.CreateFractureSettings(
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
            ScreenBreakGlassShards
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
            ScreenBreakGlassShards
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
        DomainPresentation.LiveSnapshot oldLive = DomainPresentation.CurrentLive;
        try
        {
            const float expectedRadius = 2800f;
            var live = new DomainPresentation.LiveSnapshot(
                IsDomainActive: true,
                IsPartialDomain: false,
                DomainIntensity: 1f,
                WorldDarkenAmount: 1f,
                DomainRevealActive: false,
                DomainClosingActive: false,
                DomainRevealOrigin: new Vector2(123f, 456f),
                DomainRevealRadius: expectedRadius,
                UltWaveActive: false,
                UltWaveClosingActive: false,
                UltWaveProgress: 1f,
                UltWaveOrigin: new Vector2(123f, 456f),
                UltWaveRadius: expectedRadius,
                ActiveAudienceMaxRadius: expectedRadius
            );
            DomainPresentation.PublishLive(in live);
            ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0);
            DomainPresentation.ClearLive();
            DomainPresentationFrame heldFrame = DomainPresentation.ResolveFrame();
            Check(
                heldFrame.IsHeldByBreak && heldFrame.RevealOrigin == new Vector2(123f, 456f),
                "held domain origin snapshot"
            );
            Check(
                MathF.Abs(heldFrame.RevealRadius - expectedRadius) < .0001f,
                "held domain radius snapshot"
            );
            ScreenBreakFinisherSystem.Cancel(1);
            Check(
                ScreenBreakFinisherSystem.IsHoldingDomainFull()
                    && DomainPresentation.IsHoldingDomainFull,
                "other owner cannot cancel hold"
            );
            ScreenBreakFinisherSystem.Cancel(0);
            Check(
                !ScreenBreakFinisherSystem.IsHoldingDomainFull()
                    && !DomainPresentation.IsHoldingDomainFull,
                "owner cancels hold"
            );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            DomainPresentation.PublishLive(in oldLive);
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
            ChrysosPrismTransform initial = ScreenBreakShardMesh.EvaluateTransform(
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
                ChrysosPrismTransform transform = ScreenBreakShardMesh.EvaluateTransform(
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
        float dark = ScreenBreakShardMesh.EvaluateHotMix(ScreenBreakFinisherTuning.Snap2StartSec);
        float hot = ScreenBreakShardMesh.EvaluateHotMix(ScreenBreakMeshTuning.HotRiseEndSec);
        float crimson = ScreenBreakShardMesh.EvaluateHotMix(ScreenBreakMeshTuning.HotCoolEndSec);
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
                ScreenBreakShardMesh.GetSnapSeconds(0f) - ScreenBreakFinisherTuning.Snap2StartSec
            ) < 0.0001f,
            "snap lower clamp"
        );
        Check(
            MathF.Abs(
                ScreenBreakShardMesh.GetSnapSeconds(ScreenBreakFinisherTuning.CraterStart)
                    - ScreenBreakFinisherTuning.Snap2StartSec
            ) < 0.0001f,
            "snap start"
        );
        Check(
            MathF.Abs(
                ScreenBreakShardMesh.GetSnapSeconds(ScreenBreakFinisherTuning.CrimsonStart)
                    - ScreenBreakFinisherTuning.Snap2EndSec
            ) < 0.0001f,
            "snap end"
        );
        Check(
            MathF.Abs(
                ScreenBreakShardMesh.GetSnapSeconds(1f) - ScreenBreakFinisherTuning.Snap2EndSec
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
            ScreenBreakShardMesh.ResetResources();
            ScreenBreakShardMesh.SetShardGeometry(geometry);
            Check(ScreenBreakShardMesh.HasMeshResources, "mesh resources populated");
            ScreenBreakShardMesh.ResetResources();
            Check(!ScreenBreakShardMesh.HasMeshResources, "mesh resources reset");
            ScreenBreakShardMesh.SetShardGeometry(geometry);
            Check(ScreenBreakShardMesh.HasMeshResources, "mesh resources repopulated");
            ScreenBreakFinisherSystem.ResetResources();
            Check(
                !ScreenBreakShardMesh.HasMeshResources,
                "ResetResources delegates to ResetMeshResources"
            );
        }
        finally
        {
            ScreenBreakShardMesh.ResetResources();
        }
    }

    private static void CheckOffscreenReset()
    {
        ScreenBreakShardMesh.OffscreenReady = true;
        ScreenBreakFinisherSystem.ClearAll();
        Check(!ScreenBreakShardMesh.OffscreenReady, "clear resets offscreen readiness");
    }

    private static void CheckShardClipTransform()
    {
        Check(
            ScreenBreakKinetics.CreateShardClipTransform(Vector2.Zero, Vector4.Zero)
                == Matrix.Identity,
            "zero size clip transform"
        );
        foreach (
            Vector2 size in new[]
            {
                new Vector2(1920, 1080),
                new Vector2(1920, 1200),
                new Vector2(2560, 1080),
                new Vector2(1440, 1080),
            }
        )
        {
            foreach (int facing in new[] { 1, -1 })
                CheckClipParity(size, facing);
        }
    }

    private static void CheckClipParity(Vector2 size, int facing)
    {
        var (line, _) = ScreenBreakKinetics.ComputeDomainSplit(true, false, 0.6f, facing, size);
        Matrix transform = ScreenBreakKinetics.CreateShardClipTransform(size, line);
        Matrix legacyTransform = ScreenBreakKinetics.CreateShardClipTransform(
            size,
            new Vector4(0.5f, 0.5f, facing < 0 ? -1f : 1f, 0f)
        );
        Check(
            transform == legacyTransform,
            $"clip transform matches legacy zero-W fallback on {size} facing {facing}"
        );

        // Verify smooth HLSL ArtToScreenScale and SplitSignX parity
        Vector2 artToScreen = new(
            line.Z / (line.Z * line.Z + 1e-6f),
            line.W / (line.W * line.W + 1e-6f)
        );
        Check(
            MathF.Abs(artToScreen.X * line.Z - 1f) < 1e-4f
                && MathF.Abs(artToScreen.Y * line.W - 1f) < 1e-4f,
            $"ArtToScreenScale inverts uSplitLine.zw on {size} facing {facing}"
        );
        float splitSignX = line.Z / MathF.Sqrt(line.Z * line.Z + 1e-8f);
        Check(
            MathF.Abs(splitSignX - (facing < 0 ? -1f : 1f)) < 1e-5f,
            $"SplitSignX matches facing sign on {size} facing {facing}"
        );

        float aspect = size.X / size.Y;
        float projScaleX = ScreenBreakFinisherTuning.CoverAspect / aspect;
        foreach (
            Vector2 art in new[]
            {
                Vector2.Zero,
                Vector2.UnitX,
                Vector2.UnitY,
                Vector2.One,
                new Vector2(
                    ScreenBreakFinisherTuning.CanonicalEpicenterX,
                    ScreenBreakFinisherTuning.CanonicalEpicenterY
                ),
                new Vector2(.23f, .71f),
            }
        )
        {
            Vector2 projectedClip = new((2f * art.X - 1f) * projScaleX, 1f - 2f * art.Y);
            var screenClip = Vector2.Transform(projectedClip, transform);
            Vector2 uv = new((screenClip.X + 1f) * .5f, (1f - screenClip.Y) * .5f);
            Vector2 recovered = ScreenBreakKinetics.ScreenUvToArtUv(uv, size, facing);
            Vector2 hlslArt = new((uv.X - line.X) * line.Z + 0.5f, (uv.Y - line.Y) * line.W + 0.5f);
            Check(
                Vector2.Distance(recovered, art) < .0001f
                    && Vector2.Distance(hlslArt, art) < .0001f,
                "clip transform and HLSL ScreenUV invert ArtUV"
            );
            Vector2 roundTrip = ScreenBreakKinetics.ArtUvToScreenUv(art, size, facing);
            Check(
                Vector2.Distance(roundTrip, uv) < .0001f,
                "ArtUvToScreenUv matches clip transform"
            );
        }
    }

    private static void CheckOffcenterEpicenterAndIsotropicAngle()
    {
        Vector2 artEpicenter = new(
            ScreenBreakFinisherTuning.CanonicalEpicenterX,
            ScreenBreakFinisherTuning.CanonicalEpicenterY
        );
        Vector2 artDelta = new(
            MathF.Cos(ScreenBreakFinisherTuning.SlashAngleRad)
                / ScreenBreakFinisherTuning.CanonicalWidth,
            MathF.Sin(ScreenBreakFinisherTuning.SlashAngleRad)
                / ScreenBreakFinisherTuning.CanonicalHeight
        );
        Vector2 artNext = artEpicenter + artDelta * 200f;

        foreach (
            Vector2 size in new[]
            {
                new Vector2(1920, 1080),
                new Vector2(1920, 1200),
                new Vector2(2560, 1080),
                new Vector2(1440, 1080),
            }
        )
        {
            foreach (int facing in new[] { 1, -1 })
            {
                Vector2 p0 = ScreenBreakKinetics.GetEpicenterScreenPos(size, facing);
                Vector2 p1 = ScreenBreakKinetics.ArtUvToScreenUv(artNext, size, facing) * size;
                float expectedAngle = ScreenBreakKinetics.GetSeamAngle(facing);
                Vector2 screenDir = p1 - p0;
                float actualAngle = MathF.Atan2(
                    facing < 0 ? -screenDir.Y : screenDir.Y,
                    facing < 0 ? -screenDir.X : screenDir.X
                );
                Check(
                    MathF.Abs(actualAngle - expectedAngle) < 0.0005f,
                    $"isotropic cover preserves +-11.5 deg seam angle on {size} facing {facing}"
                );
            }
        }

        Vector2 screen16x9 = new(1920f, 1080f);
        Vector2 epRight = ScreenBreakKinetics.GetEpicenterScreenPos(screen16x9, 1);
        Vector2 epLeft = ScreenBreakKinetics.GetEpicenterScreenPos(screen16x9, -1);
        Check(
            MathF.Abs(epRight.X - 680f) < 0.01f
                && MathF.Abs(epRight.Y - 456f) < 0.01f
                && MathF.Abs(epLeft.X - 1240f) < 0.01f
                && MathF.Abs(epLeft.Y - 456f) < 0.01f,
            "epicenter mirrors cleanly between (680,456) and (1240,456) on 1080p"
        );

        Vector2 screenPos = new(4000f, 2000f);
        foreach (float zoom in new[] { 1.0f, 1.5f, 2.0f })
        {
            Vector2 half = screen16x9 * 0.5f;
            Matrix view =
                Matrix.CreateTranslation(-half.X, -half.Y, 0f)
                * Matrix.CreateScale(zoom, zoom, 1f)
                * Matrix.CreateTranslation(half.X, half.Y, 0f);
            var (worldCenter, worldAngle) = ScreenBreakKinetics.GetResurgeSeamWorld(
                screenPos,
                screen16x9,
                view,
                -1,
                Vector2.Zero
            );
            var reprojected = Vector2.Transform(worldCenter - screenPos, view);
            Check(
                Vector2.Distance(reprojected, epLeft) < 0.01f,
                $"zoom {zoom} unprojection reprojects onto exact epicenter"
            );
            Check(
                MathF.Abs(worldAngle - ScreenBreakKinetics.GetSeamAngle(-1)) < 0.0005f,
                $"zoom {zoom} preserves exact mirrored seam angle"
            );
        }
    }

    private static void CheckResurgeCameraFramingAndFacingCodec()
    {
        Check(
            UltimateStrikePlanner.DecodeResurgeFacingVariant(
                UltimateStrikePlanner.EncodeResurgeFacingVariant(1)
            ) == 1
                && UltimateStrikePlanner.DecodeResurgeFacingVariant(
                    UltimateStrikePlanner.EncodeResurgeFacingVariant(-1)
                ) == -1,
            "resurge facing cue variant round-trip"
        );

        var leftNpc = new Terraria.NPC
        {
            position = new Vector2(18000f, 8000f),
            width = 32,
            height = 32,
        };
        var rightNpc = new Terraria.NPC
        {
            position = new Vector2(22000f, 8000f),
            width = 32,
            height = 32,
        };
        var nearNpc = new Terraria.NPC
        {
            position = new Vector2(19986f, 8000f),
            width = 32,
            height = 32,
        };
        Vector2 origin = new(20000f, 8000f);
        Check(
            UltimateStrikePlanner.ResolveResurgeFacingDir(1, origin, leftNpc) == -1
                && UltimateStrikePlanner.ResolveResurgeFacingDir(-1, origin, rightNpc) == 1
                && UltimateStrikePlanner.ResolveResurgeFacingDir(-1, origin, nearNpc) == -1
                && UltimateStrikePlanner.ResolveResurgeFacingDir(1, origin, null) == 1,
            "resurge facing re-orients toward primary target and preserves facing on null/near"
        );

        int prevMaxX = Terraria.Main.maxTilesX;
        int prevMaxY = Terraria.Main.maxTilesY;
        int prevW = Terraria.Main.screenWidth;
        int prevH = Terraria.Main.screenHeight;
        try
        {
            Terraria.Main.maxTilesX = 4200;
            Terraria.Main.maxTilesY = 1200;
            Vector2 targetWorld = new(21250f, 7640f);
            CheckResurgeSeamCollinearity(targetWorld);
            CheckResurgeEdgeGravityAnd3DProjection(targetWorld);
        }
        finally
        {
            Terraria.Main.maxTilesX = prevMaxX;
            Terraria.Main.maxTilesY = prevMaxY;
            Terraria.Main.screenWidth = prevW;
            Terraria.Main.screenHeight = prevH;
        }
    }

    private static void CheckResurgeSeamCollinearity(Vector2 targetWorld)
    {
        Vector2[] viewports = [new(1920f, 1080f), new(2560f, 1080f), new(1600f, 1200f)];
        foreach (Vector2 screenSize in viewports)
        {
            Terraria.Main.screenWidth = (int)screenSize.X;
            Terraria.Main.screenHeight = (int)screenSize.Y;
            Vector2 half = screenSize * 0.5f;

            foreach (int facing in new[] { 1, -1 })
            {
                foreach (float zoom in new[] { 1.0f, 1.5f, 2.0f })
                {
                    Matrix targetView =
                        Matrix.CreateTranslation(-half.X, -half.Y, 0f)
                        * Matrix.CreateScale(zoom, zoom, 1f)
                        * Matrix.CreateTranslation(half.X, half.Y, 0f);
                    Matrix inflatedView =
                        Matrix.CreateTranslation(-half.X, -half.Y, 0f)
                        * Matrix.CreateScale(zoom * 1.06f, zoom * 1.06f, 1f)
                        * Matrix.CreateTranslation(half.X, half.Y, 0f);
                    Matrix adjusted = ScreenBreakKinetics.AdjustViewTransformZoom(
                        inflatedView,
                        screenSize,
                        1.06f,
                        1.00f
                    );
                    Vector2 camPos = UltimateCameraDirector.ComputeResurgeFrameScreenPos(
                        targetWorld,
                        facing,
                        screenSize,
                        adjusted
                    );
                    var targetOnScreen = Vector2.Transform(targetWorld - camPos, targetView);
                    Vector2 expectedEpicenter = ScreenBreakKinetics.GetEpicenterScreenPos(
                        screenSize,
                        facing
                    );
                    Check(
                        Vector2.Distance(targetOnScreen, expectedEpicenter) < 0.1f,
                        $"camera frames targetWorld on epicenter for {screenSize.X}x{screenSize.Y}, facing={facing}, zoom={zoom}"
                    );

                    var (windup, flashEnd, settle, epicenter, seamAngle) =
                        UltimateCuePresenter.ComputeResurgeSeamPointsForViewport(
                            camPos,
                            screenSize,
                            adjusted,
                            facing,
                            targetWorld
                        );
                    Check(
                        Vector2.Distance(epicenter, targetWorld) < 0.1f,
                        $"seam epicenter matches targetWorld for {screenSize.X}x{screenSize.Y}, facing={facing}, zoom={zoom}"
                    );
                    Vector2 seamDir = new(MathF.Cos(seamAngle), MathF.Sin(seamAngle));
                    Vector2 seamPerp = new(-seamDir.Y, seamDir.X);
                    float windupPerp = MathF.Abs(Vector2.Dot(windup - epicenter, seamPerp));
                    float settlePerp = MathF.Abs(Vector2.Dot(settle - epicenter, seamPerp));
                    float flashPerp = MathF.Abs(Vector2.Dot(flashEnd - epicenter, seamPerp));
                    Check(
                        windupPerp < 0.1f && settlePerp < 0.1f && flashPerp < 0.1f,
                        $"windup/settle/flashEnd collinear with seam for {screenSize.X}x{screenSize.Y}, facing={facing}, zoom={zoom}"
                    );
                    Check(
                        (windup.X - epicenter.X) * facing < -50f
                            && (settle.X - epicenter.X) * facing > 50f
                            && (flashEnd.X - settle.X) * facing > 0f,
                        $"windup behind and settle/overshoot ahead of target for facing={facing}"
                    );
                }
            }
        }
    }

    private static void CheckResurgeEdgeGravityAnd3DProjection(Vector2 targetWorld)
    {
        Terraria.Main.screenWidth = 1920;
        Terraria.Main.screenHeight = 1080;
        Vector2 edgeTarget = new(120f, 120f);
        Vector2 edgeCam = UltimateCameraDirector.ComputeResurgeFrameScreenPos(
            edgeTarget,
            1,
            new Vector2(1920f, 1080f),
            1.0f
        );
        var (edgeWindup, _, edgeSettle, edgeEpicenter, edgeAngle) =
            UltimateCuePresenter.ComputeResurgeSeamPointsForViewport(
                edgeCam,
                new Vector2(1920f, 1080f),
                Matrix.Identity,
                1,
                edgeTarget
            );
        Vector2 edgePerp = new(-MathF.Sin(edgeAngle), MathF.Cos(edgeAngle));
        Check(
            MathF.Abs(Vector2.Dot(edgeWindup - edgeEpicenter, edgePerp)) < 0.1f
                && MathF.Abs(Vector2.Dot(edgeSettle - edgeEpicenter, edgePerp)) < 0.1f,
            "world-edge clamped resurge keeps dash collinear with ScreenBreak seam"
        );

        Vector2 flipHalf = new(960f, 540f);
        Matrix flipTarget =
            Matrix.CreateTranslation(-flipHalf.X, -flipHalf.Y, 0f)
            * Matrix.CreateScale(1.5f, -1.5f, 1f)
            * Matrix.CreateTranslation(flipHalf.X, flipHalf.Y, 0f);
        Matrix flipInflated =
            Matrix.CreateTranslation(-flipHalf.X, -flipHalf.Y, 0f)
            * Matrix.CreateScale(1.5f * 1.05f, -1.5f * 1.05f, 1f)
            * Matrix.CreateTranslation(flipHalf.X, flipHalf.Y, 0f);
        Matrix flipAdjusted = ScreenBreakKinetics.AdjustViewTransformZoom(
            flipInflated,
            new Vector2(1920f, 1080f),
            1.05f,
            1.00f
        );
        Vector2 flipCam = UltimateCameraDirector.ComputeResurgeFrameScreenPos(
            targetWorld,
            1,
            new Vector2(1920f, 1080f),
            flipAdjusted
        );
        var flipProjected = Vector2.Transform(targetWorld - flipCam, flipTarget);
        Check(
            Vector2.Distance(
                flipProjected,
                ScreenBreakKinetics.GetEpicenterScreenPos(new Vector2(1920f, 1080f), 1)
            ) < 0.1f,
            "gravity-flipped resurge camera frames targetWorld on epicenter"
        );

        var ult = new SlashedDreamUltimate();
        Vector2 farWorld = new(1400f, -520f);
        foreach (
            float z in new[]
            {
                ScreenBreakFinisherTuning.ResurgeWindupZ,
                0f,
                ScreenBreakFinisherTuning.ResurgeOvershootZ,
            }
        )
        {
            UltCoord3D coord = UltimateChoreoState.WorldPosTo3DAtZ(
                farWorld,
                z,
                ult.SafeFrameOrigin,
                ult.LockedFacingDir
            );
            Vector2 projected = Ult3DProjection.Project(
                coord,
                ult.SafeFrameOrigin,
                ult.LockedFacingDir,
                out _
            );
            Check(
                Vector2.Distance(projected, farWorld) < 0.05f,
                $"WorldPosTo3DAtZ round-trips at far offset for z={z}"
            );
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
            Vector2[] viewports =
            [
                new(1920, 1080),
                new(1920, 1200),
                new(2560, 1080),
                new(1440, 1080),
            ];
            foreach (Vector2 viewport in viewports)
            {
                ScreenBreakFinisherSystem.Start(0, far, ushort.MaxValue, 0, facingDir: 1);
                ScreenBreakFinisherSystem.UpdateProgress(0, 0.6f, far, false);
                var (rightLine, splitParams) = ScreenBreakFinisherSystem.GetDomainSplit(viewport);
                Vector4 rightOverlay = DomainPresentation.GetActiveBreakSplitLine(viewport);
                Check(
                    rightLine == rightOverlay
                        && MathF.Abs(rightLine.X - 0.5f) < 1e-5f
                        && MathF.Abs(rightLine.Y - 0.5f) < 1e-5f
                        && rightLine.Z > 0f
                        && rightLine.W > 0f
                        && MathF.Abs(splitParams.Y - 1f) < 0.0001f
                        && splitParams.X > 0f,
                    $"right domain split carries positive signed scale on {viewport}"
                );

                ScreenBreakFinisherSystem.Start(0, far, ushort.MaxValue, 0, facingDir: -1);
                ScreenBreakFinisherSystem.UpdateProgress(0, 0.6f, far, false);
                var (leftLine, _) = ScreenBreakFinisherSystem.GetDomainSplit(viewport);
                Vector4 leftOverlay = DomainPresentation.GetActiveBreakSplitLine(viewport);
                Check(
                    ScreenBreakFinisherSystem.ActiveFacingDir == -1
                        && leftLine == leftOverlay
                        && MathF.Abs(leftLine.X - rightLine.X) < 1e-5f
                        && MathF.Abs(leftLine.Y - rightLine.Y) < 1e-5f
                        && MathF.Abs(leftLine.Z + rightLine.Z) < 1e-5f
                        && MathF.Abs(leftLine.W - rightLine.W) < 1e-5f,
                    $"left domain split mirrors Z exactly while keeping X/Y/W on {viewport}"
                );
            }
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

    private static void CheckLeftSlashEpicenterAndDistortionParity()
    {
        bool prevDedServ = Terraria.Main.dedServ,
            prevMenu = Terraria.Main.gameMenu;
        try
        {
            Terraria.Main.dedServ = Terraria.Main.gameMenu = false;
            foreach (
                Vector2 viewport in new[]
                {
                    new Vector2(1920, 1080),
                    new Vector2(1920, 1200),
                    new Vector2(2560, 1080),
                    new Vector2(1440, 1080),
                }
            )
            {
                Vector2 epRight = ScreenBreakKinetics.GetEpicenterScreenPos(viewport, 1);
                Vector2 epLeft = ScreenBreakKinetics.GetEpicenterScreenPos(viewport, -1);
                Check(
                    MathF.Abs(epRight.X + epLeft.X - viewport.X) < 0.01f
                        && MathF.Abs(epRight.Y - epLeft.Y) < 0.01f,
                    $"epicenter mirrors across screen width on {viewport}"
                );

                ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0, facingDir: 1);
                Check(
                    WeepDualFieldDistortionSystem.TryBuildScreenBreakRing(
                        (int)viewport.X,
                        (int)viewport.Y,
                        0.4f,
                        out Vector2 ringRight,
                        out _,
                        out _,
                        out _
                    )
                        && Vector2.Distance(ringRight, epRight) < 0.01f,
                    $"distortion ring aligns with right epicenter on {viewport}"
                );

                ScreenBreakFinisherSystem.Start(0, Vector2.Zero, ushort.MaxValue, 0, facingDir: -1);
                Check(
                    WeepDualFieldDistortionSystem.TryBuildScreenBreakRing(
                        (int)viewport.X,
                        (int)viewport.Y,
                        0.4f,
                        out Vector2 ringLeft,
                        out _,
                        out _,
                        out _
                    )
                        && Vector2.Distance(ringLeft, epLeft) < 0.01f
                        && MathF.Abs(ringRight.X + ringLeft.X - viewport.X) < 0.01f,
                    $"distortion ring aligns with left epicenter on {viewport}"
                );
            }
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
        float before = ScreenBreakShardMesh.EvaluateRidgeSurge(
            ScreenBreakMeshTuning.CollapseStartSec
        );
        float peak = ScreenBreakShardMesh.EvaluateRidgeSurge(ScreenBreakMeshTuning.MeltEndSec);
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
            !ScreenBreakKinetics.SampleMaskTear(null, 1, 1, new Vector2(0.5f), Vector4.One)
                && !ScreenBreakKinetics.SampleMaskTear(
                    pixels,
                    1,
                    1,
                    new Vector2(float.NaN, 0.5f),
                    Vector4.One
                )
                && !ScreenBreakKinetics.SampleMaskTear(
                    pixels,
                    1,
                    1,
                    new Vector2(1.1f, 0.5f),
                    Vector4.One
                )
                && ScreenBreakKinetics.SampleMaskTear(pixels, 1, 1, new Vector2(0.5f), Vector4.One),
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
