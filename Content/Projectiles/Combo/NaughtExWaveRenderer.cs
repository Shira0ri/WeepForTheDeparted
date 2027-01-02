using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class NaughtExWaveRenderer
{
    internal readonly record struct RenderState(
        int OwnerSlot,
        Player? Owner,
        Vector2 Center,
        float Rotation,
        Vector2 SlashOrigin,
        float SlashAimAngle,
        float Seed,
        bool IsWavePhase,
        int Age,
        int WaveMaxTicks,
        int SplitTimer,
        int SplitDurationTicks,
        int AfterimageDurationTicks,
        bool DomainRed
    );

    internal const float WaveVisualScale = 1.35f;
    private const float SplitVisualHalfSize = 260f;
    private const float OverheadArcReachPx = 165f;

    private static readonly ChrysosVertex2D[] waveQuadScratch = new ChrysosVertex2D[4];

    internal static void PlayLaunchAudio(Vector2 slashOrigin)
    {
        SoundEngine.PlaySound(
            WeepSound.KatanaSwing with
            {
                Pitch = -0.18f,
                Volume = 0.85f,
            },
            slashOrigin
        );
        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.45f, Volume = 0.80f }, slashOrigin);
    }

    internal static void PlaySplitAudioAndJuice(Player? owner, Vector2 center, float slashAimAngle)
    {
        SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.25f, Volume = 0.95f }, center);
        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.65f, Volume = 0.90f }, center);

        if (owner is { } liveOwner && liveOwner.whoAmI == Main.myPlayer)
        {
            ChrysosJuice.Trigger(
                ChrysosJuiceTier.Medium,
                center,
                slashAimAngle.ToRotationVector2(),
                traumaCap: 0.48f,
                allowZoom: false,
                hitStopOverride: 3
            );
        }
    }

    internal static void SpawnWaveTrailParticles(
        int ownerSlot,
        Vector2 center,
        float rotation,
        float waveHalfWidth,
        bool domainRed
    )
    {
        if (Main.dedServ)
            return;

        Vector2 dir = rotation.ToRotationVector2();
        var perp = new Vector2(-dir.Y, dir.X);
        float scaledHalfWidth = waveHalfWidth * WaveVisualScale;

        for (int i = 0; i < 2; i++)
        {
            Vector2 pos =
                center
                + perp * Main.rand.NextFloat(-scaledHalfWidth * 0.75f, scaledHalfWidth * 0.75f);
            Vector2 vel =
                dir * Main.rand.NextFloat(1.5f, 4.5f) + Main.rand.NextVector2Circular(1.2f, 1.2f);

            if (Main.rand.NextBool(3))
            {
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    ownerSlot,
                    pos,
                    vel * 0.7f,
                    new Color(245, 35, 70, 220),
                    0.72f
                );
            }
            else
            {
                Color col = Main.rand.NextBool() ? new Color(238, 26, 56) : new Color(185, 45, 255);
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    ownerSlot,
                    pos,
                    vel,
                    NaughtDomainAttackVisuals.Tint(col, domainRed),
                    0.78f
                );
            }
        }

        Lighting.AddLight(
            center,
            domainRed ? NaughtDomainAttackTuning.Deep : new Vector3(0.82f, 0.16f, 0.48f)
        );
    }

    internal static void SpawnDomainSplitSparks(
        int ownerSlot,
        Vector2 center,
        int splitDurationTicks
    )
    {
        int count = NaughtDomainAttackTuning.FinaleSparkCount;
        int lifetime = Math.Min(NaughtDomainAttackTuning.FinaleSparkLifetime, splitDurationTicks);
        for (int i = 0; i < count; i++)
        {
            float angle = MathHelper.TwoPi * i / count;
            Color color =
                (i & 1) == 0 ? NaughtDomainAttackTuning.WhiteHot : NaughtDomainAttackTuning.Crimson;
            WeepParticles
                .SpawnNaught<VoidSparkPrt>(
                    ownerSlot,
                    center,
                    angle.ToRotationVector2()
                        * Main.rand.NextFloat(
                            NaughtDomainAttackTuning.FinaleSparkMinSpeed,
                            NaughtDomainAttackTuning.FinaleSparkMaxSpeed
                        ),
                    color,
                    1.05f
                )
                ?.Configure(lifetime, color);
        }
    }

    internal static void UpdateDomainSplitLight(
        Vector2 center,
        int splitTimer,
        int splitDurationTicks
    )
    {
        if (Main.dedServ)
            return;

        float fade = 1f - MathHelper.Clamp(splitTimer / (float)splitDurationTicks, 0f, 1f);
        Lighting.AddLight(center, NaughtDomainAttackTuning.Deep * fade * 1.15f);
        if (fade <= 0.05f)
            return;

        ComputeSplitSingularityEnvelope(
            splitTimer,
            splitDurationTicks,
            out _,
            out float coreNormRadius,
            out _,
            out float coreAlpha
        );
        float horizonRadius =
            SplitVisualHalfSize
            * NaughtDomainAttackTuning.FinaleSingularityQuadScale
            * coreNormRadius;
        if (horizonRadius > 2f && coreAlpha > 0.05f)
        {
            ChrysosBlackHoleLensing.QueueSingularity(
                new ChrysosBlackHoleLensingParams(
                    center,
                    horizonRadius,
                    1.25f * coreAlpha,
                    0.26f,
                    NaughtDomainAttackTuning.Bright * (0.55f * coreAlpha)
                )
            );
        }
    }

    internal static void Draw(in RenderState state)
    {
        if (Main.dedServ)
            return;

        if (state.Age <= state.AfterimageDurationTicks)
            DrawOverheadAfterimageAndArc(in state);

        if (state.IsWavePhase)
            DrawForwardWave(in state);
        else
            DrawDimensionalSplit(in state);
    }

    internal static float ComputeSplitCollapseProgress(
        int splitTimer,
        int splitDurationTicks,
        float holdTicks
    )
    {
        if (splitTimer <= holdTicks)
            return 0f;

        float denom = MathF.Max(1f, splitDurationTicks - holdTicks);
        return MathHelper.Clamp((splitTimer - holdTicks) / denom, 0f, 1f);
    }

    private static void DrawOverheadAfterimageAndArc(in RenderState state)
    {
        if (state.Owner is not { } owner || !owner.active)
            return;

        float t = MathHelper.Clamp(state.Age / (float)state.AfterimageDurationTicks, 0f, 1f);
        float visibility =
            MathHelper.Clamp(state.Age / 3f, 0f, 1f)
            * (1f - MathHelper.Clamp((t - 0.55f) / 0.45f, 0f, 1f));
        if (visibility <= 0.02f)
            return;

        int facing = MathF.Cos(state.SlashAimAngle) >= 0f ? 1 : -1;
        float swingEase = 1f - MathF.Pow(1f - MathHelper.Clamp(t * 1.65f, 0f, 1f), 3f);
        float armRot = MathHelper.Lerp(-2.65f * facing, -0.20f * facing, swingEase);
        Rectangle frame = new(0, 0, 40, 56);
        var frontArm = new Player.CompositeArmData(
            true,
            Player.CompositeArmStretchAmount.Full,
            armRot
        );
        var backArm = new Player.CompositeArmData(
            true,
            Player.CompositeArmStretchAmount.ThreeQuarters,
            armRot * 0.45f
        );

        Color inkColor = state.DomainRed ? new Color(180, 24, 52) : new Color(52, 24, 92);
        Color rimColor = state.DomainRed
            ? NaughtDomainAttackTuning.WhiteHot
            : new Color(245, 72, 128);

        NihilityAfterimageRenderer.RenderOctoboltClone(
            owner,
            state.SlashOrigin,
            facing,
            owner.gravDir,
            frame,
            frame,
            frontArm,
            backArm,
            leanShear: 0.14f * facing * swingEase,
            bodyTilt: 0.08f * facing * swingEase,
            scaleX: 1.04f,
            scaleY: 1.02f,
            inkColor,
            rimColor,
            bodyAlpha: 0.82f * visibility,
            rimAlpha: 0.95f * visibility,
            rimOffsetPx: 2.2f
        );
        DrawOverheadSlashArc(in state, facing);
    }

    private static void DrawOverheadSlashArc(in RenderState state, int facing)
    {
        if (
            !WeepRenderScope.TryGetLoaded(ChrysosShaders.SlashShader, out Effect? fx)
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.SlashBrush01, out Texture2D? brush)
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
        )
            return;

        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        GraphicsDevice device = scope.Device;
        device.Textures[0] = brush;
        device.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
        device.Textures[1] = noise;
        device.SamplerStates[1] = SamplerState.LinearWrap;
        fx.Parameters["uWorldViewProjection"]?.SetValue(scope.ViewProjection);

        NaughtSlashArcDef arcDef = NaughtDomainAttackVisuals.Tint(
            NaughtSlashArcGeometry.BuildBeatDef(
                beat: 3,
                state.SlashAimAngle,
                facing,
                OverheadArcReachPx,
                state.Seed
            ),
            domainRed: state.DomainRed
        );
        NaughtSlashArcRenderer.DrawTwoLayers(
            device,
            fx,
            in arcDef,
            state.SlashOrigin,
            state.Age * 1.35f,
            depthPass: 0f
        );
    }

    private static void DrawForwardWave(in RenderState state)
    {
        if (
            !WeepRenderScope.TryGetLoaded(ChrysosShaders.SlashShader, out Effect? fx)
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.SlashBrush01, out Texture2D? brush)
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
        )
            return;

        float lifeNorm = MathHelper.Clamp(state.Age / (float)state.WaveMaxTicks, 0f, 1f);
        float opacity = 0.95f * (1f - lifeNorm * 0.25f);
        if (opacity <= 0.01f)
            return;

        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        GraphicsDevice device = scope.Device;
        device.Textures[0] = brush;
        device.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
        device.Textures[1] = noise;
        device.SamplerStates[1] = SamplerState.LinearWrap;

        fx.Parameters["uWorldViewProjection"]?.SetValue(scope.ViewProjection);
        SetWaveShaderParameters(fx, state.Seed, state.SlashAimAngle, lifeNorm, opacity);
        BuildWaveQuad(state.Center, state.Rotation);

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, waveQuadScratch, 0, 2);
        }
    }

    private static void DrawDimensionalSplit(in RenderState state)
    {
        var scope = OctoboltVfxRenderer.PassScope.Begin();
        if (!scope.IsValid)
            return;

        try
        {
            scope.DomainRed = true;
            ComputeSplitSingularityEnvelope(
                state.SplitTimer,
                state.SplitDurationTicks,
                out float progress,
                out float coreNormRadius,
                out float accretionBoost,
                out float coreAlpha
            );
            float domainTilt = MathF.Atan2(
                NihilityDomainVisualTuning.DiskShape.Y,
                NihilityDomainVisualTuning.DiskShape.X
            );

            scope.DrawDomainSingularity(
                state.Center,
                SplitVisualHalfSize * NaughtDomainAttackTuning.FinaleSingularityQuadScale,
                domainTilt,
                progress,
                coreNormRadius,
                accretionBoost,
                coreAlpha,
                state.Seed
            );

            if (state.SplitTimer <= 14)
            {
                float shatterP = MathHelper.Clamp(state.SplitTimer / 14f, 0f, 1f);
                scope.DrawImpactShatter(
                    state.Center,
                    SplitVisualHalfSize * 1.15f,
                    state.SlashAimAngle,
                    shatterP,
                    1f - shatterP * 0.7f,
                    state.Seed
                );
                scope.DrawStarGlint(
                    state.Center,
                    SplitVisualHalfSize * 0.75f,
                    state.SlashAimAngle,
                    shatterP,
                    1f - shatterP
                );
            }
        }
        finally
        {
            scope.End();
        }
    }

    private static void ComputeSplitSingularityEnvelope(
        int splitTimer,
        int splitDurationTicks,
        out float progress,
        out float coreNormRadius,
        out float accretionBoost,
        out float coreAlpha
    )
    {
        progress = MathHelper.Clamp(splitTimer / (float)splitDurationTicks, 0f, 1f);
        float popT = MathHelper.Clamp(
            splitTimer / NaughtDomainAttackTuning.FinaleSingularityPopTicks,
            0f,
            1f
        );
        float popScale = MathHelper.Lerp(
            NaughtDomainAttackTuning.FinaleSingularityPopMinScale,
            1f,
            popT
        );

        float holdTicks = NaughtDomainAttackTuning.FinaleSingularityHoldTicks;
        float collapseP = ComputeSplitCollapseProgress(splitTimer, splitDurationTicks, holdTicks);
        float collapseScale =
            1f
            - MathF.Pow(collapseP, NaughtDomainAttackTuning.FinaleSingularityCollapsePower)
                * (1f - NaughtDomainAttackTuning.FinaleSingularityCollapseFloor);
        coreNormRadius =
            NaughtDomainAttackTuning.FinaleSingularityCoreNormRadius * popScale * collapseScale;
        coreAlpha = 1f - MathF.Pow(collapseP, NaughtDomainAttackTuning.FinaleSingularityAlphaPower);
        accretionBoost = MathF.Pow(
            1f
                - MathHelper.Clamp(
                    progress * NaughtDomainAttackTuning.FinaleSingularityAccretionDecay,
                    0f,
                    1f
                ),
            NaughtDomainAttackTuning.FinaleSingularityAccretionPower
        );
    }

    private static void SetWaveShaderParameters(
        Effect fx,
        float seed,
        float slashAimAngle,
        float lifeNorm,
        float opacity
    )
    {
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uFarSel"]?.SetValue(0f);
        fx.Parameters["uFarDim"]?.SetValue(0f);
        fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
        fx.Parameters["uRazorTailWiden"]?.SetValue(0.30f);
        fx.Parameters["uGlint"]?.SetValue(0.35f);
        fx.Parameters["uColorShift"]?.SetValue(0.25f);
        fx.Parameters["uFlowPhase"]?.SetValue(0.45f);
        fx.Parameters["uFrontGlow"]?.SetValue(2.1f);
        fx.Parameters["uSeed"]?.SetValue(seed);

        Vector3 hot = NaughtDomainAttackTuning.Hot;
        fx.Parameters["uColHot"]?.SetValue(hot);
        fx.Parameters["uColBright"]?.SetValue(NaughtDomainAttackTuning.Bright);
        fx.Parameters["uColDeep"]?.SetValue(NaughtDomainAttackTuning.Deep);
        fx.Parameters["uColDark"]?.SetValue(NaughtDomainAttackTuning.Dark);
        fx.Parameters["uColBurn"]?.SetValue(NaughtDomainAttackTuning.Bright);
        fx.Parameters["uColGlint"]?.SetValue(hot);

        fx.Parameters["uMode"]?.SetValue(0f);
        fx.Parameters["uSweep"]?.SetValue(1f);
        fx.Parameters["uErode"]?.SetValue(lifeNorm * 0.25f);
        fx.Parameters["uTailErode"]?.SetValue(lifeNorm * 0.42f);
        fx.Parameters["uFlash"]?.SetValue((1f - lifeNorm) * 0.75f);
        fx.Parameters["uOpacity"]?.SetValue(opacity);
        fx.Parameters["uArcSpan"]?.SetValue(MathHelper.ToRadians(145f));
        fx.Parameters["uThick"]?.SetValue(0.28f);
        fx.Parameters["uFlip"]?.SetValue(MathF.Cos(slashAimAngle) >= 0f ? 1f : -1f);
    }

    private static void BuildWaveQuad(Vector2 center, float rotation)
    {
        Vector2 dir = rotation.ToRotationVector2();
        var normal = new Vector2(-dir.Y, dir.X);

        float hx = 60f * WaveVisualScale;
        float hy = 78f * WaveVisualScale;
        Vector2 drawCenter = center - dir * (18f * WaveVisualScale);

        waveQuadScratch[0] = new ChrysosVertex2D(
            drawCenter - dir * hx - normal * hy,
            Color.White,
            new Vector3(0f, 0f, 1f)
        );
        waveQuadScratch[1] = new ChrysosVertex2D(
            drawCenter + dir * hx - normal * hy,
            Color.White,
            new Vector3(1f, 0f, 1f)
        );
        waveQuadScratch[2] = new ChrysosVertex2D(
            drawCenter - dir * hx + normal * hy,
            Color.White,
            new Vector3(0f, 1f, 1f)
        );
        waveQuadScratch[3] = new ChrysosVertex2D(
            drawCenter + dir * hx + normal * hy,
            Color.White,
            new Vector3(1f, 1f, 1f)
        );
    }
}
