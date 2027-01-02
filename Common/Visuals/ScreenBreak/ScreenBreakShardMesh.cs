using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal static class ScreenBreakShardMesh
{
    private static ChrysosPrismShardGeometry? shardGeometry;
    private static ChrysosPrismShardRenderer? shardRenderer;
    private static ChrysosPrismTransform[]? shardTransforms;

    internal static bool OffscreenReady { get; set; }
    internal static bool HasRenderer => shardRenderer is not null;
    internal static bool HasMeshResources => shardGeometry is not null || shardRenderer is not null;

    internal static void LoadShardGeometry(Mod mod)
    {
        if (shardGeometry is null)
        {
            SetShardGeometry(
                ChrysosPrismShardGeometry.LoadFromBytes(
                    mod.GetFileBytes("Assets/Data/ScreenBreakShards.bin")
                )
            );
        }
        Effect? effect = ChrysosShaders.PrismShardShader?.Value;
        if (shardRenderer is null && shardGeometry is not null && effect is not null)
            shardRenderer = new ChrysosPrismShardRenderer(shardGeometry, effect);
    }

    internal static void PrepareFrame(
        Mod mod,
        bool hasDrawable,
        bool aftermath,
        float progress,
        int facingDir = 1
    )
    {
        OffscreenReady = false;
        if (
            aftermath
            || progress < ScreenBreakFinisherTuning.CraterStart
            || progress >= ScreenBreakFinisherTuning.CrimsonStart
            || !hasDrawable
        )
            return;
        try
        {
            if (shardGeometry is null || shardRenderer is null)
                LoadShardGeometry(mod);
            BuildFrame(hasDrawable, aftermath, progress, facingDir < 0);
            OffscreenReady = CanRenderOffscreen(aftermath);
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
            )
        {
            OffscreenReady = false;
        }
    }

    private static void BuildFrame(bool hasDrawable, bool aftermath, float progress, bool mirrorX)
    {
        if (!hasDrawable || aftermath || shardGeometry is null || shardTransforms is null)
            return;
        float seconds = GetSnapSeconds(progress);
        for (int i = 0; i < shardTransforms.Length; i++)
            shardTransforms[i] = EvaluateTransform(shardGeometry.GetAnimationMeta(i), seconds);
        shardGeometry.BuildLitVertices(shardTransforms, CreateLighting(seconds), mirrorX);
    }

    internal static float GetSnapSeconds(float progress)
    {
        float t = MathHelper.Clamp(
            (progress - ScreenBreakFinisherTuning.CraterStart)
                / (ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CraterStart),
            0f,
            1f
        );
        return MathHelper.Lerp(
            ScreenBreakFinisherTuning.Snap2StartSec,
            ScreenBreakFinisherTuning.Snap2EndSec,
            t
        );
    }

    internal static ChrysosPrismTransform EvaluateTransform(
        ChrysosPrismAnimMeta meta,
        float seconds
    )
    {
        float dt = MathF.Max(0f, seconds - ScreenBreakMeshTuning.AnimationStartSec);
        float snap = 1f - MathF.Exp(-ScreenBreakMeshTuning.SnapRate * dt);
        float suck = MathF.Pow(
            MathF.Min(dt, ScreenBreakMeshTuning.SuckDuration) / ScreenBreakMeshTuning.SuckDivisor,
            ScreenBreakMeshTuning.SuckExponent
        );
        float pull = meta.PullSnap * snap + meta.PullSuck * suck;
        Vector3 translation = new(
            (-meta.Ux + meta.TranslationX * meta.Slip * ScreenBreakMeshTuning.SlipScale) * pull,
            (-meta.Uy + meta.TranslationY * meta.Slip * ScreenBreakMeshTuning.SlipScale) * pull,
            meta.ZSnap * snap + meta.ZSuck * suck
        );
        float tilt = ScreenBreakMeshTuning.SnapTilt * snap + ScreenBreakMeshTuning.SuckTilt * suck;
        Vector3 rotation = new(
            meta.TiltDirectionX * tilt,
            meta.TiltDirectionY * tilt,
            meta.BaseRotationZ
                + meta.TwistDirection
                    * (
                        ScreenBreakMeshTuning.SnapTwist * snap
                        + ScreenBreakMeshTuning.SuckTwist * suck
                    )
        );
        float jitter = EvaluateJitterEnvelope(seconds);
        if (jitter > 0f)
            ApplyJitter(meta, seconds, jitter, ref translation, ref rotation);
        return new ChrysosPrismTransform(translation, rotation, 1f);
    }

    private static float EvaluateJitterEnvelope(float seconds) =>
        ScreenBreakKinetics.SmoothStep(
            ScreenBreakMeshTuning.JitterStartSec,
            ScreenBreakMeshTuning.JitterEndSec,
            seconds
        )
        * (
            1f
            - ScreenBreakKinetics.SmoothStep(
                ScreenBreakMeshTuning.JitterFadeStartSec,
                ScreenBreakMeshTuning.JitterFadeEndSec,
                seconds
            )
        );

    private static void ApplyJitter(
        ChrysosPrismAnimMeta meta,
        float seconds,
        float envelope,
        ref Vector3 translation,
        ref Vector3 rotation
    )
    {
        float scale = meta.JitterAmplitude * envelope;
        translation.X += scale * MathF.Sin(seconds * meta.JitterFrequency + meta.JitterPhase);
        translation.Y +=
            scale
            * MathF.Cos(
                seconds * (meta.JitterFrequency * ScreenBreakMeshTuning.JitterYFrequencyScale)
                    + meta.JitterPhase * ScreenBreakMeshTuning.JitterYPhaseScale
            );
        translation.Z +=
            ScreenBreakMeshTuning.JitterZScale
            * scale
            * MathF.Sin(
                seconds * (meta.JitterFrequency * ScreenBreakMeshTuning.JitterZFrequencyScale)
                    + meta.JitterPhase * ScreenBreakMeshTuning.JitterZPhaseScale
            );
        rotation.X +=
            ScreenBreakMeshTuning.JitterTiltScale
            * scale
            * MathF.Sin(
                seconds * (meta.JitterFrequency * ScreenBreakMeshTuning.JitterXFrequencyScale)
                    + meta.JitterPhase * ScreenBreakMeshTuning.JitterXPhaseScale
            );
        rotation.Y +=
            ScreenBreakMeshTuning.JitterTiltScale
            * scale
            * MathF.Cos(
                seconds * (meta.JitterFrequency * ScreenBreakMeshTuning.JitterYTiltFrequencyScale)
                    + meta.JitterPhase * ScreenBreakMeshTuning.JitterYTiltPhaseScale
            );
    }

    private static ChrysosPrismLightingParams CreateLighting(float seconds)
    {
        float dt = MathF.Max(0f, seconds - ScreenBreakMeshTuning.AnimationStartSec);
        float uExp = 1f - MathF.Exp(-ScreenBreakMeshTuning.LightRiseRate * dt);
        float pulse = EvaluateImpactPulse(seconds);
        float breath = EvaluateBreath(seconds);
        float surge = ScreenBreakKinetics.SmoothStep(
            ScreenBreakFinisherTuning.Snap2StartSec,
            ScreenBreakMeshTuning.SurgeEndSec,
            seconds
        );
        float hold =
            1f
            - ScreenBreakMeshTuning.HoldFade
                * ScreenBreakKinetics.SmoothStep(
                    ScreenBreakMeshTuning.HoldFadeStartSec,
                    ScreenBreakMeshTuning.HoldFadeEndSec,
                    seconds
                );
        float afterglow = EvaluateAfterglow(seconds);
        float melt =
            ScreenBreakMeshTuning.MeltScale
            * ScreenBreakKinetics.SmoothStep(
                ScreenBreakMeshTuning.MeltStartSec,
                ScreenBreakMeshTuning.MeltEndSec,
                seconds
            );
        float hot = EvaluateHotMix(seconds);
        float ridgeSurge = EvaluateRidgeSurge(seconds);
        var (wall, bevel) = CreateWallAndBevel(hot);
        var (wallGain, bevelGain, specGain) = CreateLightingGains(
            pulse,
            breath,
            surge,
            hold,
            afterglow,
            melt,
            hot,
            ridgeSurge
        );
        return new ChrysosPrismLightingParams(
            new Vector3(
                ScreenBreakMeshTuning.LightRedBase + ScreenBreakMeshTuning.LightRedDelta * uExp,
                ScreenBreakMeshTuning.LightGreenBase + ScreenBreakMeshTuning.LightGreenDelta * uExp,
                ScreenBreakMeshTuning.LightBlue
            ),
            ScreenBreakMeshTuning.CoreLightPosition,
            ScreenBreakMeshTuning.ObsidianTint,
            wall,
            bevel,
            ScreenBreakMeshTuning.SheenColor,
            ScreenBreakMeshTuning.GlintColor,
            ScreenBreakMeshTuning.CoreGlintColor,
            wallGain,
            bevelGain,
            specGain,
            ScreenBreakMeshTuning.FrontSubsurface,
            ScreenBreakMeshTuning.FrontSpecularScale,
            ScreenBreakFinisherTuning.HdrEncodeScale
        );
    }

    internal static float EvaluateImpactPulse(float seconds) =>
        ScreenBreakKinetics.SmoothStep(
            ScreenBreakMeshTuning.ImpactStartSec,
            ScreenBreakMeshTuning.ImpactFullSec,
            seconds
        )
        * MathF.Exp(
            -0.5f
                * MathF.Pow(
                    (seconds - ScreenBreakMeshTuning.ImpactPeakSec)
                        / ScreenBreakMeshTuning.ImpactSigmaSec,
                    2f
                )
        );

    private static float EvaluateBreath(float seconds)
    {
        float pulseTime = MathF.Max(seconds - ScreenBreakMeshTuning.HoldStartSec, 0f);
        float envelope =
            ScreenBreakKinetics.SmoothStep(0f, ScreenBreakMeshTuning.BreathRiseSec, pulseTime)
            * (
                1f
                - ScreenBreakKinetics.SmoothStep(
                    ScreenBreakMeshTuning.CollapseStartSec,
                    ScreenBreakMeshTuning.CollapseFullSec,
                    seconds
                )
            );
        return 1f
            + envelope
                * (
                    ScreenBreakMeshTuning.BreathFastAmplitude
                        * MathF.Sin(pulseTime * ScreenBreakMeshTuning.BreathFastRate)
                    + ScreenBreakMeshTuning.BreathSlowAmplitude
                        * MathF.Sin(pulseTime * ScreenBreakMeshTuning.BreathSlowRate)
                );
    }

    private static float EvaluateAfterglow(float seconds) =>
        ScreenBreakKinetics.SmoothStep(
            ScreenBreakMeshTuning.AfterglowStartSec,
            ScreenBreakMeshTuning.AfterglowPeakSec,
            seconds
        )
        * (
            1f
            - ScreenBreakKinetics.SmoothStep(
                ScreenBreakMeshTuning.AfterglowFadeStartSec,
                ScreenBreakMeshTuning.AfterglowFadeEndSec,
                seconds
            )
        );

    internal static float EvaluateHotMix(float seconds)
    {
        float rise = ScreenBreakKinetics.SmoothStep(
            ScreenBreakFinisherTuning.Snap2StartSec,
            ScreenBreakMeshTuning.HotRiseEndSec,
            seconds
        );
        float cool = ScreenBreakKinetics.SmoothStep(
            ScreenBreakMeshTuning.HotCoolStartSec,
            ScreenBreakMeshTuning.HotCoolEndSec,
            seconds
        );
        return MathHelper.Clamp(
            rise * (1f - ScreenBreakMeshTuning.HotCoolScale * cool)
                + ScreenBreakMeshTuning.HotShimmerScale
                    * MathF.Sin(seconds * ScreenBreakMeshTuning.HotShimmerRate)
                    * rise,
            0f,
            1f
        );
    }

    private static (Vector3 Wall, Vector3 Bevel) CreateWallAndBevel(float hot)
    {
        float wallCurve = MathF.Pow(hot, ScreenBreakMeshTuning.WallColorPower);
        float bevelCurve = MathF.Pow(hot, ScreenBreakMeshTuning.BevelColorPower);
        Vector3 wall = new(
            ScreenBreakMeshTuning.WallRedBase + ScreenBreakMeshTuning.WallRedDelta * hot,
            ScreenBreakMeshTuning.WallGreenBase + ScreenBreakMeshTuning.WallGreenDelta * wallCurve,
            ScreenBreakMeshTuning.WallBlueBase + ScreenBreakMeshTuning.WallBlueDelta * wallCurve
        );
        Vector3 bevel = new(
            ScreenBreakMeshTuning.BevelRedBase + ScreenBreakMeshTuning.BevelRedDelta * hot,
            ScreenBreakMeshTuning.BevelGreenBase
                + ScreenBreakMeshTuning.BevelGreenDelta * bevelCurve,
            ScreenBreakMeshTuning.BevelBlueBase + ScreenBreakMeshTuning.BevelBlueDelta * bevelCurve
        );
        return (wall, bevel);
    }

    internal static float EvaluateRidgeSurge(float seconds) =>
        1f
        + ScreenBreakMeshTuning.RidgeSurgeGain
            * ScreenBreakKinetics.SmoothStep(
                ScreenBreakMeshTuning.CollapseStartSec,
                ScreenBreakMeshTuning.MeltEndSec,
                seconds
            );

    private static (float Wall, float Bevel, float Specular) CreateLightingGains(
        float pulse,
        float breath,
        float surge,
        float hold,
        float afterglow,
        float melt,
        float hot,
        float ridgeSurge
    ) =>
        (
            (
                ScreenBreakMeshTuning.WallGainBase
                + ScreenBreakMeshTuning.WallGainSurge * surge
                + ScreenBreakMeshTuning.WallGainPulse * pulse
                + ScreenBreakMeshTuning.WallGainBreath * (breath - 1f)
            )
                * hold
                * (1f - ScreenBreakMeshTuning.WallGainMelt * melt),
            (
                ScreenBreakMeshTuning.BevelGainBase
                + ScreenBreakMeshTuning.BevelGainHot * hot
                + ScreenBreakMeshTuning.BevelGainPulse * pulse
            )
                * ridgeSurge
                * hold
                * (1f - ScreenBreakMeshTuning.BevelGainMelt * melt),
            (
                ScreenBreakMeshTuning.SpecGainBase
                + ScreenBreakMeshTuning.SpecGainHot * hot
                + ScreenBreakMeshTuning.SpecGainAfterglow * afterglow
            )
                * hold
                * (1f - ScreenBreakMeshTuning.SpecGainMelt * melt)
        );

    private static bool CanRenderOffscreen(bool aftermath)
    {
        if (shardRenderer is null || shardGeometry is null || aftermath)
            return false;
        return ModContent.GetInstance<ChrysosHudConfig>().VfxQuality != ChrysosVfxQuality.Low;
    }

    internal static bool RenderPrepared(
        bool aftermath,
        Texture2D? sceneTexture,
        Vector2 size,
        Vector4 splitLine
    ) =>
        CanRenderOffscreen(aftermath)
        && shardRenderer!.RenderOffscreen(
            ScreenBreakFinisherTuning.HdrEncodeScale,
            ScreenBreakFinisherTuning.BloomThreshold,
            sceneTexture,
            ScreenBreakKinetics.CreateShardClipTransform(size, splitLine)
        );

    internal static void DrawDirect(
        Vector2 size,
        Vector4 splitLine,
        int width,
        int height,
        Texture2D? sceneTexture = null
    ) =>
        shardRenderer?.DrawDirect(
            ScreenBreakFinisherTuning.HdrEncodeScale,
            ScreenBreakKinetics.CreateShardClipTransform(size, splitLine),
            width,
            height,
            sceneTexture
        );

    internal static bool TryGetOffscreenTextures(out Texture2D? shards, out Texture2D? bloom)
    {
        ChrysosPrismShardRenderer? renderer = shardRenderer;
        shards = renderer?.ShardTexture;
        bloom = renderer?.BloomTexture;
        return shards is not null && bloom is not null;
    }

    internal static void SetShardGeometry(ChrysosPrismShardGeometry geometry)
    {
        shardGeometry = geometry;
        shardTransforms = new ChrysosPrismTransform[geometry.ShardCount];
    }

    internal static void ResetResources()
    {
        OffscreenReady = false;
        ChrysosPrismShardRenderer? oldRenderer = shardRenderer;
        shardRenderer = null;
        shardGeometry = null;
        shardTransforms = null;
        if (oldRenderer is null)
            return;
        if (!Main.dedServ)
            Main.QueueMainThreadAction(oldRenderer.Dispose);
        else
            oldRenderer.Dispose();
    }
}
