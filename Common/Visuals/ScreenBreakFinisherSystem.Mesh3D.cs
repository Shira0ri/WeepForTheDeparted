using System;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static ChrysosPrismShardGeometry? shardGeometry;
    private static ChrysosPrismShardRenderer? shardRenderer;
    private static ChrysosPrismTransform[]? shardTransforms;

    private static void LoadShardGeometry()
    {
        if (Main.dedServ)
            return;
        if (shardGeometry is null)
        {
            shardGeometry = ChrysosPrismShardGeometry.LoadFromBytes(
                ModContent
                    .GetInstance<ScreenBreakFinisherSystem>()
                    .Mod.GetFileBytes("Assets/Data/ScreenBreakShards.bin")
            );
            shardTransforms = new ChrysosPrismTransform[shardGeometry.ShardCount];
        }
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        if (shardRenderer is null && effect is not null)
            shardRenderer = new ChrysosPrismShardRenderer(shardGeometry, effect);
    }

    private static void PrepareShardFrame(GameTime time)
    {
        offscreenReady = false;
        if (!HasAnyDrawable())
            return;
        if (shardGeometry is null || shardRenderer is null)
            LoadShardGeometry();
        BuildShardFrame();
        offscreenReady = !aftermath && RenderPreparedShards();
    }

    private static void BuildShardFrame()
    {
        if (!HasAnyDrawable() || aftermath || shardGeometry is null || shardTransforms is null)
            return;
        float t = MathHelper.Clamp(
            (progress - ScreenBreakFinisherTuning.CraterStart)
                / (ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CraterStart),
            0f,
            1f
        );
        float seconds = MathHelper.Lerp(
            ScreenBreakFinisherTuning.Snap2StartSec,
            ScreenBreakFinisherTuning.Snap2EndSec,
            t
        );
        float hotMix = EvaluateHotMix(seconds);
        BuildTransforms(t, seconds);
        shardGeometry.BuildLitVertices(shardTransforms, CreateLighting(hotMix));
    }

    private static void BuildTransforms(float t, float seconds)
    {
        float suck = MathF.Pow(1f - t, ScreenBreakMeshTuning.SuckPower);
        for (int i = 0; i < shardTransforms!.Length; i++)
        {
            ChrysosPrismAnimMeta meta = shardGeometry!.GetAnimationMeta(i);
            float pull = MathHelper.Clamp(meta.PullSnap * (1f - t) + meta.PullSuck * suck, 0f, 1f);
            float jitter = MathHelper.Clamp(
                (t - ScreenBreakMeshTuning.JitterStart) / (1f - ScreenBreakMeshTuning.JitterStart),
                0f,
                1f
            );
            float wave =
                MathF.Sin(seconds * meta.JitterFrequency + meta.JitterPhase)
                * meta.JitterAmplitude
                * jitter;
            shardTransforms[i] = new ChrysosPrismTransform(
                new Vector3(
                    meta.TranslationX * (1f - pull),
                    meta.TranslationY * (1f - pull),
                    meta.ZSnap * (1f - t) + meta.ZSuck * suck
                ),
                new Vector3(
                    meta.TiltDirectionX * wave,
                    meta.TiltDirectionY * wave,
                    meta.BaseRotationZ + meta.TwistDirection * (t + wave)
                ),
                1f
            );
        }
    }

    private static ChrysosPrismLightingParams CreateLighting(float hotMix) =>
        new(
            ScreenBreakMeshTuning.LightDirection,
            ScreenBreakMeshTuning.CoreLightPosition,
            ScreenBreakMeshTuning.ObsidianTint,
            ScreenBreakMeshTuning.WallColor,
            Vector3.Lerp(ScreenBreakMeshTuning.WallColor, ScreenBreakMeshTuning.BevelColor, hotMix),
            ScreenBreakMeshTuning.SheenColor,
            ScreenBreakMeshTuning.GlintColor,
            ScreenBreakMeshTuning.CoreGlintColor,
            ScreenBreakMeshTuning.DynWallBase + ScreenBreakMeshTuning.DynWallDelta * (1f - hotMix),
            ScreenBreakMeshTuning.DynBevelBase + ScreenBreakMeshTuning.DynBevelDelta * hotMix,
            ScreenBreakMeshTuning.FaceSpecularGain * (0.5f + hotMix),
            ScreenBreakMeshTuning.FrontSubsurface,
            ScreenBreakMeshTuning.FrontSpecularScale,
            ScreenBreakFinisherTuning.HdrEncodeScale
        );

    private static bool RenderPreparedShards()
    {
        if (shardRenderer is null || shardGeometry is null || aftermath)
            return false;
        ChrysosVfxQuality quality = ModContent.GetInstance<ChrysosHudConfig>().VfxQuality;
        return quality != ChrysosVfxQuality.Low
            && shardRenderer.RenderOffscreen(
                ScreenBreakFinisherTuning.HdrEncodeScale,
                ScreenBreakFinisherTuning.BloomThreshold
            );
    }

    internal static float EvaluateHotMix(float seconds)
    {
        float rise = MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(
                (seconds - ScreenBreakFinisherTuning.Snap2StartSec)
                    / (
                        ScreenBreakFinisherTuning.HotRiseEndSec
                        - ScreenBreakFinisherTuning.Snap2StartSec
                    ),
                0f,
                1f
            )
        );
        float cool = MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(
                (seconds - ScreenBreakFinisherTuning.HotCoolStartSec)
                    / (
                        ScreenBreakFinisherTuning.HotCoolEndSec
                        - ScreenBreakFinisherTuning.HotCoolStartSec
                    ),
                0f,
                1f
            )
        );
        return MathHelper.Clamp(0.35f + rise * (1f - cool) * 0.65f, 0f, 1f);
    }

    internal static bool HasMeshResources => shardGeometry is not null || shardRenderer is not null;

    internal static void ResetMeshResources()
    {
        shardRenderer?.Dispose();
        shardRenderer = null;
        shardGeometry = null;
        shardTransforms = null;
    }
}
