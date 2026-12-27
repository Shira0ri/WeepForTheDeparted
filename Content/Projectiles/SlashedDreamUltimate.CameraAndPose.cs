using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private ulong nextWaterWakeTick;

    private void SetBladeFromDirection(
        UltCoord3D hilt,
        UltCoord3D dir3D,
        float length,
        UltCoord3D broadsideHint
    )
    {
        Hilt3D = hilt;
        Tip3D = hilt + dir3D * length;
        BladeBroadsideNormal3D = broadsideHint;
    }

    private void ApplyDashStretch(UltCoord3D fromPos, UltCoord3D toPos, float amount)
    {
        Vector2 p0 = Ult3DProjection.Project(fromPos, SafeFrameOrigin, LockedFacingDir, out _);
        Vector2 p1 = Ult3DProjection.Project(toPos, SafeFrameOrigin, LockedFacingDir, out _);
        Vector2 delta = p1 - p0;
        PlayerStretchDir2D =
            delta.LengthSquared() > 1f
                ? Vector2.Normalize(delta)
                : new Vector2(VisualDrawDirection, 0f);
        PlayerStretchAmount = Math.Max(0f, amount);
    }

    private void EmitDashEchoes(
        UltCoord3D fromPos,
        UltCoord3D toPos,
        int count,
        bool starkLead,
        float initialAlpha
    )
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            var samplePos = UltCoord3D.Lerp(fromPos, toPos, t);
            Afterimages.Add(
                new UltAfterimage3D
                {
                    Pos3D = samplePos,
                    LeanShear = PlayerLeanShear * MathHelper.Lerp(0.75f, 1.05f, t),
                    BodyTilt = PlayerBodyTilt,
                    WidthScale = PlayerWidthScale,
                    SquashY = PlayerSquashY,
                    StretchDir2D = PlayerStretchDir2D,
                    StretchAmount = PlayerStretchAmount * MathHelper.Lerp(0.55f, 1.0f, t),
                    DrawDirection = VisualDrawDirection,
                    Age = 0,
                    MaxAge = starkLead ? 15 : 11,
                    InitialAlpha = initialAlpha * MathHelper.Lerp(0.55f, 1.0f, t),
                    StarkWhiteLead = starkLead && i >= count - 2,
                }
            );
        }
    }

    private void EmitWaterSprayAlongPath(UltCoord3D fromPos, UltCoord3D toPos, int sprayCount)
    {
        if (Main.dedServ)
            return;

        Vector2 p0 = Ult3DProjection.Project(fromPos, SafeFrameOrigin, LockedFacingDir, out _);
        Vector2 p1 = Ult3DProjection.Project(toPos, SafeFrameOrigin, LockedFacingDir, out _);
        Vector2 velDir = (p1 - p0).SafeNormalize(new Vector2(VisualDrawDirection, 0f));
        if (Main.GameUpdateCount >= nextWaterWakeTick)
        {
            nextWaterWakeTick = Main.GameUpdateCount + DomainWaterWakeTuning.UltimateSlashInterval;
            DomainWater.EnqueueSlashWake(
                p0,
                velDir,
                DomainWaterWakeTuning.SlashStrength,
                DomainWaterWakeTuning.SlashLength
            );
        }

        for (int i = 0; i < sprayCount; i++)
        {
            float t = Main.rand.NextFloat();
            Vector2 pos = Vector2.Lerp(p0, p1, t) + Main.rand.NextVector2Circular(18f, 18f);
            Vector2 vel =
                velDir * Main.rand.NextFloat(3.5f, 9f)
                + new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-4f, 1f));
            if (i % 2 == 0)
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    CasterProjectile.Slot(Projectile),
                    pos,
                    vel,
                    new Color(255, 45, 80),
                    Main.rand.NextFloat(0.7f, 1.25f)
                );
            else
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    CasterProjectile.Slot(Projectile),
                    pos,
                    vel * 0.7f,
                    new Color(245, 30, 55, 230),
                    Main.rand.NextFloat(0.7f, 1.15f)
                );
        }
    }

    private void SpawnWaterRipple(
        UltCoord3D center3D,
        float maxRadius,
        int maxAge,
        float opacity,
        bool doubleRing
    )
    {
        if (Main.dedServ)
            return;
        Vector2 world = Ult3DProjection.Project(
            center3D,
            SafeFrameOrigin,
            LockedFacingDir,
            out float perspective
        );
        DomainWater.EnqueueConcentricRing(
            world,
            maxRadius * perspective,
            opacity,
            true,
            doubleRing
        );
        WaterRipples.Add(
            new UltWaterRipple3D
            {
                Center3D = center3D,
                MaxRadius = maxRadius,
                Age = 0,
                MaxAge = maxAge,
                Opacity = opacity,
            }
        );
    }

    internal UltPlayerPose GetPlayerPose(Player owner)
    {
        // A spawn can be drawn before its first AI tick or before its first replica sample.
        int direction = hasSetFreezePos ? LockedFacingDir : owner.direction;
        return playerPose
            ?? CreatePlayerPose(
                owner,
                direction,
                -0.28f * direction,
                -0.22f * direction,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                Player.CompositeArmStretchAmount.ThreeQuarters
            );
    }

    private UltPlayerPose EvaluatePlayerPose(Player owner)
    {
        int drawDir = VisualDrawDirection >= 0 ? 1 : -1;

        if (IsSheathPoseActive)
        {
            float progress = isSheathing
                ? sheathTimer / (float)SheathSlideDuration
                : Timer / (float)UnsheathDuration;
            progress = MathHelper.Clamp(progress, 0f, 1f);
            float eased = ChrysosEasing.QuadOut(progress);
            float frontArmAngle =
                -drawDir * MathHelper.Lerp(0.28f, 0.58f, isSheathing ? 1f - eased : eased);
            return CreatePlayerPose(
                owner,
                drawDir,
                frontArmAngle,
                -drawDir * 0.22f,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                Player.CompositeArmStretchAmount.ThreeQuarters
            );
        }

        // Compute composite arm rotation dynamically from the projected 2D hilt->tip blade angle!
        Vector2 hilt2D = Ult3DProjection.Project(Hilt3D, SafeFrameOrigin, LockedFacingDir, out _);
        Vector2 tip2D = Ult3DProjection.Project(Tip3D, SafeFrameOrigin, LockedFacingDir, out _);
        float blade2DRot = (tip2D - hilt2D).ToRotation();

        float armAngle =
            drawDir > 0 ? blade2DRot - MathHelper.PiOver2 : 3f * MathHelper.PiOver2 - blade2DRot;
        return CreatePlayerPose(
            owner,
            drawDir,
            armAngle,
            -drawDir * 0.20f,
            isSwinging
                ? Player.CompositeArmStretchAmount.Full
                : Player.CompositeArmStretchAmount.ThreeQuarters,
            Player.CompositeArmStretchAmount.Quarter
        );
    }

    private static UltPlayerPose CreatePlayerPose(
        Player owner,
        int direction,
        float frontAngle,
        float backAngle,
        Player.CompositeArmStretchAmount frontStretch,
        Player.CompositeArmStretchAmount backStretch
    )
    {
        // Shoot-style PlayerFrame can select aiming frames while LockCaster keeps itemAnimation alive.
        // Those frames also supply baked-in arms for armor that uses the old framing code.
        Rectangle bodyFrame = owner.bodyFrame;
        bodyFrame.Y = 0;
        // These are draw-space angles. The player setters would flip world-space angles with gravity.
        return new UltPlayerPose(
            direction,
            owner.gravDir,
            bodyFrame,
            owner.legFrame,
            new Player.CompositeArmData(true, frontStretch, frontAngle),
            new Player.CompositeArmData(true, backStretch, backAngle)
        );
    }
}
