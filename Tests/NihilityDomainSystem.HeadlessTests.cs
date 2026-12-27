using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals.Dismember;

namespace WeepForTheDeparted.Common.Visuals;

public partial class NihilityDomainSystem
{
    internal static void RunActiveDomainAdmissionTests()
    {
        var saved = (
            Main.netMode,
            IsDomainActive,
            IsPartialDomain,
            DomainRevealActive,
            DomainClosingActive,
            DomainRevealOrigin,
            DomainRevealRadius
        );
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            IsDomainActive = true;
            IsPartialDomain = false;
            DomainRevealActive = DomainClosingActive = false;
            DomainRevealOrigin = Vector2.Zero;
            DomainRevealRadius = 2800f;
            CheckAdmission(new Vector2(3000f, 0f), true);
            DomainRevealActive = true;
            CheckAdmission(new Vector2(3000f, 0f), false);
            CheckAdmission(new Vector2(2800f, 0f), true);
            DomainRevealActive = false;
            DomainClosingActive = true;
            CheckAdmission(new Vector2(3000f, 0f), false);
            DomainClosingActive = false;
            Main.netMode = NetmodeID.MultiplayerClient;
            CheckAdmission(new Vector2(3000f, 0f), false);
            CheckAdmission(new Vector2(100f, 0f), true);
            CheckEntityChainAndDistortionRules();
            CheckDomainPresentationFrameRules();
            CheckTrackDVisualPerfRules();
        }
        finally
        {
            (
                Main.netMode,
                IsDomainActive,
                IsPartialDomain,
                DomainRevealActive,
                DomainClosingActive,
                DomainRevealOrigin,
                DomainRevealRadius
            ) = saved;
        }
    }

    private static void CheckAdmission(Vector2 point, bool expected)
    {
        if (IsPositionInActiveDomain(point) != expected)
            throw new InvalidOperationException(
                "Authored SP held-full admission or MP finite admission changed."
            );
    }

    private static void CheckDomainPresentationFrameRules()
    {
        var live = new DomainPresentation.LiveSnapshot(
            IsDomainActive: true,
            IsPartialDomain: false,
            DomainIntensity: 0.6f,
            WorldDarkenAmount: 0.4f,
            DomainRevealActive: true,
            DomainClosingActive: false,
            DomainRevealOrigin: new Vector2(10f, 20f),
            DomainRevealRadius: 300f,
            UltWaveActive: true,
            UltWaveClosingActive: false,
            UltWaveProgress: 0.5f,
            UltWaveOrigin: new Vector2(30f, 40f),
            UltWaveRadius: 150f,
            ActiveAudienceMaxRadius: 1800f
        );
        DomainPresentationFrame liveFrame = DomainPresentation.ResolveFrame(in live, null);
        if (
            liveFrame.IsHeldByBreak
            || liveFrame.RevealOrigin != new Vector2(10f, 20f)
            || MathF.Abs(liveFrame.RevealOpacity - 0.6f) > 0.0001f
            || !liveFrame.RevealMaskActive
            || !liveFrame.WaveMaskActive
            || !liveFrame.HasBeforeTilesLayer
            || !liveFrame.HasOverTilesLayer
        )
            throw new InvalidOperationException("Live DomainPresentationFrame resolution failed.");

        var hold = new DomainPresentation.HoldSnapshot(
            DomainOrigin: new Vector2(99f, 88f),
            WaveOrigin: new Vector2(77f, 66f),
            DomainRadius: 2400f,
            WaveRadius: 2200f,
            AudienceRadius: 2400f,
            IsPartial: true
        );
        DomainPresentationFrame heldFrame = DomainPresentation.ResolveFrame(
            new DomainPresentation.LiveSnapshot(),
            hold
        );
        if (
            !heldFrame.IsHeldByBreak
            || heldFrame.RevealOrigin != new Vector2(99f, 88f)
            || heldFrame.WaveOrigin != new Vector2(77f, 66f)
            || MathF.Abs(heldFrame.RevealOpacity - 1f) > 0.0001f
            || MathF.Abs(heldFrame.FilterOpacity - 1f) > 0.0001f
            || !heldFrame.RevealMaskActive
            || !heldFrame.WaveMaskActive
            || heldFrame.HasAmbientDarkening
        )
            throw new InvalidOperationException("Held DomainPresentationFrame resolution failed.");
    }

    private static void CheckEntityChainAndDistortionRules()
    {
        if (
            !WeepEntityChainSystem.ShouldSkipChainDraw(true, true, true)
            || !WeepEntityChainSystem.ShouldSkipChainDraw(false, false, true)
            || !WeepEntityChainSystem.ShouldSkipChainDraw(false, true, false)
            || WeepEntityChainSystem.ShouldSkipChainDraw(false, true, true)
        )
            throw new InvalidOperationException("EntityChain draw-skip rules changed.");

        Rectangle zoomedOut = WeepEntityChainSystem.ComputeWorldBounds(
            Vector2.Zero,
            1000,
            500,
            Matrix.CreateScale(0.5f, 0.5f, 1f)
        );
        if (zoomedOut.Width != 2000 || zoomedOut.Height != 1000)
            throw new InvalidOperationException("EntityChain world bounds ignored zoom.");

        Rectangle singular = WeepEntityChainSystem.ComputeWorldBounds(
            new Vector2(10f, 20f),
            100,
            50,
            Matrix.CreateScale(0f)
        );
        if (singular != new Rectangle(10, 20, 100, 50))
            throw new InvalidOperationException("EntityChain singular transform fallback failed.");

        if (
            !WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(false, false, true, false)
            || WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(true, false, true, false)
            || !WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(true, true, true, false)
            || WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(false, true, true, true)
        )
            throw new InvalidOperationException("Distortion screen-break MP gating failed.");
    }

    private static void CheckTrackDVisualPerfRules()
    {
        Point fullSize = NihilityDomainRender.ComputeRaymarchTargetSize(
            1920,
            1080,
            DomainVfxQuality.Full
        );
        Point reducedSize = NihilityDomainRender.ComputeRaymarchTargetSize(
            1920,
            1080,
            DomainVfxQuality.Reduced
        );
        Point clampedSize = NihilityDomainRender.ComputeRaymarchTargetSize(
            0,
            -10,
            DomainVfxQuality.Reduced
        );
        if (
            fullSize != new Point(1920, 1080)
            || reducedSize != new Point(1440, 810)
            || clampedSize != new Point(1, 1)
        )
            throw new InvalidOperationException("Domain raymarch target size scaling changed.");

        if (
            DomainWaterWakeSystem.ShouldRenderWakeField(false, true, 0, 1920, 1080)
            || DomainWaterWakeSystem.ShouldRenderWakeField(true, true, 2, 1920, 1080)
            || DomainWaterWakeSystem.ShouldRenderWakeField(false, false, 2, 1920, 1080)
            || DomainWaterWakeSystem.ShouldRenderWakeField(false, true, 2, 0, 1080)
            || !DomainWaterWakeSystem.ShouldRenderWakeField(false, true, 1, 1920, 1080)
        )
            throw new InvalidOperationException("Water wake empty-frame skip predicate failed.");

        CheckSlashSweepParity();
        CheckDismemberTintRules();
    }

    private static void CheckSlashSweepParity()
    {
        NaughtSlashArcDef[] defs =
        [
            new()
            {
                SweepFrames = 12,
                GatherFrames = 0,
                CreepAmt = 0.15f,
                BurstTaut = 0f,
            },
            new()
            {
                SweepFrames = 14,
                GatherFrames = 4,
                CreepAmt = 0.18f,
                BurstTaut = 0.35f,
            },
            new()
            {
                SweepFrames = 16,
                GatherFrames = 5,
                CreepAmt = 0.12f,
                BurstTaut = 0f,
            },
        ];
        float[] ticks = [0f, 2f, 4.5f, 9f, 14f, 18f];
        for (int i = 0; i < defs.Length; i++)
        {
            NaughtSlashArcDef def = defs[i];
            for (int t = 0; t < ticks.Length; t++)
            {
                float tick = ticks[t];
                float actual = NaughtSlashArcRenderer.Sweep(in def, tick);
                float expected = ChrysosSlashKinematics.EvaluateSweep(
                    tick,
                    def.SweepFrames,
                    def.GatherFrames,
                    def.CreepAmt,
                    def.BurstTaut
                );
                if (
                    BitConverter.SingleToInt32Bits(actual)
                    != BitConverter.SingleToInt32Bits(expected)
                )
                    throw new InvalidOperationException(
                        "NaughtSlashArcRenderer.Sweep diverged from ChrysosSlashKinematics."
                    );
            }
        }
    }

    private static void CheckDismemberTintRules()
    {
        Color sameLight = NihilityDismemberNpc.ComputeRelativeLightTint(
            new Color(80, 120, 160, 255),
            new Color(80, 120, 160, 255)
        );
        if (sameLight != Color.White)
            throw new InvalidOperationException("Same-light dismember tint should stay white.");

        Color hitTint = NihilityDismemberNpc.ComputeRelativeLightTint(
            new Color(255, 100, 100, 255),
            Color.White
        );
        if (hitTint != new Color(255, 100, 100, 255))
            throw new InvalidOperationException("Fullbright hit-flash tint altered unexpectedly.");

        Color fadedShard = NihilityDismemberNpc.ComputeShardTint(
            new Color(200, 100, 50, 255),
            0.5f,
            pureMiniCut: false
        );
        if (fadedShard != new Color(100, 50, 25, 128))
            throw new InvalidOperationException("Premultiplied shard tint mismatch.");
    }
}
