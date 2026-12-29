using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Pure static immediate-mode renderer for jagged midpoint-displaced Octobolt lightning
/// using ChrysosLib's ChrysosLightning shader and width-corrected mitered triangle strips.
/// </summary>
internal static class OctoboltLightningDrawer
{
    private const int MaxLightningPoints = 17;
    private const int MaxLightningVerts = MaxLightningPoints * 2;
    private static readonly Vector2[] lightningMainScratch = new Vector2[MaxLightningPoints];
    private static readonly Vector2[] lightningBranchScratch = new Vector2[9];
    private static readonly Vector2[] lightningSubBranchScratch = new Vector2[5];
    private static readonly ChrysosVertex2D[] lightningVertScratch = new ChrysosVertex2D[
        MaxLightningVerts
    ];

    internal static void DrawAnimeLightningBolt(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 start,
        Vector2 end,
        float halfWidth,
        float branchHalfWidth,
        float progress,
        float flash,
        float opacity,
        float seed,
        int jitterStep,
        bool includeBranches = true,
        float jitterScale = 1f
    )
    {
        Vector2 span = end - start;
        float lenSq = span.LengthSquared();
        if (
            !scope.IsValid
            || scope.Device is not { IsDisposed: false }
            || opacity <= 0.01f
            || lenSq < 64f
        )
            return;

        float clampedProgress = MathHelper.Clamp(progress, 0f, 1f);
        float ageFade = 1f - MathHelper.Clamp((clampedProgress - 0.55f) / 0.45f, 0f, 1f) * 0.65f;
        float effectiveOpacity = opacity * ageFade;
        if (effectiveOpacity <= 0.01f)
            return;

        float widthAgeScale = MathHelper.Lerp(1f, 0.58f, clampedProgress);
        float scaledHalfWidth = halfWidth * widthAgeScale;
        float len = MathF.Sqrt(lenSq);
        int subdivisions = len >= 110f ? 4 : 3;
        float amp =
            MathHelper.Clamp(
                len * WeepOctoboltTuning.LightningJitterRatio,
                WeepOctoboltTuning.LightningMinAmpPx,
                WeepOctoboltTuning.LightningMaxAmpPx
            ) * jitterScale;

        int pointCount = BuildMidpointBolt(
            start,
            end,
            subdivisions,
            amp,
            seed,
            jitterStep,
            lightningMainScratch
        );
        ReadOnlySpan<Vector2> mainPts = lightningMainScratch.AsSpan(0, pointCount);
        DrawLightningPolyline(
            ref scope,
            mainPts,
            scaledHalfWidth,
            endWidthRatio: 0.72f,
            flash,
            effectiveOpacity,
            seed,
            taperEnds: 0.82f
        );

        if (!includeBranches || branchHalfWidth <= 0.5f || pointCount < 5)
            return;

        DrawLightningBranches(
            ref scope,
            mainPts,
            span / len,
            len,
            branchHalfWidth * widthAgeScale,
            flash,
            effectiveOpacity,
            seed,
            jitterStep
        );
    }

    private static void DrawLightningBranches(
        ref OctoboltVfxRenderer.PassScope scope,
        ReadOnlySpan<Vector2> mainPts,
        Vector2 mainDir,
        float len,
        float branchHalfWidth,
        float flash,
        float opacity,
        float seed,
        int jitterStep
    )
    {
        int lastInterior = mainPts.Length - 2;
        int branchCount = len >= 190f ? 2 : 1;
        for (int b = 0; b < branchCount; b++)
        {
            float slotT = (b + 1f) / (branchCount + 1f);
            float slotJitter = HashSigned(seed + 1.3f, jitterStep, b * 17 + 3) * 0.12f;
            int anchorIdx = Math.Clamp(
                (int)MathF.Round(MathHelper.Clamp(slotT + slotJitter, 0.22f, 0.78f) * lastInterior),
                1,
                lastInterior
            );
            Vector2 anchor = mainPts[anchorIdx];
            float side = (b & 1) == 0 ? 1f : -1f;
            if (HashSigned(seed + 2.1f, jitterStep, b * 13 + 7) < -0.55f)
                side = -side;

            float angleMag =
                0.28f + 0.36f * MathF.Abs(HashSigned(seed + 0.7f, jitterStep, b * 29 + 5));
            Vector2 branchDir = mainDir.RotatedBy(side * angleMag);
            float branchLen = MathF.Min(
                len * (0.15f + 0.12f * MathF.Abs(HashSigned(seed + 3.1f, jitterStep, b * 19 + 11))),
                44f
            );
            Vector2 tip = anchor + branchDir * branchLen;
            float branchSeed = seed + 0.61f + b * 0.23f;
            float branchAmp = MathHelper.Clamp(branchLen * 0.16f, 3.5f, 10f);

            int count = BuildMidpointBolt(
                anchor,
                tip,
                subdivisions: 2,
                branchAmp,
                branchSeed,
                jitterStep,
                lightningBranchScratch
            );
            ReadOnlySpan<Vector2> branchPts = lightningBranchScratch.AsSpan(0, count);
            DrawLightningPolyline(
                ref scope,
                branchPts,
                branchHalfWidth,
                endWidthRatio: 0.22f,
                flash * 0.55f,
                opacity * 0.72f,
                branchSeed,
                taperEnds: 0.65f
            );

            if (b == 0 && len >= 210f && branchLen >= 28f && count >= 4 && branchHalfWidth >= 2.2f)
            {
                DrawSubBranch(
                    ref scope,
                    branchPts[2],
                    branchDir,
                    side,
                    branchLen,
                    branchHalfWidth,
                    flash,
                    opacity,
                    branchSeed,
                    jitterStep
                );
            }
        }
    }

