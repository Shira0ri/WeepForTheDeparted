using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void UpdateVisualBuffers()
    {
        for (int i = Afterimages.Count - 1; i >= 0; i--)
        {
            var g = Afterimages[i];
            g.Age++;
            if (g.Age >= g.MaxAge)
                Afterimages.RemoveAt(i);
            else
                Afterimages[i] = g;
        }

        for (int i = BladeGhosts.Count - 1; i >= 0; i--)
        {
            var bg = BladeGhosts[i];
            bg.Age++;
            if (bg.Age >= bg.MaxAge)
                BladeGhosts.RemoveAt(i);
            else
                BladeGhosts[i] = bg;
        }

        for (int i = WaterRipples.Count - 1; i >= 0; i--)
        {
            var wr = WaterRipples[i];
            wr.Age++;
            if (wr.Age >= wr.MaxAge)
                WaterRipples.RemoveAt(i);
            else
                WaterRipples[i] = wr;
        }

        for (int i = ActiveRibbons.Count - 1; i >= 0; i--)
        {
            var rib = ActiveRibbons[i];
            rib.Age++;
            if (rib.Age >= rib.MaxAge)
                ActiveRibbons.RemoveAt(i);
            else
                ActiveRibbons[i] = rib;
        }

        for (int i = ActiveSeams.Count - 1; i >= 0; i--)
        {
            var seam = ActiveSeams[i];
            seam.Age++;
            if (!seam.PersistUntilSnap && seam.Age >= seam.MaxAge)
                ActiveSeams.RemoveAt(i);
            else
                ActiveSeams[i] = seam;
        }

        ActiveGleams.Clear();
    }

    private void UpdateChoreographyAndPlayerPose()
    {
        if (Owner == null)
            return;

        int firstNewAfterimage = Afterimages.Count;
        UpdateChoreographyAndBlade();
        if (Main.dedServ)
            return;

        UltPlayerPose pose = EvaluatePlayerPose(Owner);
        playerPose = pose;
        for (int i = firstNewAfterimage; i < Afterimages.Count; i++)
        {
            UltAfterimage3D ghost = Afterimages[i];
            ghost.Pose = pose;
            Afterimages[i] = ghost;
        }
    }

    private void UpdateChoreographyAndBlade()
    {
        UltCoord3D prevPos = PlayerPos3D;

        // =========================================================================
        // PHASE 0: UNSHEATHING (4.0s at (0, 0, 0) with Iaido stance & mouth gleam)
        // =========================================================================
        if (Timer <= UnsheathDuration)
        {
            UpdateUnsheathingPose(prevPos);
            return;
        }

        // =========================================================================
        // PHASE 2: REVERSE SHEATHING (smoothly returns from -Z back to (0, 0, 0))
        // =========================================================================
        if (isSheathing)
        {
            if (ScreenBreakFinisherSystem.IsClassicSheathEnabled())
                UpdateReverseSheathingPose(prevPos);
            else
                UpdateScreenBreakHoldPose(prevPos);
            return;
        }

        // =========================================================================
        // PHASE 1: ACTIVE 3D SLASH CHOREOGRAPHY vs READY ZANSHIN STANCE
        // =========================================================================
        if (isSwinging)
        {
            UpdateActiveSlash3D(prevPos);
        }
        else
        {
            UpdateIdleZanshinStance(prevPos);
        }

        // Emit subtle blade ghost trail whenever blade swings rapidly through 3D space
        if (hasPrevBladePose)
        {
            float tipSpeed = (Tip3D - prevTip3D).Length();
            if (tipSpeed > 34f && (isSwinging || BladeGhosts.Count < 4))
            {
                BladeGhosts.Add(
                    new UltBladeGhost3D
                    {
                        Hilt3D = prevHilt3D,
                        Tip3D = prevTip3D,
                        BroadsideNormal3D = BladeBroadsideNormal3D,
                        DrawDirection = VisualDrawDirection,
                        Age = 0,
                        MaxAge = 7,
                        Opacity = 0.55f,
                    }
                );
            }
        }

        prevHilt3D = Hilt3D;
        prevTip3D = Tip3D;
        hasPrevBladePose = true;
    }

    internal static float ComputeSheathGleamRotation(int facingDir, float gravDir)
    {
        float baseAngle = MathHelper.ToRadians(205f);
        float invertedSign = gravDir < 0f ? -1f : 1f;
        return (facingDir > 0 ? baseAngle : -baseAngle) * invertedSign;
    }

    internal static Vector2 ComputeSheathMouthOffset(int facingDir, float gravDir, float persp)
    {
        float invertedSign = gravDir < 0f ? -1f : 1f;
        return new Vector2(facingDir > 0 ? -16f : 16f, 32f * invertedSign) * 0.95f * persp;
    }

    private void EmitSheathMouthGleam(float slideAdvance, float flashAlpha)
    {
        if (Owner == null || Main.dedServ || flashAlpha <= 0.002f)
            return;

        Vector2 playerWorld = Ult3DProjection.Project(
            PlayerPos3D,
            SafeFrameOrigin,
            LockedFacingDir,
            out float persp
        );
        Vector2 slideDir = new(LockedFacingDir * 0.94f, -0.34f * Owner.gravDir);
        Vector2 hipOffset = new Vector2(LockedFacingDir * -6f, 2f * Owner.gravDir) * persp;
        Vector2 sheathPos = playerWorld + hipOffset;
        float sheathRot = ComputeSheathGleamRotation(LockedFacingDir, Owner.gravDir);
        Vector2 mouthOffset = ComputeSheathMouthOffset(LockedFacingDir, Owner.gravDir, persp);
        Vector2 gleamPos = sheathPos + mouthOffset.RotatedBy(sheathRot) + slideDir * slideAdvance;

        ActiveGleams.Add(
            new UltGleamFlash3D
            {
                WorldPos = gleamPos,
                AxisAngle = slideDir.ToRotation(),
                Alpha = flashAlpha,
                Scale = persp,
            }
        );
    }

    private UltCoord3D Screen3D(float right, float up, float z) =>
        new(right * LockedFacingDir, up, z);

    private void UpdateActiveSlash3D(UltCoord3D prevPos)
    {
        if (swingType == 0)
        {
            EvaluateRainblade1(prevPos);
        }
        else if (swingType == 1)
        {
            EvaluateRainblade2(prevPos);
        }
        else if (swingType == 2)
        {
            EvaluateRainblade3(prevPos);
        }
        else
        {
            EvaluateStygianResurge(prevPos);
        }
    }

    private float ResolvePreemptiveForwardOffset(float fallbackF = 58f)
    {
        NPC? primary = FindPrimaryTarget();
        if (primary != null)
        {
            float forwardProj = (primary.Center.X - UltOrigin.X) * LockedFacingDir;
            if (forwardProj > 12f)
                return MathHelper.Clamp(forwardProj * 0.55f, 44f, 96f);
        }
        return fallbackF;
    }

    private void UpdateUnsheathingPose(UltCoord3D prevPos)
    {
        int unsheathDuration = UnsheathDuration;
        int waveTick = UnsheathWaveTick;
        int cueTick = UnsheathCueTick;
        int gleamEndTick = UnsheathGleamEndTick;
        int endGleamStartTick = UnsheathEndGleamStartTick;

        float progress = MathHelper.Clamp(
            (Timer - waveTick) / (float)Math.Max(1, unsheathDuration - waveTick),
            0f,
            1f
        );
        float slideProgress = ChrysosEasing.QuadOut(progress);
        CurrentSheathSlideDist = MathHelper.Lerp(0f, 22f, slideProgress);

        PlayerPos3D = new UltCoord3D(0f, -3f * slideProgress, 0f);
        PlayerVel3D = PlayerPos3D - prevPos;
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(0.10f, 0.22f, slideProgress) * LockedFacingDir;
        PlayerBodyTilt = 0f;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.98f, 0.93f, slideProgress);
        PlayerStretchAmount = 0f;
        BladeGlowIntensity = 0.25f;

        if (Timer >= cueTick && Timer <= gleamEndTick)
        {
            float t = (Timer - cueTick) / (float)Math.Max(1, gleamEndTick - cueTick);
            float flashAlpha = t < 0.45f ? (t / 0.45f) : (1f - (t - 0.45f) / 0.55f);
            EmitSheathMouthGleam(slideAdvance: 0f, flashAlpha);
        }

        if (Timer >= endGleamStartTick && Timer <= unsheathDuration)
        {
            float t =
                (Timer - endGleamStartTick)
                / (float)Math.Max(1, unsheathDuration - endGleamStartTick);
            float flashAlpha = 1f - t;
            EmitSheathMouthGleam(slideAdvance: CurrentSheathSlideDist * 0.4f, flashAlpha * 0.85f);
        }

        hasPrevBladePose = false;
    }

    private void UpdateReverseSheathingPose(UltCoord3D prevPos)
    {
        float settleT = Ult3DProjection.EaseOutCubic(
            MathHelper.Clamp(sheathTimer / (float)Math.Max(1, SheathSettleDuration), 0f, 1f)
        );
        PlayerPos3D = UltCoord3D.Lerp(sheathStartPos3D, resurgeSettlePos3D, settleT);
        PlayerVel3D = PlayerPos3D - prevPos;
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(sheathStartLean, 0.14f * LockedFacingDir, settleT);
        PlayerBodyTilt = 0f;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.94f, 0.98f, settleT);
        PlayerStretchAmount = 0f;

        float p = MathHelper.Clamp(sheathTimer / (float)SheathSlideDuration, 0f, 1f);
        float reverseProgress = 1f - ChrysosEasing.QuadOut(p);
        CurrentSheathSlideDist = MathHelper.Lerp(0f, 22f, reverseProgress);

        if (
            sheathTimer >= SheathSlideDuration
            && sheathTimer <= SheathSlideDuration + SheathGleamDuration
        )
        {
            float flashAlpha =
                1f
                - MathHelper.Clamp(
                    (sheathTimer - SheathSlideDuration) / (float)SheathGleamDuration,
                    0f,
                    1f
                );
            EmitSheathMouthGleam(slideAdvance: 0f, flashAlpha);
        }

        hasPrevBladePose = false;
    }
}
