using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : WeepProjectile
{
    private const float BladeArcMinU = 0.06f;
    private const float BladeArcMaxU = 0.94f;

    private float bladeRotation;
    private float bladePrevRotation;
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

    private static Vector2 CenterOf(Player owner, ActiveSlash slash) =>
        owner.MountedCenter + slash.Aim.ToRotationVector2() * slash.Def.OffsetAlongAim;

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
        Vector2 bladePt = NaughtSlashArcRenderer.StaticPointAt(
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

    private static float FrontLayerWeight(float depth) =>
        ChrysosEasing.SmoothStep((depth + 0.30f) / 0.30f);

    private static float FarLayerShade(float depth) =>
        MathHelper.Lerp(1f, 0.72f, ChrysosEasing.Clamp01(-depth));

    private float DepthScaleFactor(float depth) =>
        MathHelper.Clamp(
            MathHelper.Lerp(
                1f,
                NaughtSlashArcRenderer.PerspectiveK(depth * bladeDepthAmpPx),
                0.55f
            ),
            0.86f,
            1.14f
        );

    private void UpdateBladePose()
    {
        if (Owner == null)
            return;

        AgeSmearRing();
        bladeInBurst = false;
        bladeLanding = false;
        bladeSpeedFade *= 0.55f;

        if (ActiveSlashes.Count == 0)
        {
            bladeOpacity = 0f;
            bladePoseInitialized = false;
            return;
        }

        ActiveSlash active = ActiveSlashes[^1];
        bladeDomainRed = active.DomainRed || active.Beat == 3;
        float localTick = MathF.Max(0f, ComboAge - active.BirthAge);
        bladeFacing = active.Facing;
        bladeOpacity = 1f;

        float depthAmp = NaughtSlashArcRenderer.DepthAmp(in active.Def);
        bladeDepthAmpPx = depthAmp > 0f ? depthAmp * 0.9f : 150f;

        float sweepDir = ResolveSweepDirection(Owner, in active.Def, active.Aim, active.Facing);
        bladeFlipVertically = sweepDir < 0f;

        Texture2D bladeTex = FetchBladeTexture();
        float spriteLen = bladeTex != null ? MeasureSpriteBladeSpan(bladeTex) : 176f;
        bladeScale = active.ReachPx / spriteLen;

        ComputeTargetBladePose(
            Owner,
            in active,
            localTick,
            depthAmp,
            sweepDir,
            out float targetRot,
            out float targetDepth,
            out bladeArmStretch
        );

        ApplyBladePose(targetRot, targetDepth);
    }

    private void ApplyBladePose(float targetRot, float targetDepth)
    {
        float recoilShift = ConsumeImpactRecoil();
        bladeScalePulse = bladeScalePulse * 0.72f < 0.002f ? 0f : bladeScalePulse * 0.72f;

        if (!bladePoseInitialized)
        {
            bladeRotation = targetRot + recoilShift;
            bladePrevRotation = bladeRotation;
            bladeDepth = targetDepth;
            bladePoseInitialized = true;
            return;
        }

        bladePrevRotation = bladeRotation;
        bladeRotation = targetRot + recoilShift;
        float angularStep = MathF.Abs(MathHelper.WrapAngle(bladeRotation - bladePrevRotation));
        bladeSpeedFade = bladeLanding
            ? 0f
            : MathF.Max(bladeSpeedFade, ChrysosEasing.Clamp01((angularStep - 0.30f) / 0.55f));

        float priorDepth = bladeDepth;
        float depthLerp = bladeInBurst ? 0.85f : 0.5f;
        bladeDepth = bladeLanding
            ? targetDepth
            : MathHelper.Lerp(bladeDepth, targetDepth, depthLerp);

        RecordSmearSlice(priorDepth);
    }

    private void ComputeTargetBladePose(
        Player owner,
        in ActiveSlash active,
        float localTick,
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
                NaughtSlashArcRenderer.Sweep(in active.Def, localTick)
            );
            float bladeU = MathHelper.Clamp(sweepFrac * 1.04f, BladeArcMinU, BladeArcMaxU);
            targetRot =
                SolveBladeAngle(owner, in active.Def, active.Aim, active.Facing, bladeU)
                + (bladeLanding ? sweepDir * 0.07f : 0f);
            targetDepth =
                depthAmp > 0f
                    ? NaughtSlashArcRenderer.DepthAt(in active.Def, bladeU) / depthAmp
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
        targetRot = restRot + MathF.Sin(ComboAge * 0.85f) * 0.011f;
        targetDepth =
            depthAmp > 0f
                ? NaughtSlashArcRenderer.DepthAt(in active.Def, BladeArcMaxU) / depthAmp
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

    private void PlayMelodicSlashSound(int beat)
    {
        if (Owner == null)
            return;

        if (Main.dedServ)
            return;

        (float pitch, float vol) = beat switch
        {
            0 => (-0.06f, 0.72f),
            1 => (0.00f, 0.70f),
            2 => (0.06f, 0.74f),
            _ => (-0.14f, 0.85f),
        };

        SoundEngine.PlaySound(
            WeepSound.KatanaSwing with
            {
                Pitch = pitch,
                Volume = vol,
            },
            Owner.MountedCenter
        );
        if (beat == 3)
            SoundEngine.PlaySound(
                SoundID.Item71 with
                {
                    Volume = 0.88f,
                    Pitch = -0.50f,
                },
                Owner.MountedCenter
            );
    }

    private void UpdatePlayerPose()
    {
        if (Owner == null)
            return;

        Owner.heldProj = Projectile.whoAmI;
        Owner.direction = bladeFacing;
        Owner.itemTime = Owner.itemAnimation = 2;
        Owner.itemRotation = (bladeRotation.ToRotationVector2() * Owner.direction).ToRotation();

        float armAngle = bladeRotation - MathHelper.PiOver2;
        bladeHandWorld = Owner.GetFrontHandPosition(bladeArmStretch, armAngle);
        Projectile.Center = Owner.MountedCenter;
        Projectile.timeLeft = 10;
    }
}
