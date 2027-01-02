using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using static WeepForTheDeparted.Common.Visuals.NaughtDomainAttackLightningPolicy;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Stateless procedural red-blade lightning emitter backed by ChrysosLightning.
/// </summary>
internal static class NaughtDomainAttackLightning
{
    internal static void SpawnBladeCoil(
        int ownerSlot,
        Vector2 hiltWorld,
        Vector2 tipWorld,
        ChrysosTrailLayer layer,
        in CoilStyle style
    )
    {
        if (!CanSpawnClientBolt())
            return;

        Policy policy = ReadPolicy();
        int pointCount = Main.rand.Next(
            RedBladeLightningTuning.HeldCoilPointsMin,
            RedBladeLightningTuning.HeldCoilPointsMax + 1
        );
        Span<float> jitter = stackalloc float[RedBladeLightningTuning.MaxStackPolylinePoints];
        FillRandomUnit(jitter[..pointCount]);
        Span<Vector2> pts = stackalloc Vector2[RedBladeLightningTuning.MaxStackPolylinePoints];
        if (
            !TryBuildCoilPolyline(
                hiltWorld,
                tipWorld,
                in style,
                pointCount,
                jitter,
                pts,
                out int written
            )
        )
            return;

        ChrysosLightningParams lp = BuildLightningParams(
            style.HalfWidth,
            style.Opacity,
            style.Flash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        int duration = Main.rand.Next(style.MinDuration, style.MaxDuration + 1);
        ChrysosLightning.SpawnPolyline(
            pts[..written],
            lp,
            BuildPolylineConfig(
                ownerSlot,
                duration,
                RedBladeLightningTuning.HeldCoilFadeDelay,
                layer
            )
        );
    }

    internal static void SpawnSlashRimArc(
        int ownerSlot,
        in NaughtSlashArcDef def,
        Vector2 center,
        float localTick,
        float sweepP,
        bool isBeat4
    )
    {
        if (!CanSpawnClientBolt())
            return;

        Policy policy = ReadPolicy();
        if (!isBeat4 && !ShouldEmitNormalAccent(in policy))
            return;

        Span<float> jitter = stackalloc float[RedBladeLightningTuning.MaxStackPolylinePoints];
        FillRandomUnit(jitter);
        Span<Vector2> pts = stackalloc Vector2[RedBladeLightningTuning.MaxStackPolylinePoints];
        if (
            !TryBuildArcRimPolyline(
                in def,
                center,
                localTick,
                sweepP,
                isBeat4,
                jitter,
                pts,
                out int written
            )
        )
            return;

        float uMid = MathHelper.Clamp(sweepP - 0.16f, 0.12f, 0.90f);
        ChrysosTrailLayer layer =
            def.FarDim > 0f
            && NaughtSlashArcGeometry.DepthAt(in def, uMid)
                < RedBladeLightningTuning.HeldBehindDepthThreshold
                ? ChrysosTrailLayer.BehindPlayer
                : ChrysosTrailLayer.Foreground;

        ChrysosLightningParams lp = BuildLightningParams(
            isBeat4
                ? RedBladeLightningTuning.Beat4RimHalfWidth
                : RedBladeLightningTuning.NormalRimHalfWidth,
            isBeat4
                ? RedBladeLightningTuning.Beat4RimOpacity
                : RedBladeLightningTuning.NormalRimOpacity,
            isBeat4 ? RedBladeLightningTuning.PeakFlash : RedBladeLightningTuning.DefaultFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        int duration = isBeat4
            ? Main.rand.Next(
                RedBladeLightningTuning.Beat4RimDurationMin,
                RedBladeLightningTuning.Beat4RimDurationMax + 1
            )
            : Main.rand.Next(
                RedBladeLightningTuning.NormalRimDurationMin,
                RedBladeLightningTuning.NormalRimDurationMax + 1
            );
        int fadeDelay = isBeat4
            ? RedBladeLightningTuning.Beat4RimFadeDelay
            : RedBladeLightningTuning.NormalRimFadeDelay;
        ChrysosLightning.SpawnPolyline(
            pts[..written],
            lp,
            BuildPolylineConfig(ownerSlot, duration, fadeDelay, layer)
        );

        if (!isBeat4)
            return;

        Vector2 tipWorld = pts[written - 1];
        Vector2 tangent = (tipWorld - pts[written - 2]).SafeNormalize(
            (tipWorld - center).SafeNormalize(Vector2.UnitX)
        );
        SpawnTipDischarge(ownerSlot, tipWorld, tangent, layer, in policy);
    }

    internal static void SpawnOctoboltRimAccent(
        int ownerSlot,
        Vector2 anchorWorld,
        float seamAngle,
        float halfLen
    )
    {
        if (!CanSpawnClientBolt())
            return;

        Policy policy = ReadPolicy();
        if (!ShouldEmitNormalAccent(in policy))
            return;

        Vector2 axis = seamAngle.ToRotationVector2();
        Vector2 perp = new(-axis.Y, axis.X);
        float spanHalf = MathF.Max(
            RedBladeLightningTuning.OctoboltRimMinHalfSpanPx,
            halfLen * RedBladeLightningTuning.OctoboltRimSpanFrac
        );
        float bowSign = Main.rand.NextBool() ? 1f : -1f;
        Span<Vector2> pts = stackalloc Vector2[RedBladeLightningTuning.NormalRimPointCount];
        FillBowedChord(
            pts,
            anchorWorld,
            axis,
            perp,
            spanHalf,
            RedBladeLightningTuning.OctoboltRimBowPx * bowSign,
            RedBladeLightningTuning.NormalRimJitterMinPx,
            RedBladeLightningTuning.NormalRimJitterMaxPx
        );

        ChrysosLightningParams lp = BuildLightningParams(
            RedBladeLightningTuning.NormalRimHalfWidth,
            RedBladeLightningTuning.NormalRimOpacity,
            RedBladeLightningTuning.DefaultFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        int duration = Main.rand.Next(
            RedBladeLightningTuning.NormalRimDurationMin,
            RedBladeLightningTuning.NormalRimDurationMax + 1
        );
        ChrysosLightning.SpawnPolyline(
            pts,
            lp,
            BuildPolylineConfig(
                ownerSlot,
                duration,
                RedBladeLightningTuning.NormalRimFadeDelay,
                ChrysosTrailLayer.Foreground
            )
        );
    }

    internal static void SpawnExWaveChordArc(
        int ownerSlot,
        Vector2 center,
        float rotation,
        float scaledHalfWidth
    )
    {
        if (!CanSpawnClientBolt())
            return;

        Policy policy = ReadPolicy();
        if (!ShouldEmitNormalAccent(in policy))
            return;

        Vector2 dir = rotation.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float halfSpan = MathF.Max(
            RedBladeLightningTuning.ExWaveChordMinHalfSpanPx,
            scaledHalfWidth * RedBladeLightningTuning.ExWaveChordEdgeSpanScale
        );
        Vector2 leadCenter = center + dir * RedBladeLightningTuning.ExWaveChordLeadOffsetPx;
        Span<Vector2> pts = stackalloc Vector2[RedBladeLightningTuning.ExWaveChordPointCount];
        FillBowedChord(
            pts,
            leadCenter,
            perp,
            dir,
            halfSpan,
            RedBladeLightningTuning.ExWaveChordBowPx,
            RedBladeLightningTuning.ExWaveChordJitterMinPx,
            RedBladeLightningTuning.ExWaveChordJitterMaxPx
        );

        ChrysosLightningParams lp = BuildLightningParams(
            RedBladeLightningTuning.ExWaveChordHalfWidth,
            RedBladeLightningTuning.ExWaveChordOpacity,
            RedBladeLightningTuning.SubtleFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        ChrysosLightning.SpawnPolyline(
            pts,
            lp,
            BuildPolylineConfig(
                ownerSlot,
                RedBladeLightningTuning.ExWaveChordDuration,
                RedBladeLightningTuning.ExWaveChordFadeDelay,
                ChrysosTrailLayer.Foreground
            )
        );
    }

    internal static void SpawnHitMicroArc(int ownerSlot, Vector2 hitCenter, Vector2 aimDir)
    {
        if (!CanSpawnClientBolt())
            return;

        Policy policy = ReadPolicy();
        Vector2 dir = aimDir
            .SafeNormalize(Vector2.UnitX)
            .RotatedBy(
                Main.rand.NextFloat(
                    -RedBladeLightningTuning.HitFinisherArcAngleJitterRad,
                    RedBladeLightningTuning.HitFinisherArcAngleJitterRad
                )
            );
        float halfLen = RedBladeLightningTuning.HitFinisherArcLengthPx * 0.5f;
        ChrysosLightningParams lp = BuildLightningParams(
            RedBladeLightningTuning.HitFinisherArcHalfWidth,
            RedBladeLightningTuning.HitFinisherArcOpacity,
            RedBladeLightningTuning.PeakFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        ChrysosLightningConfig cfg = BuildArcConfig(
            ownerSlot,
            RedBladeLightningTuning.HitFinisherArcDuration,
            RedBladeLightningTuning.HitFinisherArcFadeDelay,
            RedBladeLightningTuning.HitFinisherArcSubdivisions,
            RedBladeLightningTuning.HitFinisherArcJitterPx,
            ResolveForkCount(RedBladeLightningTuning.HitFinisherArcForkCount, in policy),
            ChrysosTrailLayer.Foreground
        );
        ChrysosLightning.SpawnArc(hitCenter - dir * halfLen, hitCenter + dir * halfLen, lp, cfg);
    }

    internal static void SpawnUltPeakBurst(
        int ownerSlot,
        Vector2 hilt2D,
        Vector2 tip2D,
        ChrysosTrailLayer layer
    )
    {
        if (!CanSpawnClientBolt() || !IsFinite(hilt2D) || !IsFinite(tip2D))
            return;

        Vector2 axis = tip2D - hilt2D;
        float len = axis.Length();
        if (!float.IsFinite(len) || len < RedBladeLightningTuning.MinBoltLengthPx)
            return;

        Policy policy = ReadPolicy();
        Vector2 end2D =
            tip2D + (axis / len) * (len * RedBladeLightningTuning.UltPeakBurstTipOvershootFrac);
        int forks = ResolveForkCount(
            Main.rand.Next(
                RedBladeLightningTuning.UltPeakBurstForkMin,
                RedBladeLightningTuning.UltPeakBurstForkMax + 1
            ),
            in policy
        );
        ChrysosLightningParams lp = BuildLightningParams(
            RedBladeLightningTuning.UltPeakBurstHalfWidth,
            RedBladeLightningTuning.UltPeakBurstOpacity,
            RedBladeLightningTuning.PeakFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        int duration = Main.rand.Next(
            RedBladeLightningTuning.UltPeakBurstDurationMin,
            RedBladeLightningTuning.UltPeakBurstDurationMax + 1
        );
        ChrysosLightningConfig cfg = BuildArcConfig(
            ownerSlot,
            duration,
            RedBladeLightningTuning.UltPeakBurstFadeDelay,
            RedBladeLightningTuning.UltPeakBurstSubdivisions,
            RedBladeLightningTuning.UltPeakBurstJitterPx,
            forks,
            layer
        );
        ChrysosLightning.SpawnArc(hilt2D, end2D, lp, cfg);
    }

    internal static void SpawnCloneMicroArc(int ownerSlot, Vector2 strikeCenter, Vector2 strikeDir)
    {
        if (!CanSpawnClientBolt())
            return;

        Policy policy = ReadPolicy();
        if (!ShouldEmitNormalAccent(in policy))
            return;

        Vector2 dir = strikeDir.SafeNormalize(Vector2.UnitX);
        float halfLen = RedBladeLightningTuning.CloneMicroArcHalfLengthPx;
        ChrysosLightningParams lp = BuildLightningParams(
            RedBladeLightningTuning.CloneMicroArcHalfWidth,
            RedBladeLightningTuning.CloneMicroArcOpacity,
            RedBladeLightningTuning.SubtleFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        ChrysosLightningConfig cfg = BuildArcConfig(
            ownerSlot,
            RedBladeLightningTuning.CloneMicroArcDuration,
            RedBladeLightningTuning.CloneMicroArcFadeDelay,
            RedBladeLightningTuning.CloneMicroArcSubdivisions,
            RedBladeLightningTuning.CloneMicroArcJitterPx,
            forkCount: 0,
            ChrysosTrailLayer.Foreground
        );
        ChrysosLightning.SpawnArc(
            strikeCenter - dir * halfLen,
            strikeCenter + dir * halfLen,
            lp,
            cfg
        );
    }

    private static void SpawnTipDischarge(
        int ownerSlot,
        Vector2 tipWorld,
        Vector2 tangentDir,
        ChrysosTrailLayer layer,
        in Policy policy
    )
    {
        Vector2 dir = tangentDir.SafeNormalize(Vector2.UnitX);
        int forks = ResolveForkCount(
            Main.rand.Next(
                RedBladeLightningTuning.Beat4TipDischargeForkMin,
                RedBladeLightningTuning.Beat4TipDischargeForkMax + 1
            ),
            in policy
        );
        ChrysosLightningParams lp = BuildLightningParams(
            RedBladeLightningTuning.Beat4TipDischargeHalfWidth,
            RedBladeLightningTuning.Beat4TipDischargeOpacity,
            RedBladeLightningTuning.PeakFlash,
            Main.rand.NextFloat(0f, RedBladeLightningTuning.SeedMax),
            in policy
        );
        int duration = Main.rand.Next(
            RedBladeLightningTuning.Beat4TipDischargeDurationMin,
            RedBladeLightningTuning.Beat4TipDischargeDurationMax + 1
        );
        ChrysosLightningConfig cfg = BuildArcConfig(
            ownerSlot,
            duration,
            RedBladeLightningTuning.Beat4TipDischargeFadeDelay,
            RedBladeLightningTuning.Beat4TipDischargeSubdivisions,
            RedBladeLightningTuning.Beat4TipDischargeJitterPx,
            forks,
            layer
        );
        ChrysosLightning.SpawnArc(
            tipWorld,
            tipWorld + dir * RedBladeLightningTuning.Beat4TipDischargeLengthPx,
            lp,
            cfg
        );
    }

    private static ChrysosLightningConfig BuildPolylineConfig(
        int ownerSlot,
        int duration,
        int fadeDelay,
        ChrysosTrailLayer layer
    ) =>
        new()
        {
            Duration = duration,
            FadeDelay = fadeDelay,
            ForkCount = 0,
            Layer = layer,
            OwnerPlayerIndex = ownerSlot,
            UsePixelationPass = false,
        };

    private static ChrysosLightningConfig BuildArcConfig(
        int ownerSlot,
        int duration,
        int fadeDelay,
        int subdivisions,
        float jitterAmplitude,
        int forkCount,
        ChrysosTrailLayer layer
    ) =>
        new()
        {
            Duration = duration,
            FadeDelay = fadeDelay,
            Subdivisions = subdivisions,
            JitterAmplitude = jitterAmplitude,
            ForkCount = forkCount,
            Layer = layer,
            OwnerPlayerIndex = ownerSlot,
            UsePixelationPass = false,
        };

    private static void FillBowedChord(
        Span<Vector2> pts,
        Vector2 origin,
        Vector2 spanAxis,
        Vector2 bowAxis,
        float halfSpan,
        float bowPx,
        float minJitterPx,
        float maxJitterPx
    )
    {
        for (int i = 0; i < pts.Length; i++)
        {
            float s = (i / (float)(pts.Length - 1)) * 2f - 1f;
            float bow = (1f - s * s) * bowPx;
            float jitter = 0f;
            if (i > 0 && i < pts.Length - 1)
            {
                float side = (i & 1) == 1 ? 1f : -1f;
                jitter = side * Main.rand.NextFloat(minJitterPx, maxJitterPx);
            }

            pts[i] = origin + spanAxis * (s * halfSpan) + bowAxis * (bow + jitter);
        }
    }

    private static bool CanSpawnClientBolt() => !Main.dedServ && !Main.gamePaused;

    private static void FillRandomUnit(Span<float> dest)
    {
        for (int i = 0; i < dest.Length; i++)
            dest[i] = Main.rand.NextFloat();
    }
}
