using System;
using System.Runtime.InteropServices;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Pure config policy, Z-depth layer routing, and zero-alloc polyline builders for red-blade lightning.
/// </summary>
internal static class NaughtDomainAttackLightningPolicy
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct Policy(bool IsReducedQuality, bool SoftenFlashes);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct CoilStyle(
        float HalfWidth,
        float Opacity,
        float Flash,
        int MinDuration,
        int MaxDuration,
        float MinOffsetPx,
        float MaxOffsetPx,
        float TipOvershootFrac,
        float FlipSign
    )
    {
        internal static CoilStyle HeldBlade(float flipSign) =>
            new(
                RedBladeLightningTuning.HeldCoilHalfWidth,
                RedBladeLightningTuning.HeldCoilOpacity,
                RedBladeLightningTuning.DefaultFlash,
                RedBladeLightningTuning.HeldCoilDurationMin,
                RedBladeLightningTuning.HeldCoilDurationMax,
                RedBladeLightningTuning.HeldCoilOffsetMinPx,
                RedBladeLightningTuning.HeldCoilOffsetMaxPx,
                RedBladeLightningTuning.HeldCoilTipOvershootFrac,
                flipSign
            );

        internal static CoilStyle UltBlade(float glowIntensity, float flipSign)
        {
            float glowT = MathHelper.Clamp(
                (glowIntensity - RedBladeLightningTuning.UltMinGlowIntensity)
                    / (1f - RedBladeLightningTuning.UltMinGlowIntensity),
                0f,
                1f
            );
            return new(
                RedBladeLightningTuning.UltCoilHalfWidth,
                MathHelper.Lerp(
                    RedBladeLightningTuning.UltCoilMinOpacity,
                    RedBladeLightningTuning.UltCoilOpacity,
                    glowT
                ),
                MathHelper.Lerp(
                    RedBladeLightningTuning.SubtleFlash,
                    RedBladeLightningTuning.PeakFlash,
                    glowT
                ),
                RedBladeLightningTuning.UltCoilDurationMin,
                RedBladeLightningTuning.UltCoilDurationMax,
                RedBladeLightningTuning.UltCoilOffsetMinPx,
                RedBladeLightningTuning.UltCoilOffsetMaxPx,
                RedBladeLightningTuning.HeldCoilTipOvershootFrac,
                flipSign
            );
        }
    }

    internal static Policy ReadPolicy()
    {
        WeepClientConfig? cfg = WeepClientConfig.Instance;
        return cfg is null
            ? new Policy(false, false)
            : new Policy(
                cfg.DomainVfxQuality == DomainVfxQuality.Reduced,
                cfg.SoftenScreenBreakFlashes
            );
    }

    internal static bool ShouldEmitNormalAccent(in Policy policy) => !policy.IsReducedQuality;

    internal static bool ShouldEmitUltBladeLightning(
        bool isSheathPoseActive,
        bool isSheathing,
        bool isScreenBreakActive,
        bool strikeReleased
    ) => !isSheathPoseActive && !isSheathing && (!isScreenBreakActive || strikeReleased);

    internal static int ResolveForkCount(int requestedForks, in Policy policy) =>
        policy.IsReducedQuality ? 0 : Math.Max(0, requestedForks);

    internal static int ResolveDirectionalHitSparkCount(int baseCount, in Policy policy)
    {
        if (baseCount <= 0)
            return 0;

        return policy.IsReducedQuality ? Math.Max(1, baseCount / 2) : baseCount;
    }

    internal static ChrysosTrailLayer ResolveHeldBladeLayer(float bladeDepth) =>
        bladeDepth < RedBladeLightningTuning.HeldBehindDepthThreshold
            ? ChrysosTrailLayer.BehindPlayer
            : ChrysosTrailLayer.Foreground;

    internal static ChrysosTrailLayer ResolveUltBladeLayer(float bladeMidZ, float playerPosZ) =>
        bladeMidZ < playerPosZ - RedBladeLightningTuning.UltBehindPlayerZOffset
            ? ChrysosTrailLayer.BehindPlayer
            : ChrysosTrailLayer.Foreground;

    internal static ChrysosLightningParams BuildLightningParams(
        float halfWidth,
        float baseOpacity,
        float baseFlash,
        float seed,
        in Policy policy
    ) =>
        new()
        {
            HalfWidth = halfWidth,
            Opacity = policy.SoftenFlashes
                ? baseOpacity * RedBladeLightningTuning.SoftenedOpacityScale
                : baseOpacity,
            Flash = policy.SoftenFlashes
                ? MathF.Min(baseFlash, RedBladeLightningTuning.SoftenedFlashCap)
                : baseFlash,
            Seed = seed,
            CoreWidth = RedBladeLightningTuning.CoreWidth,
            CrackAmp = RedBladeLightningTuning.CrackAmp,
            DarkEdge = RedBladeLightningTuning.DarkEdge,
            TaperEnds = RedBladeLightningTuning.TaperEnds,
            Palette = RedBladeLightningTuning.Palette,
        };

    internal static bool TryBuildCoilPolyline(
        Vector2 hiltWorld,
        Vector2 tipWorld,
        in CoilStyle style,
        int pointCount,
        ReadOnlySpan<float> jitterSamples,
        Span<Vector2> dest,
        out int written
    )
    {
        written = 0;
        if (!IsFinite(hiltWorld) || !IsFinite(tipWorld))
            return false;

        Vector2 axis = tipWorld - hiltWorld;
        float length = axis.Length();
        if (!float.IsFinite(length) || length < RedBladeLightningTuning.MinBoltLengthPx)
            return false;

        int count = Math.Clamp(
            pointCount,
            3,
            Math.Min(dest.Length, RedBladeLightningTuning.MaxStackPolylinePoints)
        );
        Vector2 dir = axis / length;
        float sign = style.FlipSign < 0f ? -1f : 1f;
        Vector2 perp = new(-dir.Y * sign, dir.X * sign);
        Vector2 endPoint = tipWorld + dir * (length * style.TipOvershootFrac);

        dest[0] = hiltWorld;
        dest[count - 1] = endPoint;
        for (int i = 1; i < count - 1; i++)
        {
            float t = i / (float)(count - 1);
            float sample =
                i < jitterSamples.Length ? MathHelper.Clamp(jitterSamples[i], 0f, 1f) : 0.5f;
            float offset = MathHelper.Lerp(style.MinOffsetPx, style.MaxOffsetPx, sample);
            float side = (i & 1) == 1 ? 1f : -1f;
            dest[i] = Vector2.Lerp(hiltWorld, endPoint, t) + perp * (side * offset);
        }

        written = count;
        return true;
    }

    internal static bool TryBuildArcRimPolyline(
        in NaughtSlashArcDef def,
        Vector2 center,
        float localTick,
        float sweepP,
        bool isBeat4,
        ReadOnlySpan<float> jitterSamples,
        Span<Vector2> dest,
        out int written
    )
    {
        written = 0;
        if (!IsFinite(center) || !float.IsFinite(localTick) || !float.IsFinite(sweepP))
            return false;

        int targetCount = isBeat4
            ? RedBladeLightningTuning.Beat4RimPointCount
            : RedBladeLightningTuning.NormalRimPointCount;
        int count = Math.Clamp(
            targetCount,
            3,
            Math.Min(dest.Length, RedBladeLightningTuning.MaxStackPolylinePoints)
        );
        float spanSample =
            jitterSamples.Length > 0 ? MathHelper.Clamp(jitterSamples[0], 0f, 1f) : 0.5f;
        float spanFrac = isBeat4
            ? MathHelper.Lerp(
                RedBladeLightningTuning.Beat4RimSpanMin,
                RedBladeLightningTuning.Beat4RimSpanMax,
                spanSample
            )
            : MathHelper.Lerp(
                RedBladeLightningTuning.NormalRimSpanMin,
                RedBladeLightningTuning.NormalRimSpanMax,
                spanSample
            );
        float minJitter = isBeat4
            ? RedBladeLightningTuning.Beat4RimJitterMinPx
            : RedBladeLightningTuning.NormalRimJitterMinPx;
        float maxJitter = isBeat4
            ? RedBladeLightningTuning.Beat4RimJitterMaxPx
            : RedBladeLightningTuning.NormalRimJitterMaxPx;

        float uEnd = MathHelper.Clamp(sweepP, 0.25f, 0.96f);
        float uStart = MathF.Max(0.06f, uEnd - spanFrac);
        for (int i = 0; i < count; i++)
        {
            float u = MathHelper.Lerp(uStart, uEnd, i / (float)(count - 1));
            Vector2 pt = NaughtSlashArcGeometry.OuterPointAt(in def, center, u, localTick);
            if (!IsFinite(pt))
                return false;

            if (i > 0 && i < count - 1)
            {
                Vector2 radial = (pt - center).SafeNormalize(Vector2.UnitY);
                float sample =
                    i < jitterSamples.Length ? MathHelper.Clamp(jitterSamples[i], 0f, 1f) : 0.5f;
                float jitter = MathHelper.Lerp(minJitter, maxJitter, sample);
                pt += radial * (((i & 1) == 1 ? 1f : -1f) * jitter);
            }

            dest[i] = pt;
        }

        written = count;
        return Vector2.DistanceSquared(dest[0], dest[count - 1])
            >= RedBladeLightningTuning.MinBoltLengthPx * RedBladeLightningTuning.MinBoltLengthPx;
    }

    internal static bool IsFinite(Vector2 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y);
}
