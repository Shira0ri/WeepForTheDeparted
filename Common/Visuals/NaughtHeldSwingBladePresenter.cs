using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed class NaughtHeldSwingBladePresenter
{
    private const float BladeArcMinU = 0.06f;
    private const float BladeArcMaxU = 0.94f;

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct SlashPoseInput
    {
        public readonly NaughtSlashArcDef Def;
        public readonly float BirthAge;
        public readonly int Beat;
        public readonly bool DomainRed;
        public readonly float Aim;
        public readonly int Facing;
        public readonly float ReachPx;
        public readonly float GatherFromRot;
        public readonly float GatherFromDepth;
        public readonly bool HasGatherFrom;

        public SlashPoseInput(
            in NaughtSlashArcDef def,
            float birthAge,
            int beat,
            bool domainRed,
            float aim,
            int facing,
            float reachPx,
            float gatherFromRot,
            float gatherFromDepth,
            bool hasGatherFrom
        )
        {
            Def = def;
            BirthAge = birthAge;
            Beat = beat;
            DomainRed = domainRed;
            Aim = aim;
            Facing = facing;
            ReachPx = reachPx;
            GatherFromRot = gatherFromRot;
            GatherFromDepth = gatherFromDepth;
            HasGatherFrom = hasGatherFrom;
        }
    }

    private readonly NaughtHeldSwingBladeDrawer drawer = new();

    private float bladeRotation;
    private float bladeDepth;
    private float bladeOpacity;
    private int bladeFacing = 1;
    private bool bladeFlipVertically;
    private bool bladePoseInitialized;
    private bool bladeInBurst;
    private bool bladeDomainRed;
    private bool bladeLanding;
    private float bladeSpeedFade;
    private float bladeScale = 1f;
    private float bladeDepthAmpPx = 150f;
    private Player.CompositeArmStretchAmount bladeArmStretch = Player
        .CompositeArmStretchAmount
        .Full;
    private Vector2 bladeHandWorld;

    private float impactRecoil;
    private float impactRecoilSign = 1f;
    private float bladeScalePulse;

    internal float Rotation => bladeRotation;
    internal float Depth => bladeDepth;
    internal bool HasGatherSource => bladePoseInitialized && bladeOpacity > 0.05f;
    internal bool NeedsFarBladeDraw => drawer.NeedsFarBladeDraw(bladeOpacity, bladeDepth);

    internal static void LoadTextures() => NaughtHeldSwingBladeDrawer.LoadTextures();

    internal static void UnloadTextures() => NaughtHeldSwingBladeDrawer.UnloadTextures();

    internal bool TryGetArmPose(
        out float frontRotation,
        out Player.CompositeArmStretchAmount frontStretch,
        out float backRotation,
        out Player.CompositeArmStretchAmount backStretch
    )
    {
        frontRotation = bladeRotation - MathHelper.PiOver2;
        frontStretch = bladeArmStretch;
        backStretch =
            bladeArmStretch == Player.CompositeArmStretchAmount.Full
                ? Player.CompositeArmStretchAmount.ThreeQuarters
                : Player.CompositeArmStretchAmount.Quarter;
        backRotation = frontRotation + 0.16f * bladeFacing;
        return bladePoseInitialized && bladeOpacity > 0.02f;
    }

    internal void NotifyHitRecoil(Player owner, in NaughtSlashArcDef def, float aim, int facing)
    {
        impactRecoil = 1f;
        impactRecoilSign = ResolveSweepDirection(owner, in def, aim, facing);
        bladeScalePulse = 0.045f;
    }

    internal void UpdateBladePose(
        Player owner,
        int ownerSlot,
        Vector2 fallbackPos,
        bool hasActive,
        in SlashPoseInput active,
        float comboAge,
        float speedMult
    )
    {
        drawer.AgeSmearRing();
        bladeInBurst = false;
        bladeLanding = false;
        bladeSpeedFade *= 0.55f;

        if (!hasActive)
        {
            bladeOpacity = 0f;
            bladePoseInitialized = false;
            return;
        }

        bladeDomainRed = active.DomainRed;
        float localTick = MathF.Max(0f, comboAge - active.BirthAge);
        bladeFacing = active.Facing;
        bladeOpacity = 1f;

        float depthAmp = NaughtSlashArcGeometry.DepthAmp(in active.Def);
        bladeDepthAmpPx = depthAmp > 0f ? depthAmp * 0.9f : 150f;

        float sweepDir = ResolveSweepDirection(owner, in active.Def, active.Aim, active.Facing);
        bladeFlipVertically = sweepDir < 0f;

        Texture2D? bladeTex = NaughtHeldSwingBladeDrawer.FetchBladeTexture(
            ownerSlot,
            owner.MountedCenter,
            fallbackPos
        );
        float spriteLen =
            bladeTex != null ? NaughtHeldSwingBladeDrawer.MeasureSpriteBladeSpan(bladeTex) : 176f;
        bladeScale = active.ReachPx / spriteLen;

        ComputeTargetBladePose(
            owner,
            in active,
            localTick,
            comboAge,
            speedMult,
            depthAmp,
            sweepDir,
            out float targetRot,
            out float targetDepth,
            out bladeArmStretch
        );

        ApplyBladePose(targetRot, targetDepth);
    }

    internal void UpdatePlayerPose(Player owner, Projectile projectile)
    {
        owner.heldProj = projectile.whoAmI;
        owner.direction = bladeFacing;
        owner.itemTime = owner.itemAnimation = 2;
        owner.itemRotation = (bladeRotation.ToRotationVector2() * owner.direction).ToRotation();

        float armAngle = bladeRotation - MathHelper.PiOver2;
        bladeHandWorld = owner.GetFrontHandPosition(bladeArmStretch, armAngle);
        projectile.Center = owner.MountedCenter;
        projectile.timeLeft = 10;
    }

    internal void DrawBladeLayer(
        SpriteBatch sb,
        Player owner,
        int ownerSlot,
        Vector2 fallbackPos,
        bool nearSide,
        bool isFinisher
    )
    {
        float drawScale = bladeScale * DepthScaleFactor(bladeDepth) * (1f + bladeScalePulse);
        var state = new NaughtHeldSwingBladeDrawer.BladeDrawState(
            bladeHandWorld,
            bladeRotation,
            bladeDepth,
            bladeOpacity,
            drawScale,
            bladeSpeedFade,
            bladeFacing,
            bladeFlipVertically,
            bladeInBurst,
            bladeDomainRed,
            bladeLanding
        );
        drawer.DrawBladeLayer(sb, owner, ownerSlot, fallbackPos, nearSide, isFinisher, in state);
    }

    private static Vector2 HandPivot(Player owner, int facing) =>
        owner.MountedCenter + new Vector2(facing * 3f, -4f * owner.gravDir);

    private static float SolveBladeAngle(
        Player owner,
        in NaughtSlashArcDef def,
        float aim,
        int facing,
        float u
    )
    {
        Vector2 arcOrigin = owner.MountedCenter + aim.ToRotationVector2() * def.OffsetAlongAim;
        Vector2 bladePt = NaughtSlashArcGeometry.StaticPointAt(
            in def,
            arcOrigin,
            MathHelper.Clamp(u, BladeArcMinU, BladeArcMaxU)
        );
        Vector2 dir = bladePt - HandPivot(owner, facing);
        return dir.LengthSquared() > 1f ? dir.ToRotation() : aim;
    }

    private static float ResolveSweepDirection(
        Player owner,
        in NaughtSlashArcDef def,
        float aim,
        int facing
    )
    {
        float a0 = SolveBladeAngle(owner, in def, aim, facing, BladeArcMinU);
        float a1 = SolveBladeAngle(owner, in def, aim, facing, BladeArcMinU + 0.12f);
        return MathHelper.WrapAngle(a1 - a0) >= 0f ? 1f : -1f;
    }

    private static float StepAngle(float from, float to, float t) =>
        from + MathHelper.WrapAngle(to - from) * ChrysosEasing.Clamp01(t);

    private float DepthScaleFactor(float depth) =>
        MathHelper.Clamp(
            MathHelper.Lerp(
                1f,
                NaughtSlashArcGeometry.PerspectiveK(depth * bladeDepthAmpPx),
                0.55f
            ),
            0.86f,
            1.14f
        );

    private void ApplyBladePose(float targetRot, float targetDepth)
    {
        float recoilShift = ConsumeImpactRecoil();
        bladeScalePulse = bladeScalePulse * 0.72f < 0.002f ? 0f : bladeScalePulse * 0.72f;

        if (!bladePoseInitialized)
        {
            bladeRotation = targetRot + recoilShift;
            bladeDepth = targetDepth;
            bladePoseInitialized = true;
            return;
        }

        float prevRotation = bladeRotation;
        bladeRotation = targetRot + recoilShift;
        float angularStep = MathF.Abs(MathHelper.WrapAngle(bladeRotation - prevRotation));
        bladeSpeedFade = bladeLanding
            ? 0f
            : MathF.Max(bladeSpeedFade, ChrysosEasing.Clamp01((angularStep - 0.30f) / 0.55f));

        float priorDepth = bladeDepth;
        float depthLerp = bladeInBurst ? 0.85f : 0.5f;
        bladeDepth = bladeLanding
            ? targetDepth
            : MathHelper.Lerp(bladeDepth, targetDepth, depthLerp);

        var sample = new NaughtHeldSwingBladeDrawer.SmearSample(
            bladeRotation,
            prevRotation,
            bladeDepth,
            priorDepth,
            bladeScale * DepthScaleFactor(bladeDepth),
            bladeOpacity,
            bladeFlipVertically,
            bladeDomainRed
        );
        drawer.RecordSmearSlice(in sample);
    }

    private void ComputeTargetBladePose(
        Player owner,
        in SlashPoseInput active,
        float localTick,
        float comboAge,
        float speedMult,
        float depthAmp,
        float sweepDir,
        out float targetRot,
        out float targetDepth,
        out Player.CompositeArmStretchAmount armStretch
    )
    {
        float entryRot = SolveBladeAngle(
            owner,
            in active.Def,
            active.Aim,
            active.Facing,
            BladeArcMinU
        );
        armStretch = Player.CompositeArmStretchAmount.Full;

        if (localTick < active.Def.GatherFrames)
        {
            float chamberT = ChrysosEasing.CubicOut(
                (localTick + 1f) / (active.Def.GatherFrames + 1f)
            );
            float pullBack = active.Beat == 3 ? 0.62f : 0.52f;
            float chamberRot = entryRot - sweepDir * pullBack;
            float startRot = active.HasGatherFrom
                ? active.GatherFromRot
                : entryRot - sweepDir * (pullBack * 0.5f);
            targetRot = StepAngle(startRot, chamberRot, chamberT);
            targetDepth = MathHelper.Lerp(
                active.HasGatherFrom ? active.GatherFromDepth : 0f,
                -0.60f,
                chamberT
            );
            armStretch = Player.CompositeArmStretchAmount.ThreeQuarters;
            return;
        }

        if (localTick <= active.Def.SweepFrames)
        {
            bladeInBurst = true;
            bladeLanding = localTick + speedMult > active.Def.SweepFrames;
            float sweepFrac = ChrysosEasing.Clamp01(
                NaughtSlashArcGeometry.Sweep(in active.Def, localTick)
            );
            float bladeU = MathHelper.Clamp(sweepFrac * 1.04f, BladeArcMinU, BladeArcMaxU);
            targetRot =
                SolveBladeAngle(owner, in active.Def, active.Aim, active.Facing, bladeU)
                + (bladeLanding ? sweepDir * 0.07f : 0f);
            targetDepth =
                depthAmp > 0f
                    ? NaughtSlashArcGeometry.DepthAt(in active.Def, bladeU) / depthAmp
                    : MathHelper.Lerp(-0.4f, 0.9f, sweepFrac);
            return;
        }

        float restRot = SolveBladeAngle(
            owner,
            in active.Def,
            active.Aim,
            active.Facing,
            BladeArcMaxU
        );
        targetRot = restRot + MathF.Sin(comboAge * 0.85f) * 0.011f;
        targetDepth =
            depthAmp > 0f
                ? NaughtSlashArcGeometry.DepthAt(in active.Def, BladeArcMaxU) / depthAmp
                : 0.85f;
    }

    private float ConsumeImpactRecoil()
    {
        if (impactRecoil <= 0.01f)
        {
            impactRecoil = 0f;
            return 0f;
        }

        float shift = -impactRecoilSign * 0.07f * impactRecoil;
        impactRecoil *= 0.62f;
        return shift;
    }
}