    private static void DrawSubBranch(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 root,
        Vector2 parentDir,
        float parentSide,
        float parentLen,
        float parentHalfWidth,
        float flash,
        float opacity,
        float parentSeed,
        int jitterStep
    )
    {
        float subSign = HashSigned(parentSeed, jitterStep, 71) >= 0f ? parentSide : -parentSide;
        float subAngle =
            subSign * (0.34f + 0.30f * MathF.Abs(HashSigned(parentSeed, jitterStep, 73)));
        Vector2 subTip = root + parentDir.RotatedBy(subAngle) * (parentLen * 0.42f);
        int subCount = BuildMidpointBolt(
            root,
            subTip,
            subdivisions: 1,
            MathHelper.Clamp(parentLen * 0.10f, 2.5f, 6.5f),
            parentSeed + 0.41f,
            jitterStep,
            lightningSubBranchScratch
        );
        DrawLightningPolyline(
            ref scope,
            lightningSubBranchScratch.AsSpan(0, subCount),
            parentHalfWidth * 0.65f,
            endWidthRatio: 0.20f,
            flash * 0.45f,
            opacity * 0.58f,
            parentSeed + 0.41f,
            taperEnds: 0.60f
        );
    }

    private static void DrawLightningPolyline(
        ref OctoboltVfxRenderer.PassScope scope,
        ReadOnlySpan<Vector2> pts,
        float baseHalfWidth,
        float endWidthRatio,
        float flash,
        float opacity,
        float seed,
        float taperEnds
    )
    {
        GraphicsDevice? device = scope.Device;
        if (
            pts.Length < 2
            || device is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.LightningShader, out Effect? fx)
        )
        {
            return;
        }

        Texture2D? riftNoise = OctoboltVfxRenderer.GetRiftNoiseTexture();
        Texture2D? noise = ChrysosShaders.NoiseSoft01?.Value ?? riftNoise;
        if (noise is not { IsDisposed: false })
            return;

        int vertCount = ExtrudeLightningStrip(pts, baseHalfWidth, endWidthRatio);
        if (vertCount < 4)
            return;

        device.Textures[0] = noise;
        device.SamplerStates[0] = SamplerState.LinearWrap;

