using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed partial class NaughtHeldSwingBladePresenter
{
    private const float BladeArcMinU = 0.06f;
    private const float BladeArcMaxU = 0.94f;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SlashPoseInput(
        float BirthAge,
        int Beat,
        bool DomainRed,
        float Aim,
        int Facing,
        float ReachPx,
        float GatherFromRot,
        float GatherFromDepth,
        bool HasGatherFrom
    );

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
    private Vector2 lastBladeTexDims = NaughtHeldSwingVfx.DefaultBladeDims;
    private int redCoilCooldown;
    private bool wasBladeInBurst;

    internal float Rotation => bladeRotation;
    internal float Depth => bladeDepth;
    internal bool HasGatherSource => bladePoseInitialized && bladeOpacity > 0.05f;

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

    internal void ClearBladePose()
    {
        if (Main.dedServ)
            return;

        AgeSmearRing();
        bladeInBurst = false;
        bladeLanding = false;
        bladeSpeedFade *= 0.55f;
        bladeOpacity = 0f;
        bladePoseInitialized = false;
        redCoilCooldown = 0;
        wasBladeInBurst = false;
    }

    internal void UpdateBladePose(
        Player owner,
        int ownerSlot,
        in NaughtSlashArcDef def,
        in SlashPoseInput active,
        float comboAge,
        float speedMult
    )
    {
        if (Main.dedServ)
            return;

        AgeSmearRing();
        bladeInBurst = false;
        bladeLanding = false;
        bladeSpeedFade *= 0.55f;

        bladeDomainRed = active.DomainRed;
        float localTick = MathF.Max(0f, comboAge - active.BirthAge);
        bladeFacing = active.Facing;
        bladeOpacity = 1f;

        float depthAmp = NaughtSlashArcGeometry.DepthAmp(in def);
        bladeDepthAmpPx = depthAmp > 0f ? depthAmp * 0.9f : 150f;

        float sweepDir = ResolveSweepDirection(owner, in def, active.Aim, active.Facing);
        bladeFlipVertically = sweepDir < 0f;

        Texture2D? bladeTex = FetchBladeTexture(ownerSlot, owner.MountedCenter);
        lastBladeTexDims = bladeTex != null ? bladeTex.Size() : NaughtHeldSwingVfx.DefaultBladeDims;
        float spriteLen = bladeTex != null ? MeasureSpriteBladeSpan(bladeTex) : 176f;
        bladeScale = active.ReachPx / spriteLen;

        ComputeTargetBladePose(
            owner,
            in def,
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

    internal void UpdateClientPlayerPose(Player owner, int ownerSlot)
    {
        if (Main.dedServ)
            return;

        owner.itemRotation = (bladeRotation.ToRotationVector2() * owner.direction).ToRotation();

        float armAngle = bladeRotation - MathHelper.PiOver2;
        bladeHandWorld = owner.GetFrontHandPosition(bladeArmStretch, armAngle);
        var state = new NaughtHeldSwingVfx.HeldBladeLightningState(
            ownerSlot,
            bladeDomainRed && bladePoseInitialized,
            bladeInBurst,
            bladeFlipVertically,
            bladeOpacity,
            bladeDepth,
            bladeRotation,
            bladeScale * DepthScaleFactor(bladeDepth) * (1f + bladeScalePulse),
            bladeHandWorld,
            lastBladeTexDims
        );
        NaughtHeldSwingVfx.TickHeldRedBladeLightning(
            in state,
            ref redCoilCooldown,
            ref wasBladeInBurst
        );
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

        RecordSmearSlice(prevRotation, priorDepth);
    }

    private void ComputeTargetBladePose(
        Player owner,
        in NaughtSlashArcDef def,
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
        float entryRot = SolveBladeAngle(owner, in def, active.Aim, active.Facing, BladeArcMinU);
        armStretch = Player.CompositeArmStretchAmount.Full;

        if (localTick < def.GatherFrames)
        {
            float chamberT = ChrysosEasing.CubicOut((localTick + 1f) / (def.GatherFrames + 1f));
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

        if (localTick <= def.SweepFrames)
        {
            bladeInBurst = true;
            bladeLanding = localTick + speedMult > def.SweepFrames;
            float sweepFrac = ChrysosEasing.Clamp01(
                NaughtSlashArcGeometry.Sweep(in def, localTick)
            );
            float bladeU = MathHelper.Clamp(sweepFrac * 1.04f, BladeArcMinU, BladeArcMaxU);
            targetRot =
                SolveBladeAngle(owner, in def, active.Aim, active.Facing, bladeU)
                + (bladeLanding ? sweepDir * 0.07f : 0f);
            targetDepth =
                depthAmp > 0f
                    ? NaughtSlashArcGeometry.DepthAt(in def, bladeU) / depthAmp
                    : MathHelper.Lerp(-0.4f, 0.9f, sweepFrac);
            return;
        }

        float restRot = SolveBladeAngle(owner, in def, active.Aim, active.Facing, BladeArcMaxU);
        targetRot = restRot + MathF.Sin(comboAge * 0.85f) * 0.011f;
        targetDepth =
            depthAmp > 0f ? NaughtSlashArcGeometry.DepthAt(in def, BladeArcMaxU) / depthAmp : 0.85f;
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
