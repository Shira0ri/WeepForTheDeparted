using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class RedBladeLightningTuningTests
{
    internal static void Run()
    {
        VerifyReducedQualityPolicy();
        VerifySoftenFlashesClamping();
        VerifyDepthLayerRouting();
        VerifyUltBladeLightningHaltsOnSheathAndScreenBreak();
        VerifyPinnedBladeEndpointsSymmetry();
        VerifyCoilPolylineFinitenessAndFlipSymmetry();
        VerifyArcRimPolylineAcrossOrientations();
    }

    private static void VerifyReducedQualityPolicy()
    {
        var full = new NaughtDomainAttackLightningPolicy.Policy(
            IsReducedQuality: false,
            SoftenFlashes: false
        );
        var reduced = new NaughtDomainAttackLightningPolicy.Policy(
            IsReducedQuality: true,
            SoftenFlashes: false
        );

        if (!NaughtDomainAttackLightningPolicy.ShouldEmitNormalAccent(in full))
            throw new InvalidOperationException(
                "Full quality must emit normal red-blade rim accents."
            );
        if (NaughtDomainAttackLightningPolicy.ShouldEmitNormalAccent(in reduced))
            throw new InvalidOperationException(
                "Reduced quality must skip normal red-blade accents."
            );

        if (NaughtDomainAttackLightningPolicy.ResolveForkCount(2, in full) != 2)
            throw new InvalidOperationException("Full quality must preserve requested fork count.");
        if (NaughtDomainAttackLightningPolicy.ResolveForkCount(2, in reduced) != 0)
            throw new InvalidOperationException("Reduced quality must force ForkCount to 0.");

        if (NaughtDomainAttackLightningPolicy.ResolveDirectionalHitSparkCount(4, in full) != 4)
            throw new InvalidOperationException(
                "Full quality must preserve directional hit-spark count."
            );
        if (NaughtDomainAttackLightningPolicy.ResolveDirectionalHitSparkCount(4, in reduced) != 2)
            throw new InvalidOperationException(
                "Reduced quality must halve directional hit-spark count."
            );
        if (NaughtDomainAttackLightningPolicy.ResolveDirectionalHitSparkCount(1, in reduced) != 1)
            throw new InvalidOperationException(
                "Reduced quality must retain at least 1 hit spark when base > 0."
            );
    }

    private static void VerifySoftenFlashesClamping()
    {
        var normal = new NaughtDomainAttackLightningPolicy.Policy(
            IsReducedQuality: false,
            SoftenFlashes: false
        );
        var softened = new NaughtDomainAttackLightningPolicy.Policy(
            IsReducedQuality: false,
            SoftenFlashes: true
        );

        ChrysosLightningParams pNormal = NaughtDomainAttackLightningPolicy.BuildLightningParams(
            RedBladeLightningTuning.Beat4RimHalfWidth,
            baseOpacity: 1.0f,
            baseFlash: RedBladeLightningTuning.PeakFlash,
            seed: 1.5f,
            in normal
        );
        ChrysosLightningParams pSoft = NaughtDomainAttackLightningPolicy.BuildLightningParams(
            RedBladeLightningTuning.Beat4RimHalfWidth,
            baseOpacity: 1.0f,
            baseFlash: RedBladeLightningTuning.PeakFlash,
            seed: 1.5f,
            in softened
        );

        if (MathF.Abs(pNormal.Flash - RedBladeLightningTuning.PeakFlash) > 1e-5f)
            throw new InvalidOperationException("Normal flash should remain unclamped.");
        if (pSoft.Flash > RedBladeLightningTuning.SoftenedFlashCap + 1e-5f)
            throw new InvalidOperationException(
                $"SoftenScreenBreakFlashes must cap Flash <= {RedBladeLightningTuning.SoftenedFlashCap}."
            );
        if (MathF.Abs(pSoft.Opacity - RedBladeLightningTuning.SoftenedOpacityScale) > 1e-5f)
            throw new InvalidOperationException(
                "SoftenScreenBreakFlashes must scale opacity by 0.85f."
            );
        if (pSoft.Palette != RedBladeLightningTuning.Palette)
            throw new InvalidOperationException(
                "Red blade bolts must use RedBladeLightningTuning.Palette."
            );
    }

    private static void VerifyDepthLayerRouting()
    {
        if (
            NaughtDomainAttackLightningPolicy.ResolveHeldBladeLayer(-0.20f)
            != ChrysosTrailLayer.BehindPlayer
        )
            throw new InvalidOperationException(
                "Held blade at depth < -0.15 must route BehindPlayer."
            );
        if (
            NaughtDomainAttackLightningPolicy.ResolveHeldBladeLayer(-0.10f)
            != ChrysosTrailLayer.Foreground
        )
            throw new InvalidOperationException(
                "Held blade at depth >= -0.15 must route Foreground."
            );

        if (
            NaughtDomainAttackLightningPolicy.ResolveUltBladeLayer(-10f, 0f)
            != ChrysosTrailLayer.BehindPlayer
        )
            throw new InvalidOperationException(
                "Ult 3D blade at midZ < playerZ - 6 must route BehindPlayer."
            );
        if (
            NaughtDomainAttackLightningPolicy.ResolveUltBladeLayer(-4f, 0f)
            != ChrysosTrailLayer.Foreground
        )
            throw new InvalidOperationException(
                "Ult 3D blade at midZ >= playerZ - 6 must route Foreground."
            );
    }

    private static void VerifyUltBladeLightningHaltsOnSheathAndScreenBreak()
    {
        if (
            !NaughtDomainAttackLightningPolicy.ShouldEmitUltBladeLightning(
                isSheathPoseActive: false,
                isSheathing: false,
                isScreenBreakActive: false,
                strikeReleased: false
            )
        )
            throw new InvalidOperationException(
                "Active Ult 3D combat pose must emit red-blade lightning."
            );
        if (
            NaughtDomainAttackLightningPolicy.ShouldEmitUltBladeLightning(
                isSheathPoseActive: true,
                isSheathing: false,
                isScreenBreakActive: false,
                strikeReleased: true
            )
        )
            throw new InvalidOperationException("Sheath pose must halt Ult red-blade lightning.");
        if (
            NaughtDomainAttackLightningPolicy.ShouldEmitUltBladeLightning(
                isSheathPoseActive: false,
                isSheathing: true,
                isScreenBreakActive: false,
                strikeReleased: true
            )
        )
            throw new InvalidOperationException("Sheathing must halt Ult red-blade lightning.");
        if (
            NaughtDomainAttackLightningPolicy.ShouldEmitUltBladeLightning(
                isSheathPoseActive: false,
                isSheathing: false,
                isScreenBreakActive: true,
                strikeReleased: false
            )
        )
            throw new InvalidOperationException(
                "Active ScreenBreak must halt ongoing Ult red-blade coils."
            );
        if (
            !NaughtDomainAttackLightningPolicy.ShouldEmitUltBladeLightning(
                isSheathPoseActive: false,
                isSheathing: false,
                isScreenBreakActive: true,
                strikeReleased: true
            )
        )
            throw new InvalidOperationException(
                "Same-tick Resurge strike release must still emit its peak burst."
            );
    }

    private static void VerifyPinnedBladeEndpointsSymmetry()
    {
        var hand = new Vector2(512f, 320f);
        var texDims = new Vector2(180f, 180f);
        float scale = 1.1f;

        float[] testAngles =
        [
            0f,
            MathHelper.Pi,
            MathHelper.PiOver4,
            -MathHelper.PiOver4,
            3f * MathHelper.PiOver4,
        ];
        float expectedLength = -1f;

        foreach (float angle in testAngles)
        {
            NaughtHeldSwingVfx.ComputePinnedBladeEndpoints(
                hand,
                angle,
                scale,
                texDims,
                flipVertical: false,
                out Vector2 hiltA,
                out Vector2 tipA
            );
            NaughtHeldSwingVfx.ComputePinnedBladeEndpoints(
                hand,
                angle,
                scale,
                texDims,
                flipVertical: true,
                out Vector2 hiltB,
                out Vector2 tipB
            );

            if (hiltA != hand || hiltB != hand)
                throw new InvalidOperationException("Pinned blade hilt must anchor at handWorld.");
            if (!IsFinite(tipA) || !IsFinite(tipB))
                throw new InvalidOperationException("Pinned blade tip must be finite.");
            if (Vector2.Distance(tipA, tipB) > 1e-3f)
                throw new InvalidOperationException(
                    "Vertical flip must preserve exact world hilt->tip vector."
                );

            float len = Vector2.Distance(hiltA, tipA);
            if (expectedLength < 0f)
                expectedLength = len;
            else if (MathF.Abs(len - expectedLength) > 1e-3f)
                throw new InvalidOperationException(
                    "Blade span length must stay invariant across aim angles."
                );

            Vector2 dir = (tipA - hiltA) / len;
            Vector2 expectedDir = angle.ToRotationVector2();
            if (Vector2.Distance(dir, expectedDir) > 1e-3f)
                throw new InvalidOperationException(
                    "Blade tip direction must match bladeRotation."
                );
        }
    }

    private static void VerifyCoilPolylineFinitenessAndFlipSymmetry()
    {
        var hilt = new Vector2(400f, 300f);
        var tip = new Vector2(560f, 220f);
        ReadOnlySpan<float> jitter = [0.2f, 0.5f, 0.8f, 0.3f, 0.7f, 0.4f, 0.6f];

        Span<Vector2> posPts = stackalloc Vector2[8];
        Span<Vector2> negPts = stackalloc Vector2[8];
        var posStyle = NaughtDomainAttackLightningPolicy.CoilStyle.HeldBlade(1f);
        var negStyle = NaughtDomainAttackLightningPolicy.CoilStyle.HeldBlade(-1f);

        if (
            !NaughtDomainAttackLightningPolicy.TryBuildCoilPolyline(
                hilt,
                tip,
                in posStyle,
                pointCount: 7,
                jitter,
                posPts,
                out int posWritten
            )
            || !NaughtDomainAttackLightningPolicy.TryBuildCoilPolyline(
                hilt,
                tip,
                in negStyle,
                pointCount: 7,
                jitter,
                negPts,
                out int negWritten
            )
        )
            throw new InvalidOperationException("Valid coil polyline build failed.");

        if (posWritten != 7 || negWritten != 7)
            throw new InvalidOperationException(
                "Coil polyline did not write requested point count."
            );
        if (posPts[0] != hilt || negPts[0] != hilt)
            throw new InvalidOperationException("Coil polyline must start at hiltWorld.");
        if (Vector2.Distance(posPts[6], negPts[6]) > 1e-3f)
            throw new InvalidOperationException("Coil endpoints must match across flip signs.");

        for (int i = 0; i < 7; i++)
        {
            if (!IsFinite(posPts[i]) || !IsFinite(negPts[i]))
                throw new InvalidOperationException("Coil polyline produced non-finite point.");
        }

        Vector2 midpoint = (posPts[1] + negPts[1]) * 0.5f;
        var spinePt = Vector2.Lerp(hilt, posPts[6], 1f / 6f);
        if (Vector2.Distance(midpoint, spinePt) > 1e-3f)
            throw new InvalidOperationException(
                "Positive/negative flip coils must mirror symmetrically across blade spine."
            );

        if (
            NaughtDomainAttackLightningPolicy.TryBuildCoilPolyline(
                hilt,
                new Vector2(float.NaN, 0f),
                in posStyle,
                5,
                jitter,
                posPts,
                out _
            )
        )
            throw new InvalidOperationException("NaN tip must be rejected.");
    }

    private static void VerifyArcRimPolylineAcrossOrientations()
    {
        ReadOnlySpan<float> jitter = [0.5f, 0.25f, 0.75f, 0.4f, 0.6f, 0.3f];
        Span<Vector2> pts = stackalloc Vector2[8];
        var center = new Vector2(640f, 360f);

        (float aim, int facing, int beat)[] cases =
        [
            (0f, 1, 0),
            (MathHelper.Pi, -1, 1),
            (-MathHelper.PiOver4, 1, 2),
            (3f * MathHelper.PiOver4, -1, 3),
        ];

        foreach ((float aim, int facing, int beat) in cases)
        {
            NaughtSlashArcDef def = NaughtSlashArcGeometry.BuildBeatDef(
                beat,
                aim,
                facing,
                150f,
                0.33f
            );
            bool isBeat4 = beat == 3;
            if (
                !NaughtDomainAttackLightningPolicy.TryBuildArcRimPolyline(
                    in def,
                    center,
                    localTick: def.GatherFrames + 2f,
                    sweepP: 0.72f,
                    isBeat4,
                    jitter,
                    pts,
                    out int written
                )
            )
                throw new InvalidOperationException(
                    $"Arc rim polyline build failed for beat {beat}."
                );

            int expected = isBeat4
                ? RedBladeLightningTuning.Beat4RimPointCount
                : RedBladeLightningTuning.NormalRimPointCount;
            if (written != expected)
                throw new InvalidOperationException("Arc rim polyline point count mismatch.");

            for (int i = 0; i < written; i++)
            {
                if (!IsFinite(pts[i]))
                    throw new InvalidOperationException(
                        "Arc rim polyline produced non-finite point."
                    );
            }
        }
    }

    private static bool IsFinite(Vector2 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y);
}
