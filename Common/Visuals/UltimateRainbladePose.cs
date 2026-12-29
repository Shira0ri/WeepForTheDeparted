using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using static WeepForTheDeparted.Common.Visuals.UltimateRainbladeStageSpecs;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateRainbladePose
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct RainbladeInput
    {
        public int OwnerSlot { get; init; }
        public Vector2 SafeFrameOrigin { get; init; }
        public int LockedFacingDir { get; init; }
        public float PreemptiveForwardOffset { get; init; }
        public int SwingTimer { get; init; }
        public int PrePhaseEndTick { get; init; }
        public int CoilEndTick { get; init; }
        public int BlurEndTick { get; init; }
        public int SwingDuration { get; init; }
    }

    private readonly ref struct EvalContext
    {
        public readonly UltimateChoreoState State;
        public readonly Ult3DScene Scene;
        public readonly UltCoord3D PrevPos;
        public readonly ref readonly RainbladeStageSpec Spec;
        public readonly ref readonly RainbladeInput Input;

        public EvalContext(
            UltimateChoreoState state,
            Ult3DScene scene,
            UltCoord3D prevPos,
            in RainbladeStageSpec spec,
            in RainbladeInput input
        )
        {
            State = state;
            Scene = scene;
            PrevPos = prevPos;
            Spec = ref spec;
            Input = ref input;
        }
    }

    internal static void Evaluate(
        int stageIndex,
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        in RainbladeInput input
    )
    {
        var ctx = new EvalContext(state, scene, prevPos, in Get(stageIndex), in input);

        if (ctx.Spec.Preemptive != PreemptiveMode.None && input.SwingTimer <= input.PrePhaseEndTick)
            EvaluatePreemptive(in ctx);
        else if (input.SwingTimer < input.CoilEndTick)
            EvaluateCoil(in ctx);
        else if (input.SwingTimer <= input.BlurEndTick)
            EvaluateDash(in ctx);
        else
            EvaluateZanshin(in ctx);

        state.PlayerVel3D = state.PlayerPos3D - prevPos;
    }

    internal static void EvaluateCoil(
        int stageIndex,
        UltimateChoreoState state,
        Ult3DScene scene,
        in RainbladeInput input
    )
    {
        var ctx = new EvalContext(state, scene, default, in Get(stageIndex), in input);
        EvaluateCoil(in ctx);
    }

    internal static void EvaluateDash(
        int stageIndex,
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        in RainbladeInput input
    )
    {
        var ctx = new EvalContext(state, scene, prevPos, in Get(stageIndex), in input);
        EvaluateDash(in ctx);
    }

    private static void EvaluateCoil(in EvalContext ctx)
    {
        UltimateChoreoState state = ctx.State;
        int dir = ctx.Input.LockedFacingDir;
        UltCoord3D coilPos = ResolveCoilPos(in ctx);
        CoilSpec coil = ctx.Spec.Coil;

        if (coil.HasRipple && !state.CoilRippleSpawned)
        {
            state.CoilRippleSpawned = true;
            SpawnRipple(ctx.Scene, coilPos, ctx.Input.SafeFrameOrigin, dir, coil.Ripple);
        }

        int coilStartTick =
            ctx.Spec.Preemptive != PreemptiveMode.None ? ctx.Input.PrePhaseEndTick : 0;
        float c =
            (ctx.Input.SwingTimer - coilStartTick)
            / (float)Math.Max(1, ctx.Input.CoilEndTick - coilStartTick);
        float t = coil.EaseOut ? Ult3DProjection.EaseOutCubic(c) : c;
        UltCoord3D startPos = coil.FromStageStartPos
            ? state.StageStartPos3D
            : ResolvePreEndPos(in ctx);

        state.PlayerPos3D = UltCoord3D.Lerp(startPos, coilPos, t);
        state.VisualDrawDirection = coil.DrawDirSign * dir;
        state.PlayerLeanShear = coil.LeanFromStageStart
            ? MathHelper.Lerp(state.StageStartLean, coil.LeanEnd * dir, t)
            : MathHelper.Lerp(coil.LeanStart, coil.LeanEnd, t) * dir;
        state.PlayerBodyTilt = MathHelper.Lerp(coil.TiltStart, coil.TiltEnd, t) * dir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(coil.SquashStart, coil.SquashEnd, t);
        state.PlayerStretchAmount = 0f;
        state.BladeGlowIntensity = coil.GlowBase + coil.GlowSpan * t;

        ApplyBlade(state, dir, coil.Blade, t);
    }

    private static void EvaluateDash(in EvalContext ctx)
    {
        UltimateChoreoState state = ctx.State;
        int dir = ctx.Input.LockedFacingDir;
        UltCoord3D coilPos = ResolveCoilPos(in ctx);
        UltCoord3D apexPos = ResolveCoord(dir, ctx.Spec.ApexPos, screenSpace: true);
        DashSpec dash = ctx.Spec.Dash;

        float u =
            (ctx.Input.SwingTimer - ctx.Input.CoilEndTick)
            / (float)Math.Max(1, ctx.Input.BlurEndTick - ctx.Input.CoilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        state.PlayerPos3D = UltCoord3D.Lerp(coilPos, apexPos, dashEase);
        state.VisualDrawDirection = dash.DrawDirSign * dir;
        state.PlayerLeanShear = MathHelper.Lerp(dash.LeanStart, dash.LeanEnd, dashEase) * dir;
        float tiltFactor = dash.TiltUseSin ? MathF.Sin(dashEase * MathHelper.PiOver2) : dashEase;
        state.PlayerBodyTilt = dash.TiltPeak * tiltFactor * dir;
        state.PlayerWidthScale = dash.WidthScale;
        state.PlayerSquashY = MathHelper.Lerp(dash.SquashStart, dash.SquashEnd, dashEase);

        float stretch =
            dash.StretchPeak * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi);
        EmitDashMotion(in ctx, stretch, dash.EchoCount, true, dash.EchoAlpha, dash.SprayCount);
        SpawnRibbon(in ctx, coilPos, apexPos);

        float whipT = MathHelper.Clamp(u * dash.WhipScale - dash.WhipOffset, 0f, 1f);
        ApplyBlade(state, dir, dash.Blade, Ult3DProjection.EaseOutCubic(whipT));
        state.BladeGlowIntensity = dash.Glow;
    }

    private static void EvaluateZanshin(in EvalContext ctx)
    {
        UltimateChoreoState state = ctx.State;
        int dir = ctx.Input.LockedFacingDir;
        UltCoord3D coilPos = ResolveCoilPos(in ctx);
        UltCoord3D apexPos = ResolveCoord(dir, ctx.Spec.ApexPos, screenSpace: true);
        UltCoord3D zanshinEndPos = ResolveCoord(dir, ctx.Spec.ZanshinEndPos, screenSpace: true);
        ZanshinSpec zanshin = ctx.Spec.Zanshin;

        SpawnRibbon(in ctx, coilPos, apexPos);

        float z =
            (ctx.Input.SwingTimer - ctx.Input.BlurEndTick)
            / (float)Math.Max(1, ctx.Input.SwingDuration - ctx.Input.BlurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        state.PlayerPos3D = UltCoord3D.Lerp(apexPos, zanshinEndPos, settle);
        state.VisualDrawDirection = zanshin.DrawDirSign * dir;
        state.PlayerLeanShear = MathHelper.Lerp(zanshin.LeanStart, zanshin.LeanEnd, settle) * dir;
        state.PlayerBodyTilt = MathHelper.Lerp(zanshin.TiltStart, zanshin.TiltEnd, settle) * dir;
        state.PlayerWidthScale = zanshin.WidthScale;
        state.PlayerSquashY = MathHelper.Lerp(zanshin.SquashStart, zanshin.SquashEnd, settle);
        state.PlayerStretchAmount = 0f;

        ApplyBlade(state, dir, zanshin.Blade, settle);
        state.BladeGlowIntensity = MathHelper.Lerp(zanshin.GlowStart, zanshin.GlowEnd, settle);
    }

    private static void EvaluatePreemptive(in EvalContext ctx)
    {
        if (!ctx.State.PreRippleSpawned)
        {
            ctx.State.PreRippleSpawned = true;
            SpawnRipple(
                ctx.Scene,
                ctx.State.StageStartPos3D,
                ctx.Input.SafeFrameOrigin,
                ctx.Input.LockedFacingDir,
                ctx.Spec.PreRipple
            );
        }

        if (ctx.Spec.Preemptive == PreemptiveMode.ThreePartDash)
            EvaluateThreePartPreemptive(in ctx);
        else
            EvaluateDropPreemptive(in ctx);
    }

    private static void EvaluateThreePartPreemptive(in EvalContext ctx)
    {
        UltimateChoreoState state = ctx.State;
        int dir = ctx.Input.LockedFacingDir;
        UltCoord3D preEndPos = ResolvePreEndPos(in ctx);
        float p = ctx.Input.SwingTimer / (float)Math.Max(1, ctx.Input.PrePhaseEndTick);
        int preDashStart = Math.Max(1, ctx.Input.PrePhaseEndTick / 4);
        int preDashEnd = Math.Max(
            preDashStart + 1,
            (int)MathF.Round(ctx.Input.PrePhaseEndTick * 0.62f)
        );

        if (ctx.Input.SwingTimer < preDashStart)
        {
            state.PlayerPos3D = UltCoord3D.Lerp(
                state.StageStartPos3D,
                state.StageStartPos3D + new UltCoord3D(-8f, -5f, 18f),
                ctx.Input.SwingTimer / (float)Math.Max(1, preDashStart)
            );
            state.VisualDrawDirection = dir;
            state.PlayerLeanShear = -0.14f * dir;
            state.PlayerSquashY = 0.88f;
            state.PlayerStretchAmount = 0f;
            state.SetBladeFromDirection(
                state.PlayerPos3D + new UltCoord3D(6f, -2f, 8f),
                new UltCoord3D(0.55f, 0.22f, 0.80f),
                UltimateChoreoState.BaseBladeLength3D,
                new UltCoord3D(0f, 1f, 0f)
            );
        }
        else if (ctx.Input.SwingTimer <= preDashEnd)
        {
            EvaluateThreePartPreDash(in ctx, preEndPos, preDashStart, preDashEnd);
        }
        else
        {
            state.PlayerPos3D = preEndPos;
            state.VisualDrawDirection = dir;
            state.PlayerLeanShear = 0.26f * dir;
            state.PlayerSquashY = 0.88f;
            state.PlayerStretchAmount = 0f;
            state.SetBladeFromDirection(
                state.PlayerPos3D + new UltCoord3D(6f, -4f, -6f),
                new UltCoord3D(-0.35f, -0.12f, -0.92f),
                UltimateChoreoState.BaseBladeLength3D,
                new UltCoord3D(0f, 1f, 0f)
            );
        }

        state.BladeGlowIntensity = 0.42f;
        state.PlayerWidthScale = 1f;
        state.PlayerBodyTilt = 0.06f * dir * p;
    }

    private static void EvaluateThreePartPreDash(
        in EvalContext ctx,
        UltCoord3D preEndPos,
        int preDashStart,
        int preDashEnd
    )
    {
        UltimateChoreoState state = ctx.State;
        int dir = ctx.Input.LockedFacingDir;
        float u =
            (ctx.Input.SwingTimer - preDashStart) / (float)Math.Max(1, preDashEnd - preDashStart);
        state.PlayerPos3D = UltCoord3D.Lerp(
            state.StageStartPos3D,
            preEndPos,
            Ult3DProjection.EaseOutCubic(u)
        );
        state.VisualDrawDirection = dir;
        state.PlayerLeanShear = 0.36f * dir;
        state.PlayerSquashY = 0.90f;
        EmitDashMotion(in ctx, 1.12f * MathF.Sin(u * MathHelper.Pi), 2, false, 0.44f, 2);
        SpawnPreemptiveRibbon(in ctx, Math.Max(2, preDashEnd - preDashStart + 1));

        float whipT = MathHelper.Clamp(u * 1.15f - 0.10f, 0f, 1f);
        UltCoord3D sweepDir = UltCoord3D
            .Lerp(
                new UltCoord3D(0.50f, 0.14f, 0.85f),
                new UltCoord3D(-0.35f, -0.10f, -0.93f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(new UltCoord3D(0.75f, 0f, -0.65f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + new UltCoord3D(8f, -2f, -4f),
            sweepDir,
            UltimateChoreoState.BaseBladeLength3D * 1.02f,
            new UltCoord3D(0f, 1f, 0f)
        );
    }

    private static void EvaluateDropPreemptive(in EvalContext ctx)
    {
        UltimateChoreoState state = ctx.State;
        int dir = ctx.Input.LockedFacingDir;
        UltCoord3D preLowPos = ResolvePreEndPos(in ctx);
        float p = ctx.Input.SwingTimer / (float)Math.Max(1, ctx.Input.PrePhaseEndTick);
        float dropEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(p * 1.45f, 0f, 1f));

        state.PlayerPos3D = UltCoord3D.Lerp(state.StageStartPos3D, preLowPos, dropEase);
        state.VisualDrawDirection = dir;
        state.PlayerLeanShear = MathHelper.Lerp(state.StageStartLean, 0.36f * dir, dropEase);
        state.PlayerBodyTilt = 0.06f * dir * dropEase;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.92f, 0.80f, dropEase);

        if (p < 0.72f)
        {
            float stretch = 0.92f * MathF.Sin(MathHelper.Clamp(p / 0.72f, 0f, 1f) * MathHelper.Pi);
            int echoes = ctx.Input.SwingTimer % 2 == 1 ? 1 : 0;
            EmitDashMotion(in ctx, stretch, echoes, false, 0.42f, 2);
        }
        else
        {
            state.PlayerStretchAmount = 0f;
        }

        SpawnPreemptiveRibbon(in ctx, Math.Max(2, ctx.Input.PrePhaseEndTick / 2));

        float whipT = MathHelper.Clamp(p * 1.35f, 0f, 1f);
        UltCoord3D lowDir = UltCoord3D
            .Lerp(
                new UltCoord3D(0.55f, 0.34f, -0.15f),
                new UltCoord3D(0.84f, -0.38f, 0.38f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(new UltCoord3D(0.84f, -0.38f, 0.38f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + new UltCoord3D(6f, -6f, 10f),
            lowDir,
            UltimateChoreoState.BaseBladeLength3D * 1.02f,
            new UltCoord3D(0f, 0.9f, 0.4f)
        );
        state.BladeGlowIntensity = 0.48f;
    }

    private static void EmitDashMotion(
        in EvalContext ctx,
        float stretch,
        int echoCount,
        bool starkLead,
        float echoAlpha,
        int sprayCount
    )
    {
        UltimateChoreoState state = ctx.State;
        UltCoord3D pos = state.PlayerPos3D;
        Vector2 origin = ctx.Input.SafeFrameOrigin;
        int dir = ctx.Input.LockedFacingDir;
        state.ApplyDashStretch(ctx.PrevPos, pos, origin, dir, stretch);
        if (echoCount > 0)
            state.EmitDashEchoes(ctx.Scene, ctx.PrevPos, pos, echoCount, starkLead, echoAlpha);
        state.EmitWaterSprayAlongPath(
            ctx.Input.OwnerSlot,
            ctx.PrevPos,
            pos,
            origin,
            dir,
            sprayCount
        );
    }

    private static void SpawnRibbon(in EvalContext ctx, UltCoord3D coilPos, UltCoord3D apexPos)
    {
        if (Main.dedServ || ctx.State.RealRibbonSpawned)
            return;

        ctx.State.RealRibbonSpawned = true;
        int dir = ctx.Input.LockedFacingDir;
        RibbonSpec r = ctx.Spec.Dash.Ribbon;
        AddRibbon(
            ctx.Scene,
            r,
            ResolveCoord(dir, r.Center, screenSpace: true),
            ResolveCoord(dir, r.AxisU, screenSpace: true),
            ResolveCoord(dir, r.AxisV, screenSpace: true),
            r.MaxAge,
            Math.Max(2, ctx.Input.BlurEndTick - ctx.Input.CoilEndTick),
            isPreemptive: false
        );

        UltCoord3D rippleOrigin = ctx.Spec.Dash.RibbonRippleAtCoil ? coilPos : apexPos;
        SpawnRipple(
            ctx.Scene,
            rippleOrigin,
            ctx.Input.SafeFrameOrigin,
            dir,
            ctx.Spec.Dash.RibbonRipple
        );
    }

    private static void SpawnPreemptiveRibbon(in EvalContext ctx, int sweepFrames)
    {
        if (Main.dedServ || ctx.State.PreRibbonSpawned)
            return;

        ctx.State.PreRibbonSpawned = true;
        RibbonSpec r = ctx.Spec.PreRibbon;
        AddRibbon(
            ctx.Scene,
            r,
            new UltCoord3D(
                ctx.Input.PreemptiveForwardOffset * ctx.Spec.PreRibbonCenterFwdScale,
                r.Center.U,
                r.Center.Z
            ),
            r.AxisU,
            r.AxisV,
            Math.Max(10, ctx.Input.PrePhaseEndTick + 4),
            sweepFrames,
            isPreemptive: true
        );
    }

    private static void AddRibbon(
        Ult3DScene scene,
        in RibbonSpec r,
        UltCoord3D center,
        UltCoord3D axisU,
        UltCoord3D axisV,
        int maxAge,
        int sweepFrames,
        bool isPreemptive
    ) =>
        scene.ActiveRibbons.Add(
            new UltSlashRibbon3D
            {
                Center3D = center,
                AxisU3D = axisU,
                AxisV3D = axisV,
                StartAngle = MathHelper.ToRadians(r.StartDeg),
                EndAngle = MathHelper.ToRadians(r.EndDeg),
                RadiusStart = r.RadiusStart,
                RadiusEnd = r.RadiusEnd,
                WidthStart = r.WidthStart,
                WidthEnd = r.WidthEnd,
                ZBiasEnd = r.ZBiasEnd,
                Thick = r.Thick,
                Seed = r.Seed,
                Age = 0,
                MaxAge = maxAge,
                SweepFrames = sweepFrames,
                Opacity = r.Opacity,
                RazorWiden = r.RazorWiden,
                IsPreemptive = isPreemptive,
                IsResurge = false,
                DepthDimBias = r.DepthDimBias,
            }
        );

    private static void ApplyBlade(
        UltimateChoreoState state,
        int dir,
        in BladeSpec blade,
        float blendT
    )
    {
        UltCoord3D startDir = ResolveCoord(dir, blade.DirStart, blade.ScreenSpace);
        UltCoord3D bladeDir = blade.NormalizeDir
            ? UltCoord3D
                .Lerp(startDir, ResolveCoord(dir, blade.DirEnd, blade.ScreenSpace), blendT)
                .SafeNormalize(ResolveCoord(dir, blade.DirFallback, blade.ScreenSpace))
            : startDir;

        state.SetBladeFromDirection(
            state.PlayerPos3D + ResolveCoord(dir, blade.HandOffset, blade.ScreenSpace),
            bladeDir,
            UltimateChoreoState.BaseBladeLength3D * blade.LengthMult,
            ResolveCoord(dir, blade.Normal, blade.ScreenSpace)
        );
    }

    private static void SpawnRipple(
        Ult3DScene scene,
        UltCoord3D origin,
        Vector2 safeFrameOrigin,
        int dir,
        in RippleSpec ripple
    ) =>
        UltimateChoreoState.SpawnWaterRipple(
            scene,
            new UltCoord3D(origin.F, UltimateChoreoState.WaterPlaneU, origin.Z),
            safeFrameOrigin,
            dir,
            ripple.Radius,
            ripple.Duration,
            ripple.Alpha,
            ripple.DoubleRing
        );

    private static UltCoord3D ResolvePreEndPos(in EvalContext ctx) =>
        new(ctx.Input.PreemptiveForwardOffset, ctx.Spec.PreEndU, ctx.Spec.PreEndZ);

    private static UltCoord3D ResolveCoilPos(in EvalContext ctx) =>
        ctx.Spec.CoilUsesPreFwd
            ? new UltCoord3D(
                ctx.Input.PreemptiveForwardOffset * ctx.Spec.CoilPreFwdScale,
                ctx.Spec.CoilPos.U,
                ctx.Spec.CoilPos.Z
            )
            : ResolveCoord(ctx.Input.LockedFacingDir, ctx.Spec.CoilPos, screenSpace: true);

    private static UltCoord3D ResolveCoord(int dir, UltCoord3D v, bool screenSpace) =>
        screenSpace ? UltimateChoreoState.Screen3D(dir, v.F, v.U, v.Z) : v;
}
