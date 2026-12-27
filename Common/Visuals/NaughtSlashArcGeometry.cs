using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static partial class NaughtSlashArcGeometry
{
    private const float CameraFocalZ = 900f;
    private const float NearClipZ = 220f;
    private const float OuterRimFrac = 0.90f;

    [StructLayout(LayoutKind.Auto)]
    internal struct FrameState
    {
        public float RadiusScale;
        public float TiltOffset;
        public float WidthScale;
        public float TailRetract;
        public float FlashAmount;
        public float FlowOffset;
    }

    public static float Sweep(in NaughtSlashArcDef def, float localTick) =>
        ChrysosSlashKinematics.EvaluateSweep(
            localTick,
            def.SweepFrames,
            def.GatherFrames,
            def.CreepAmt,
            def.BurstTaut
        );

    internal static float EvaluateDissolve(in NaughtSlashArcDef def, float localTick) =>
        ChrysosEasing.SmoothStep((localTick - def.ErodeStart) / MathF.Max(def.ErodeFrames, 1f));

    internal static float EvaluateCooling(in NaughtSlashArcDef def, float localTick) =>
        ChrysosEasing.Clamp01(
            (localTick - def.ColorShiftDelay) / MathF.Max(def.ColorShiftFrames, 1f)
        );

    internal static float EvaluateAlpha(in NaughtSlashArcDef def, float localTick) =>
        def.Opacity * (1f - ChrysosEasing.Clamp01((localTick - (def.Life - 6f)) / 6f));

    internal static float EvaluateFrontCrest(in NaughtSlashArcDef def, float localTick) =>
        def.FrontGlow
        * ChrysosSlashKinematics.EvaluateFrontGlowMultiplier(
            localTick,
            def.SweepFrames,
            def.GatherFrames,
            def.BurstTaut
        );

    internal static FrameState EvaluateFrameState(in NaughtSlashArcDef def, float localTick)
    {
        float lifeProgress = ChrysosEasing.Clamp01(localTick / MathF.Max(def.Life, 1f));
        float lateThinning = ChrysosSlashKinematics.EvaluateLateThinning(lifeProgress, 0.40f);

        float radiusScale;
        float tiltOffset;
        float widthScale;

        if (def.BurstTaut > 0f)
        {
            EvaluateTautPhase(in def, localTick, lateThinning, out radiusScale, out widthScale);
            tiltOffset = 0f;
        }
        else
        {
            EvaluateOvershootPhase(
                in def,
                localTick,
                lifeProgress,
                lateThinning,
                out radiusScale,
                out tiltOffset,
                out widthScale
            );
        }

        float sinceSweep = localTick - def.SweepFrames;
        float flash;
        if (sinceSweep < 0f)
            flash = 0f;
        else if (sinceSweep <= 1f)
            flash = 1f;
        else
            flash = MathF.Pow(0.52f, sinceSweep - 1f);
        if (flash < 0.02f)
            flash = 0f;

        return new FrameState
        {
            RadiusScale = radiusScale,
            TiltOffset = tiltOffset,
            WidthScale = widthScale,
            TailRetract =
                def.TailErode
                * ChrysosEasing.SmoothStep(sinceSweep / MathF.Max(def.Life * 0.72f, 1f)),
            FlashAmount = flash * def.FlashPower,
            FlowOffset = 0.60f * ChrysosEasing.CubicOut(localTick / 15f),
        };
    }

    private static void EvaluateTautPhase(
        in NaughtSlashArcDef def,
        float localTick,
        float lateThinning,
        out float radiusScale,
        out float widthScale
    )
    {
        ChrysosSlashKinematics.EvaluateTautRadiusWidth(
            localTick,
            def.SweepFrames,
            def.GatherFrames,
            0.64f,
            0.82f,
            def.LandPop,
            out radiusScale,
            out widthScale
        );
        widthScale *= lateThinning;
    }

    private static void EvaluateOvershootPhase(
        in NaughtSlashArcDef def,
        float localTick,
        float lifeProgress,
        float lateThinning,
        out float radiusScale,
        out float tiltOffset,
        out float widthScale
    )
    {
        ChrysosSlashKinematics.EvaluateOvershootRadiusWidth(
            localTick,
            def.SweepFrames,
            def.GatherFrames,
            0.64f,
            0.82f,
            0f,
            out float baseRadius,
            out _
        );
        float burstSpan = MathF.Max(def.SweepFrames - def.GatherFrames + 2f, 1f);
        radiusScale = baseRadius + 0.02f * ChrysosEasing.SmoothStep(lifeProgress / 0.35f);
        tiltOffset = def.Flip * 0.04f * ChrysosEasing.CubicOut((localTick - def.SweepFrames) / 3f);
        float expandT = ChrysosEasing.CubicOut((localTick - def.GatherFrames) / burstSpan);
        widthScale = MathHelper.Lerp(0.68f, 1.12f, expandT) * lateThinning;
    }

    public static float DepthAmp(in NaughtSlashArcDef def) =>
        def.DepthSign == 0f
            ? 0f
            : MathF.Sqrt(MathF.Abs(def.HalfX * def.HalfX - def.HalfY * def.HalfY));

    /// <summary>
    /// Parametric Z depth independent of Flip so far/near passes match across left/right facing.
    /// </summary>
    public static float DepthAt(in NaughtSlashArcDef def, float u)
    {
        float amp = DepthAmp(in def);
        if (amp <= 0f)
            return 0f;

        float angle = (u - 0.5f) * def.Span;
        float wave = def.HalfX >= def.HalfY ? MathF.Sin(angle) : MathF.Cos(angle);
        return wave * OuterRimFrac * amp * def.DepthSign;
    }

    public static float PerspectiveK(float z) =>
        CameraFocalZ / MathF.Max(CameraFocalZ - z, NearClipZ);

    private static float BandThicknessFraction(float u, float baseThick)
    {
        float clampedU = Math.Clamp(u, 0f, 1f);
        float env = MathF.Sin(MathF.Pow(clampedU, 1.80f) * MathF.PI);
        return baseThick * MathF.Pow(MathF.Max(env, 1e-4f), 0.72f);
    }

    public static Vector2 StaticPointAt(in NaughtSlashArcDef def, Vector2 center, float u)
    {
        float wFrac = BandThicknessFraction(u, def.Thick);
        float midRadius = OuterRimFrac - wFrac * 0.5f;
        return ChrysosSlashKinematics.SampleArcPoint(
            center,
            new Vector2(def.HalfX, def.HalfY),
            def.Rot,
            0f,
            1f,
            def.Span,
            def.Flip,
            u,
            midRadius
        );
    }

    public static NaughtSlashBandSample SampleBand(
        in NaughtSlashArcDef def,
        Vector2 center,
        float u,
        float localTick
    )
    {
        FrameState pose = EvaluateFrameState(in def, localTick);
        Vector2 ax = (def.Rot + pose.TiltOffset).ToRotationVector2();
        Vector2 ay = new(-ax.Y, ax.X);
        float hx = def.HalfX * pose.RadiusScale;
        float hy = def.HalfY * pose.RadiusScale;

        float wFrac = BandThicknessFraction(u, def.Thick * pose.WidthScale);
        float midRadius = OuterRimFrac - wFrac * 0.5f;
        float phi = def.Flip * (u - 0.5f) * def.Span;
        float c = MathF.Cos(phi);
        float s = MathF.Sin(phi);

        Vector2 pt = center + ax * (c * midRadius * hx) + ay * (s * midRadius * hy);
        float localRadius = MathF.Sqrt(hx * hx * c * c + hy * hy * s * s);
        return new NaughtSlashBandSample(pt, wFrac * localRadius);
    }

    public static Vector2 OuterPointAt(
        in NaughtSlashArcDef def,
        Vector2 center,
        float u,
        float localTick
    )
    {
        FrameState pose = EvaluateFrameState(in def, localTick);
        return ChrysosSlashKinematics.SampleArcPoint(
            center,
            new Vector2(def.HalfX * pose.RadiusScale, def.HalfY * pose.RadiusScale),
            def.Rot + pose.TiltOffset,
            0f,
            1f,
            def.Span,
            def.Flip,
            u,
            OuterRimFrac
        );
    }

    public static bool IntersectsArc(
        in NaughtSlashArcDef def,
        Vector2 center,
        Vector2 pivot,
        float localTick,
        Rectangle greedyBox,
        float minSweep = 0.03f
    )
    {
        float sweep = Sweep(in def, localTick);
        if (sweep <= minSweep)
            return false;

        float maxU = Math.Clamp(sweep, 0.04f, 0.98f);
        const int samples = 14;
        Vector2 prevCenter = Vector2.Zero;
        float cp = 0f;

        for (int k = 0; k < samples; k++)
        {
            float u = MathHelper.Lerp(0.04f, maxU, k / (float)(samples - 1));
            NaughtSlashBandSample band = SampleBand(in def, center, u, localTick);

            if (
                k > 0
                && Collision.CheckAABBvLineCollision(
                    greedyBox.TopLeft(),
                    greedyBox.Size(),
                    prevCenter,
                    band.Center,
                    MathF.Max(32f, band.Width),
                    ref cp
                )
            )
                return true;

            if (
                k % 2 == 0
                && Collision.CheckAABBvLineCollision(
                    greedyBox.TopLeft(),
                    greedyBox.Size(),
                    pivot,
                    band.Center,
                    34f,
                    ref cp
                )
            )
                return true;

            prevCenter = band.Center;
        }

        return false;
    }
}
