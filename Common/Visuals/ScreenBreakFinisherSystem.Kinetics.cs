using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static void DrawDirectShardFallback(GraphicsDevice device)
    {
        CopyToTarget(device, grabRt!, workRt!);
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            || (
                captureWidth > 0
                && captureHeight > 0
                && AudienceContainsScreen(new Vector2(captureWidth, captureHeight))
            )
        )
            shardRenderer?.DrawDirect(
                ScreenBreakFinisherTuning.HdrEncodeScale,
                CreateShardClipTransform(new Vector2(captureWidth, captureHeight)),
                captureWidth,
                captureHeight,
                origRt
            );
    }

    private static void DrawBreakKinetics(GraphicsDevice device, RenderTarget2D? finalTexture)
    {
        Vector2 size = new(
            finalTexture?.Width ?? Main.screenWidth,
            finalTexture?.Height ?? Main.screenHeight
        );
        if (
            size.X <= 0f
            || size.Y <= 0f
            || (Main.netMode == NetmodeID.MultiplayerClient && !AudienceContainsScreen(size))
        )
            return;

        if (!IsTargetBound(device, finalTexture))
            device.SetRenderTarget(finalTexture);
        SpriteBatch batch = Main.spriteBatch;
        bool began = false;
        try
        {
            batch.Begin(
                SpriteSortMode.Deferred,
                BlendState.Additive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
            began = true;
            float soften = IsSoftenFlashesEnabled() ? 0.65f : 1f;
            if (progress < ScreenBreakFinisherTuning.CraterStart)
                DrawPhase1Sparks(batch, size, soften);
            else if (progress < ScreenBreakFinisherTuning.CrimsonStart)
                DrawPhase2Kinetics(batch, size, soften);
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }

    internal static (Vector4 Line, Vector2 Params) GetDomainSplit(Vector2 size)
    {
        if (!HasAnyDrawable() || aftermath || size.X <= 0f || size.Y <= 0f)
            return (Vector4.Zero, Vector2.Zero);
        float width = ScreenBreakFinisherTuning.SplitMaxHalfWidth * progress * progress;
        float flipX = activeFacingDir < 0 ? -1f : 1f;
        return (
            new Vector4(
                ScreenBreakFinisherTuning.FocalFallback,
                ScreenBreakFinisherTuning.FocalFallback,
                flipX,
                0f
            ),
            new Vector2(width, 1f)
        );
    }

    internal static Vector4 GetDomainBreakWeights()
    {
        if (!HasAnyDrawable() || aftermath)
            return Vector4.Zero;
        float seam = MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(progress / ScreenBreakFinisherTuning.CraterStart, 0f, 1f)
        );
        float crater = MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(
                (progress - ScreenBreakFinisherTuning.CraterStart)
                    / (
                        ScreenBreakFinisherTuning.CrimsonStart
                        - ScreenBreakFinisherTuning.CraterStart
                    ),
                0f,
                1f
            )
        );
        return new Vector4(seam, crater, crater * ScreenBreakFinisherTuning.RefractionStrength, 1f);
    }

    internal static bool IsPointInDomainTear(Vector2 screenPos, Vector2 screenSize)
    {
        var weights = GetDomainBreakWeights();
        if (
            weights.W <= 0f
            || screenSize.X <= 0f
            || screenSize.Y <= 0f
            || !float.IsFinite(screenSize.X)
            || !float.IsFinite(screenSize.Y)
            || !float.IsFinite(screenPos.X)
            || !float.IsFinite(screenPos.Y)
        )
            return false;
        Vector2 uv = ScreenUvToArtUv(screenPos / screenSize, screenSize, activeFacingDir);
        if (
            !float.IsFinite(uv.X)
            || !float.IsFinite(uv.Y)
            || uv.X < 0f
            || uv.X >= 1f
            || uv.Y < 0f
            || uv.Y >= 1f
        )
            return false;
        if (maskPixels is null)
        {
            ScreenBreakTexturePack pack = EnsureTexturePack();
            maskWidth = pack.Width;
            maskHeight = pack.Height;
            maskPixels = pack.MaskPixels;
        }
        return SampleMaskTear(maskPixels, maskWidth, maskHeight, uv, weights);
    }

    internal static bool SampleMaskTear(
        Color[]? pixels,
        int width,
        int height,
        Vector2 uv,
        Vector4 weights
    )
    {
        if (
            pixels is null
            || width <= 0
            || height <= 0
            || !float.IsFinite(uv.X)
            || !float.IsFinite(uv.Y)
            || uv.X < 0f
            || uv.X >= 1f
            || uv.Y < 0f
            || uv.Y >= 1f
        )
            return false;
        int x = Math.Clamp((int)(uv.X * width), 0, width - 1);
        int y = Math.Clamp((int)(uv.Y * height), 0, height - 1);
        int index = y * width + x;
        if ((uint)index >= (uint)pixels.Length)
            return false;
        Color pixel = pixels[index];
        float tear = MathF.Max(pixel.R * weights.X, pixel.G * weights.Y) / byte.MaxValue;
        return tear > ScreenBreakFinisherTuning.TearStarThreshold;
    }

    internal static float ComputeCoverScale(Vector2 size) =>
        MathF.Min(1f, ScreenBreakFinisherTuning.CoverAspect / MathF.Max(size.X / size.Y, 0.001f));

    internal static float GetSeamAngle(int facingDir) =>
        facingDir < 0
            ? -ScreenBreakFinisherTuning.SlashAngleRad
            : ScreenBreakFinisherTuning.SlashAngleRad;

    internal static Vector2 ScreenUvToArtUv(Vector2 screenUv, Vector2 screenSize, int facingDir)
    {
        if (screenSize.X <= 0f || screenSize.Y <= 0f)
            return screenUv;
        float aspect = MathF.Max(screenSize.X / screenSize.Y, 0.001f);
        float coverScale = ComputeCoverScale(screenSize);
        float flipX = facingDir < 0 ? -1f : 1f;
        Vector2 delta = screenUv - new Vector2(ScreenBreakFinisherTuning.FocalFallback);
        return new Vector2(
            delta.X * flipX * (aspect / ScreenBreakFinisherTuning.CoverAspect) * coverScale
                + ScreenBreakFinisherTuning.FocalFallback,
            delta.Y * coverScale + ScreenBreakFinisherTuning.FocalFallback
        );
    }

    internal static Vector2 ArtUvToScreenUv(Vector2 artUv, Vector2 screenSize, int facingDir)
    {
        if (screenSize.X <= 0f || screenSize.Y <= 0f)
            return artUv;
        float aspect = MathF.Max(screenSize.X / screenSize.Y, 0.001f);
        float coverScale = ComputeCoverScale(screenSize);
        float flipX = facingDir < 0 ? -1f : 1f;
        float scaleX = MathF.Max(
            aspect / ScreenBreakFinisherTuning.CoverAspect * coverScale,
            0.001f
        );
        float scaleY = MathF.Max(coverScale, 0.001f);
        Vector2 offset = artUv - new Vector2(ScreenBreakFinisherTuning.FocalFallback);
        return new Vector2(
            ScreenBreakFinisherTuning.FocalFallback + offset.X * flipX / scaleX,
            ScreenBreakFinisherTuning.FocalFallback + offset.Y / scaleY
        );
    }

    internal static Vector2 GetSeamArtUv(float canonicalArtX)
    {
        float dxPx =
            (canonicalArtX - ScreenBreakFinisherTuning.CanonicalEpicenterX)
            * ScreenBreakFinisherTuning.CanonicalWidth;
        float yPx =
            ScreenBreakFinisherTuning.CanonicalEpicenterY
                * ScreenBreakFinisherTuning.CanonicalHeight
            + dxPx * MathF.Tan(ScreenBreakFinisherTuning.SlashAngleRad);
        return new Vector2(canonicalArtX, yPx / ScreenBreakFinisherTuning.CanonicalHeight);
    }

    internal static Vector2 GetSeamScreenPos(
        float canonicalArtX,
        Vector2 screenSize,
        int facingDir
    ) => ArtUvToScreenUv(GetSeamArtUv(canonicalArtX), screenSize, facingDir) * screenSize;

    internal static Vector2 GetEpicenterScreenPos(Vector2 screenSize, int facingDir) =>
        GetSeamScreenPos(ScreenBreakFinisherTuning.CanonicalEpicenterX, screenSize, facingDir);

    internal static Matrix AdjustViewTransformZoom(
        Matrix viewTransform,
        Vector2 screenSize,
        float currentUltZoom,
        float targetUltZoom
    )
    {
        if (
            screenSize.X <= 0f
            || screenSize.Y <= 0f
            || currentUltZoom <= 0.01f
            || !float.IsFinite(currentUltZoom)
            || targetUltZoom <= 0.01f
            || !float.IsFinite(targetUltZoom)
            || MathF.Abs(currentUltZoom - targetUltZoom) < 0.0005f
        )
            return viewTransform;

        float ratio = targetUltZoom / currentUltZoom;
        Vector2 half = screenSize * 0.5f;
        return viewTransform
            * Matrix.CreateTranslation(-half.X, -half.Y, 0f)
            * Matrix.CreateScale(ratio, ratio, 1f)
            * Matrix.CreateTranslation(half.X, half.Y, 0f);
    }

    internal static Vector2 ScreenPosToWorld(
        Vector2 screenPos,
        Vector2 screenPosition,
        Matrix viewTransform
    )
    {
        if (MathF.Abs(viewTransform.Determinant()) <= 1e-6f)
            return screenPosition + screenPos;
        var inv = Matrix.Invert(viewTransform);
        return screenPosition + Vector2.Transform(screenPos, inv);
    }

    internal static (Vector2 WorldCenter, float WorldAngle) GetResurgeSeamWorld(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix viewTransform,
        int facingDir,
        Vector2 fallbackWorld
    )
    {
        float screenAngle = GetSeamAngle(facingDir);
        if (screenSize.X <= 0f || screenSize.Y <= 0f)
            return (fallbackWorld, screenAngle);
        Vector2 epicenterScreen = GetEpicenterScreenPos(screenSize, facingDir);
        Vector2 stepScreen =
            epicenterScreen + new Vector2(MathF.Cos(screenAngle), MathF.Sin(screenAngle)) * 100f;
        Vector2 worldCenter;
        Vector2 worldNext;
        if (MathF.Abs(viewTransform.Determinant()) <= 1e-6f)
        {
            worldCenter = screenPosition + epicenterScreen;
            worldNext = screenPosition + stepScreen;
        }
        else
        {
            var inv = Matrix.Invert(viewTransform);
            worldCenter = screenPosition + Vector2.Transform(epicenterScreen, inv);
            worldNext = screenPosition + Vector2.Transform(stepScreen, inv);
        }
        Vector2 delta = worldNext - worldCenter;
        float worldAngle = delta.LengthSquared() > 1e-6f ? delta.ToRotation() : screenAngle;
        return (worldCenter, worldAngle);
    }

    internal static (Vector2 WorldCenter, float WorldAngle) GetResurgeSeamWorld(
        int facingDir,
        Vector2 fallbackWorld
    )
    {
        if (Main.dedServ || Main.screenWidth <= 0 || Main.screenHeight <= 0)
            return (fallbackWorld, GetSeamAngle(facingDir));
        Matrix viewTransform = Main.GameViewMatrix?.TransformationMatrix ?? Matrix.Identity;
        return GetResurgeSeamWorld(
            Main.screenPosition,
            new Vector2(Main.screenWidth, Main.screenHeight),
            viewTransform,
            facingDir,
            fallbackWorld
        );
    }

    private static void DrawPhase1Sparks(SpriteBatch batch, Vector2 size, float soften)
    {
        float u = MathHelper.Clamp(progress / ScreenBreakFinisherTuning.CraterStart, 0f, 1f);
        float env = MathF.Sin(MathHelper.Clamp(u, 0f, 1f) * MathF.PI) * soften;
        if (env <= 0.01f)
            return;

        Vector2 center = GetEpicenterScreenPos(size, activeFacingDir);
        float slashAngle = GetSeamAngle(activeFacingDir);
        float slashCos = MathF.Cos(slashAngle);
        float slashSin = MathF.Sin(slashAngle);
        Vector2 cutDir = new(slashCos, slashSin);
        Vector2 cutNrm = new(-slashSin, slashCos);
        float scale = size.Y / MathF.Max(ComputeCoverScale(size), 0.001f);

        for (int i = 0; i < ScreenBreakFinisherTuning.Phase1SparkCount; i++)
        {
            float h1 = Hash01(i * 1.37f + 0.19f);
            float h2 = Hash01(i * 2.71f + 0.53f);
            float h3 = Hash01(i * 4.13f + 0.87f);
            float along = (h1 - 0.5f) * 2f * ScreenBreakFinisherTuning.Phase1SparkSpan * scale;
            float perp = (h2 - 0.5f) * 0.06f * scale;
            float travel = (u * (0.55f + 0.85f * h3)) * 0.14f * scale;
            float dirAngle = slashAngle + (h3 - 0.5f) * 1.25f;
            Vector2 dir = new(MathF.Cos(dirAngle), MathF.Sin(dirAngle));
            if (along < 0f)
                dir = -dir;
            Vector2 start = center + cutDir * along + cutNrm * perp + dir * travel;
            float len = ScreenBreakFinisherTuning.Phase1SparkLength * (0.45f + 0.85f * h2);
            Color tint =
                (
                    i % 3 == 0
                        ? ScreenBreakFinisherTuning.KineticHotCore
                        : ScreenBreakFinisherTuning.KineticCrimson
                ) * (env * (0.55f + 0.45f * h3));
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                start + dir * len,
                tint,
                ScreenBreakFinisherTuning.Phase1SparkWidth
            );
        }
    }

    private static void DrawPhase2Kinetics(SpriteBatch batch, Vector2 size, float soften)
    {
        float t = MathHelper.Clamp(
            (progress - ScreenBreakFinisherTuning.CraterStart)
                / (ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CraterStart),
            0f,
            1f
        );
        float burst = (1f - MathF.Exp(-9f * t)) * (1f - SmoothStep(0.76f, 1f, t)) * soften;
        if (burst <= 0.01f)
            return;

        Vector2 center = GetEpicenterScreenPos(size, activeFacingDir);
        float scale = size.Y / MathF.Max(ComputeCoverScale(size), 0.001f);
        DrawRadialStreaks(batch, center, scale, t, burst);
        DrawRadialEmbers(batch, center, scale, t, burst);
    }

    private static void DrawRadialStreaks(
        SpriteBatch batch,
        Vector2 center,
        float scale,
        float t,
        float burst
    )
    {
        for (int i = 0; i < ScreenBreakFinisherTuning.Phase2StreakCount; i++)
        {
            float h1 = Hash01(i * ScreenBreakFinisherTuning.SparkSeedStep + 0.11f);
            float h2 = Hash01(i * 2.39f + 0.47f);
            float ang =
                (MathF.Tau * i / ScreenBreakFinisherTuning.Phase2StreakCount) + (h1 - 0.5f) * 0.22f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float radius =
                MathHelper.Lerp(
                    ScreenBreakFinisherTuning.Phase2StreakMinR,
                    ScreenBreakFinisherTuning.Phase2StreakMaxR,
                    MathHelper.Clamp(h2 * 0.55f + t * (0.45f + 0.65f * h1), 0f, 1f)
                ) * scale;
            float len =
                MathHelper.Lerp(
                    ScreenBreakFinisherTuning.Phase2StreakMinLen,
                    ScreenBreakFinisherTuning.Phase2StreakMaxLen,
                    h1
                ) * (0.65f + 0.45f * (1f - t));
            Color tint =
                (
                    i % 4 == 0
                        ? ScreenBreakFinisherTuning.KineticHotCore
                        : ScreenBreakFinisherTuning.KineticCrimson
                ) * (burst * (0.35f + 0.55f * (1f - t * 0.6f)));
            Vector2 start = center + dir * radius;
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                start + dir * len,
                tint,
                ScreenBreakFinisherTuning.Phase2StreakWidth * (0.7f + 0.5f * h2)
            );
        }
    }

    private static void DrawRadialEmbers(
        SpriteBatch batch,
        Vector2 center,
        float scale,
        float t,
        float burst
    )
    {
        for (int i = 0; i < ScreenBreakFinisherTuning.Phase2EmberCount; i++)
        {
            float h1 = Hash01(i * 3.17f + 0.29f);
            float h2 = Hash01(i * 5.03f + 0.71f);
            float ang = h1 * MathF.Tau;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float radius =
                MathHelper.Lerp(
                    ScreenBreakFinisherTuning.Phase2EmberMinR,
                    ScreenBreakFinisherTuning.Phase2EmberMaxR,
                    MathHelper.Clamp(h2 * 0.45f + t * (0.60f + 0.55f * h1), 0f, 1f)
                ) * scale;
            Vector2 pos = center + dir * radius;
            float emberLen = ScreenBreakFinisherTuning.Phase2EmberSize * (0.75f + 0.9f * h2);
            Color tint =
                (
                    i % 3 == 0
                        ? ScreenBreakFinisherTuning.KineticHotCore
                        : ScreenBreakFinisherTuning.KineticEmber
                ) * (burst * (0.45f + 0.55f * h1));
            Weep2DPrimitives.DrawLine(
                batch,
                pos,
                pos + dir * emberLen,
                tint,
                ScreenBreakFinisherTuning.Phase2EmberSize * 0.65f
            );
        }
    }

    private static bool IsTargetBound(GraphicsDevice device, RenderTarget2D? target)
    {
        RenderTargetBinding[] bindings = device.GetRenderTargets();
        return target is null
            ? bindings.Length == 0
            : bindings.Length == 1 && ReferenceEquals(bindings[0].RenderTarget, target);
    }

    private static float Hash01(float seed)
    {
        float v = MathF.Sin(seed * 127.1f + 311.7f) * 43758.5453f;
        return v - MathF.Floor(v);
    }
}