        SetLightningShaderParams(ref scope, fx, flash, opacity, seed, taperEnds);

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawUserPrimitives(
                PrimitiveType.TriangleStrip,
                lightningVertScratch,
                0,
                vertCount - 2
            );
        }

        if (riftNoise is { IsDisposed: false })
            device.Textures[0] = riftNoise;
        device.SamplerStates[0] = SamplerState.LinearWrap;
    }

    private static void SetLightningShaderParams(
        ref OctoboltVfxRenderer.PassScope scope,
        Effect fx,
        float flash,
        float opacity,
        float seed,
        float taperEnds
    )
    {
        bool domainRed = scope.DomainRed;
        fx.Parameters["uWorldViewProjection"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uOpacity"]?.SetValue(MathHelper.Clamp(opacity, 0f, 1f));
        fx.Parameters["uFlash"]?.SetValue(MathHelper.Clamp(flash, 0f, 1.5f));
        fx.Parameters["uSeed"]?.SetValue(seed);
        fx.Parameters["uCoreWidth"]?.SetValue(WeepOctoboltTuning.LightningCoreWidth);
        fx.Parameters["uCrackAmp"]?.SetValue(WeepOctoboltTuning.LightningCrackAmp);
        fx.Parameters["uDarkEdge"]?.SetValue(WeepOctoboltTuning.LightningDarkEdge);
        fx.Parameters["uTaperEnds"]?.SetValue(taperEnds);

        fx.Parameters["uColHot"]
            ?.SetValue(
                domainRed
                    ? WeepOctoboltTuning.DomainLightningHotVec
                    : WeepOctoboltTuning.LightningHotVec
            );
        fx.Parameters["uColBright"]
            ?.SetValue(
                domainRed
                    ? WeepOctoboltTuning.DomainLightningBrightVec
                    : WeepOctoboltTuning.LightningBrightVec
            );
        fx.Parameters["uColDeep"]
            ?.SetValue(
                domainRed
                    ? WeepOctoboltTuning.DomainLightningDeepVec
                    : WeepOctoboltTuning.LightningDeepVec
            );
        fx.Parameters["uColDark"]
            ?.SetValue(
                domainRed
                    ? WeepOctoboltTuning.DomainLightningDarkVec
                    : WeepOctoboltTuning.LightningDarkVec
            );
        fx.Parameters["uColGlint"]
            ?.SetValue(
                domainRed
                    ? WeepOctoboltTuning.DomainLightningGlintVec
                    : WeepOctoboltTuning.LightningGlintVec
            );
    }

    private static int BuildMidpointBolt(
        Vector2 start,
        Vector2 end,
        int subdivisions,
        float initialAmp,
        float seed,
        int jitterStep,
        Span<Vector2> dest
    )
    {
        int segs = 1 << Math.Clamp(subdivisions, 1, 4);
        while (segs + 1 > dest.Length && segs > 2)
            segs >>= 1;

        dest[0] = start;
        dest[segs] = end;

        float amp = initialAmp;
        int step = segs;
        int salt = 1;
        while (step > 1)
        {
            int half = step >> 1;
            for (int i = 0; i < segs; i += step)
            {
                Vector2 a = dest[i];
                Vector2 b = dest[i + step];
                Vector2 delta = b - a;
                Vector2 mid = (a + b) * 0.5f;
                float segLen = delta.Length();
                if (segLen > 0.001f)
                {
                    Vector2 perp = new(-delta.Y / segLen, delta.X / segLen);
                    float raw = HashSigned(seed, jitterStep, salt++);
                    float levelScale = step == segs ? 0.55f : 1f;
                    float along = HashSigned(seed, jitterStep, salt++) * 0.12f;
                    mid += delta * along + perp * (raw * amp * levelScale);
                }
                dest[i + half] = mid;
            }
            step = half;
            amp *= WeepOctoboltTuning.LightningJitterDecay;
        }

        return segs + 1;
    }

    private static int ExtrudeLightningStrip(
        ReadOnlySpan<Vector2> pts,
        float baseHalfWidth,
        float endWidthRatio
    )
    {
        int count = Math.Min(pts.Length, MaxLightningPoints);
        if (count < 2)
            return 0;

        Span<float> arcLen = stackalloc float[MaxLightningPoints];
        arcLen[0] = 0f;
        float totalLen = 0f;
        for (int i = 1; i < count; i++)
        {
            totalLen += Vector2.Distance(pts[i - 1], pts[i]);
            arcLen[i] = totalLen;
        }

        if (totalLen < 0.001f)
            return 0;

        Vector2 prevNormal = Vector2.UnitY;
        float miterLimit = WeepOctoboltTuning.LightningMiterLimit;
        for (int i = 0; i < count; i++)
        {
            Vector2 normal = ComputeMiterNormal(
                pts,
                i,
                count,
                prevNormal,
                miterLimit,
                out float miter
            );
            prevNormal = normal;

            float u = arcLen[i] / totalLen;
            float hw = MathF.Max(0.5f, baseHalfWidth * MathHelper.Lerp(1f, endWidthRatio, u));
            float w = MathF.Max(hw, 1e-4f);
            Vector2 offset = normal * (hw * miter);

            int vIdx = i * 2;
            lightningVertScratch[vIdx] = new ChrysosVertex2D(
                pts[i] - offset,
                Color.White,
                new Vector3(u, 0.5f - 0.5f * w, w)
            );
            lightningVertScratch[vIdx + 1] = new ChrysosVertex2D(
                pts[i] + offset,
                Color.White,
                new Vector3(u, 0.5f + 0.5f * w, w)
            );
        }

        return count * 2;
    }

    private static Vector2 ComputeMiterNormal(
        ReadOnlySpan<Vector2> pts,
        int index,
        int count,
        Vector2 prevNormal,
        float miterLimit,
        out float miterScale
    )
    {
        miterScale = 1f;
        if (index == 0)
            return PerpNormalized(pts[1] - pts[0], prevNormal);
        if (index == count - 1)
            return PerpNormalized(pts[count - 1] - pts[count - 2], prevNormal);

        Vector2 nIn = PerpNormalized(pts[index] - pts[index - 1], prevNormal);
        Vector2 nOut = PerpNormalized(pts[index + 1] - pts[index], nIn);
        Vector2 avg = nIn + nOut;
        if (avg.LengthSquared() < 1e-6f)
            return nIn;

        avg.Normalize();
        float denom = Vector2.Dot(avg, nIn);
        if (denom < 1e-3f)
            return nIn;

        miterScale = MathF.Min(1f / denom, miterLimit);
        return avg;
    }

    private static Vector2 PerpNormalized(Vector2 delta, Vector2 fallback)
    {
        float lenSq = delta.LengthSquared();
        if (lenSq < 1e-6f)
            return fallback;
        float inv = 1f / MathF.Sqrt(lenSq);
        return new Vector2(-delta.Y * inv, delta.X * inv);
    }

    private static float HashSigned(float seed, int step, int salt)
    {
        float x = MathF.Sin(seed * 127.1f + step * 311.7f + salt * 74.7f) * 43758.5453f;
        float frac = x - MathF.Floor(x);
        return frac * 2f - 1f;
    }
}
