using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed class UltimateChoreoState
{
    internal const float BaseBladeLength3D = 156f;
    internal const float WaterPlaneU = -21f;

    internal UltCoord3D PlayerPos3D { get; set; } = UltCoord3D.Zero;
    internal UltCoord3D PlayerVel3D { get; set; } = UltCoord3D.Zero;
    internal float PlayerLeanShear { get; set; }
    internal float PlayerBodyTilt { get; set; }
    internal float PlayerWidthScale { get; set; } = 1f;
    internal float PlayerSquashY { get; set; } = 1f;
    internal Vector2 PlayerStretchDir2D { get; set; } = Vector2.UnitX;
    internal float PlayerStretchAmount { get; set; }
    internal int VisualDrawDirection { get; set; } = 1;

    internal UltCoord3D Hilt3D { get; set; } = UltCoord3D.Zero;
    internal UltCoord3D Tip3D { get; set; } = new(120f, 0f, 0f);
    internal UltCoord3D BladeBroadsideNormal3D { get; set; } = new(0f, 1f, 0f);
    internal float BladeMidZ => (Hilt3D.Z + Tip3D.Z) * 0.5f;
    internal float BladeGlowIntensity { get; set; } = 0.25f;
    internal float CurrentSheathSlideDist { get; set; }

    internal UltCoord3D StageStartPos3D { get; set; } = UltCoord3D.Zero;
    internal float StageStartLean { get; set; }
    internal UltCoord3D SheathStartPos3D { get; set; } = UltCoord3D.Zero;
    internal float SheathStartLean { get; set; }
    internal UltCoord3D ResurgeSettlePos3D { get; set; } = UltCoord3D.Zero;

    internal bool PreRibbonSpawned { get; set; }
    internal bool PreRippleSpawned { get; set; }
    internal bool CoilRippleSpawned { get; set; }
    internal bool RealRibbonSpawned { get; set; }
    internal int RedBladeLightningCooldown;

    private UltCoord3D prevHilt3D = UltCoord3D.Zero;
    private UltCoord3D prevTip3D = UltCoord3D.Zero;
    private bool hasPrevBladePose;
    private int readyStanceTicks;
    private ulong nextWaterWakeTick;
    private UltPlayerPose? playerPose;

    internal bool HasPlayerPose => playerPose.HasValue;

    internal void SetPlayerPose(UltPlayerPose pose) => playerPose = pose;

    internal void ResetBladeTrail() => hasPrevBladePose = false;

    internal void ResetSwingFlags()
    {
        PreRibbonSpawned = false;
        PreRippleSpawned = false;
        CoilRippleSpawned = false;
        RealRibbonSpawned = false;
    }

    internal static UltCoord3D Screen3D(int lockedFacingDir, float right, float up, float z) =>
        new(right * lockedFacingDir, up, z);

    internal static Vector2 ComputeSafeFrameOrigin(
        Vector2 ultOrigin,
        Vector2 baseAnchorScreenPos
    ) => Ult3DProjection.ComputeSafeFrameOrigin(ultOrigin, baseAnchorScreenPos);

    internal static Vector2 Project(
        UltCoord3D pos,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        out float perspectiveScale
    ) => Ult3DProjection.Project(pos, safeFrameOrigin, lockedFacingDir, out perspectiveScale);

    internal static UltCoord3D WorldPosTo3DAtZ(
        Vector2 worldPos,
        float z,
        Vector2 safeFrameOrigin,
        int lockedFacingDir
    )
    {
        float clampedZ = MathHelper.Clamp(z, Ult3DProjection.MinZ, Ult3DProjection.MaxZ);
        float persp = Ult3DProjection.GetPerspectiveScale(clampedZ);
        float dir = lockedFacingDir < 0 ? -1f : 1f;
        float f =
            ((worldPos.X - safeFrameOrigin.X) - clampedZ * Ult3DProjection.ZHorizontalSkew)
            / (dir * persp);
        float u =
            (-(worldPos.Y - safeFrameOrigin.Y) + clampedZ * Ult3DProjection.ZVerticalHorizonBias)
            / persp;
        return new UltCoord3D(f, u, clampedZ);
    }

    internal static UltCoord3D WorldPosToFlat3D(
        Vector2 worldPos,
        Vector2 safeFrameOrigin,
        int lockedFacingDir
    ) => WorldPosTo3DAtZ(worldPos, 0f, safeFrameOrigin, lockedFacingDir);

    internal static UltCoord3D WorldDirToFlat3D(Vector2 worldDir, int lockedFacingDir)
    {
        float dir = lockedFacingDir < 0 ? -1f : 1f;
        return new(worldDir.X * dir, -worldDir.Y, 0f);
    }

    internal void SetBladeFromDirection(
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

    internal void ApplyDashStretch(
        UltCoord3D fromPos,
        UltCoord3D toPos,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float amount
    )
    {
        Vector2 p0 = Ult3DProjection.Project(fromPos, safeFrameOrigin, lockedFacingDir, out _);
        Vector2 p1 = Ult3DProjection.Project(toPos, safeFrameOrigin, lockedFacingDir, out _);
        Vector2 delta = p1 - p0;
        PlayerStretchDir2D =
            delta.LengthSquared() > 1f
                ? Vector2.Normalize(delta)
                : new Vector2(VisualDrawDirection, 0f);
        PlayerStretchAmount = Math.Max(0f, amount);
    }

    internal void EmitDashEchoes(
        Ult3DScene scene,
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
            scene.Afterimages.Add(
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

    internal void EmitWaterSprayAlongPath(
        int ownerSlot,
        UltCoord3D fromPos,
        UltCoord3D toPos,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        int sprayCount
    )
    {
        if (Main.dedServ)
            return;

        Vector2 p0 = Ult3DProjection.Project(fromPos, safeFrameOrigin, lockedFacingDir, out _);
        Vector2 p1 = Ult3DProjection.Project(toPos, safeFrameOrigin, lockedFacingDir, out _);
        UltimateVfxPresenter.EmitWaterSprayAndWake(
            ownerSlot,
            p0,
            p1,
            VisualDrawDirection,
            sprayCount,
            ref nextWaterWakeTick
        );
    }

    internal static void SpawnWaterRipple(
        Ult3DScene scene,
        UltCoord3D center3D,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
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
            safeFrameOrigin,
            lockedFacingDir,
            out float perspective
        );
        UltimateVfxPresenter.EnqueueWaterRippleRing(
            world,
            maxRadius * perspective,
            opacity,
            doubleRing
        );
        scene.WaterRipples.Add(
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

    internal void EmitSheathMouthGleam(
        Ult3DScene scene,
        Player? owner,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float slideAdvance,
        float flashAlpha
    )
    {
        if (owner == null || Main.dedServ || flashAlpha <= 0.002f)
            return;

        Vector2 playerWorld = Ult3DProjection.Project(
            PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            out float persp
        );
        Vector2 slideDir = new(lockedFacingDir * 0.94f, -0.34f * owner.gravDir);
        Vector2 hipOffset = new Vector2(lockedFacingDir * -6f, 2f * owner.gravDir) * persp;
        Vector2 sheathPos = playerWorld + hipOffset;
        float sheathRot = ComputeSheathGleamRotation(lockedFacingDir, owner.gravDir);
        Vector2 mouthOffset = ComputeSheathMouthOffset(lockedFacingDir, owner.gravDir, persp);
        Vector2 gleamPos = sheathPos + mouthOffset.RotatedBy(sheathRot) + slideDir * slideAdvance;

        scene.ActiveGleams.Add(
            new UltGleamFlash3D
            {
                WorldPos = gleamPos,
                AxisAngle = slideDir.ToRotation(),
                Alpha = flashAlpha,
                Scale = persp,
            }
        );
    }

    internal static void AddSeam(
        Ult3DScene scene,
        Vector2 worldCenter,
        float angle,
        float halfLength,
        float halfWidth,
        float seed,
        int maxAge,
        bool persistUntilSnap
    )
    {
        if (Main.dedServ)
            return;

        scene.ActiveSeams.Add(
            new UltCleaveSeam3D
            {
                WorldCenter = worldCenter,
                Angle = angle,
                HalfLength = halfLength,
                HalfWidth = halfWidth,
                Seed = seed,
                Age = 0,
                MaxAge = maxAge,
                PersistUntilSnap = persistUntilSnap,
            }
        );
    }

    internal static void ShatterPersistentSeams(Ult3DScene scene)
    {
        for (int i = scene.ActiveSeams.Count - 1; i >= 0; i--)
        {
            UltCleaveSeam3D seam = scene.ActiveSeams[i];
            if (seam.PersistUntilSnap)
            {
                seam.PersistUntilSnap = false;
                seam.Age = 0;
                seam.MaxAge = 18;
                scene.ActiveSeams[i] = seam;
            }
        }
    }

    internal void UpdateBladeGhostTrail(Ult3DScene scene, bool isSwinging)
    {
        if (hasPrevBladePose)
        {
            float tipSpeed = (Tip3D - prevTip3D).Length();
            if (tipSpeed > 34f && (isSwinging || scene.BladeGhosts.Count < 4))
            {
                scene.BladeGhosts.Add(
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

    internal void UpdateIdleZanshinStance(
        int ownerSlot,
        UltCoord3D prevPos,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        int slashStage
    )
    {
        readyStanceTicks++;
        float breathe = MathF.Sin(readyStanceTicks * 0.08f);

        if (slashStage == 0)
        {
            float settle = Ult3DProjection.EaseOutCubic(
                MathHelper.Clamp(readyStanceTicks / 12f, 0f, 1f)
            );
            PlayerPos3D = new UltCoord3D(4f * settle, -5f * settle + breathe * 1.1f, 0f);
            VisualDrawDirection = lockedFacingDir;
            PlayerLeanShear = 0.24f * settle * lockedFacingDir;
            PlayerBodyTilt = 0f;
            PlayerWidthScale = 1f;
            PlayerSquashY = MathHelper.Lerp(0.97f, 0.90f, settle);
            PlayerStretchAmount = 0f;
            BladeGlowIntensity = 0.32f + 0.10f * breathe;

            UltCoord3D handOffset = Screen3D(lockedFacingDir, -4f * VisualDrawDirection, -4f, -4f);
            UltCoord3D bladeDir = Screen3D(
                    lockedFacingDir,
                    -0.82f * VisualDrawDirection,
                    -0.44f,
                    -0.36f
                )
                .SafeNormalize(Screen3D(lockedFacingDir, -1f, -0.4f, -0.3f));
            SetBladeFromDirection(
                PlayerPos3D + handOffset,
                bladeDir,
                BaseBladeLength3D,
                Screen3D(lockedFacingDir, 0f, 1f, 0.25f)
            );

            if (!Main.dedServ && readyStanceTicks % 5 == 0)
            {
                Vector2 tipWorld = Ult3DProjection.Project(
                    Tip3D,
                    safeFrameOrigin,
                    lockedFacingDir,
                    out _
                );
                UltimateVfxPresenter.SpawnReadyStanceSpark(
                    ownerSlot,
                    tipWorld,
                    VisualDrawDirection,
                    isInitialStage: true
                );
            }
        }
        else
        {
            PlayerVel3D = PlayerPos3D - prevPos;
            PlayerStretchAmount = 0f;
            BladeGlowIntensity = 0.36f + 0.08f * breathe;

            if (!Main.dedServ && readyStanceTicks % 7 == 0)
            {
                Vector2 tipWorld = Ult3DProjection.Project(
                    Tip3D,
                    safeFrameOrigin,
                    lockedFacingDir,
                    out _
                );
                UltimateVfxPresenter.SpawnReadyStanceSpark(
                    ownerSlot,
                    tipWorld,
                    VisualDrawDirection,
                    isInitialStage: false
                );
            }
        }
    }

    internal UltPlayerPose GetPlayerPose(Player owner, bool hasSetFreezePos, int lockedFacingDir)
    {
        int direction = hasSetFreezePos ? lockedFacingDir : owner.direction;
        return playerPose ?? UltimatePlayerPoseBuilder.CreateFallback(owner, direction);
    }

    internal void ReprojectOnFacingFlip(
        Vector2 safeFrameOrigin,
        int prevFacing,
        int nextFacing,
        bool syncStageStart
    )
    {
        UltCoord3D source = syncStageStart ? StageStartPos3D : PlayerPos3D;
        Vector2 prevWorld = Project(source, safeFrameOrigin, prevFacing, out _);
        UltCoord3D reprojected = WorldPosTo3DAtZ(prevWorld, source.Z, safeFrameOrigin, nextFacing);
        VisualDrawDirection = nextFacing;
        if (syncStageStart)
            StageStartPos3D = reprojected;
        PlayerPos3D = reprojected;
    }

    internal void ApplyReplicaAnchors(
        Vector2 safeFrameOrigin,
        int prevFacing,
        int nextFacing,
        bool wasReady,
        bool newSwing,
        bool enteredSheath,
        Vector2 stageXY,
        float stageZ,
        float stageLean,
        Vector2 sheathXY,
        float sheathZ,
        float sheathLean
    )
    {
        if (wasReady && prevFacing != nextFacing)
            ReprojectOnFacingFlip(safeFrameOrigin, prevFacing, nextFacing, syncStageStart: false);

        if (HasAnchorPayload(stageXY, stageZ, stageLean))
        {
            StageStartPos3D = new(stageXY.X, stageXY.Y, stageZ);
            StageStartLean = stageLean;
        }
        else if (newSwing)
        {
            StageStartPos3D = PlayerPos3D;
            StageStartLean = PlayerLeanShear;
        }

        if (HasAnchorPayload(sheathXY, sheathZ, sheathLean))
        {
            SheathStartPos3D = new(sheathXY.X, sheathXY.Y, sheathZ);
            SheathStartLean = sheathLean;
        }
        else if (enteredSheath)
        {
            SheathStartPos3D = PlayerPos3D;
            SheathStartLean = PlayerLeanShear;
        }
    }

    private static bool HasAnchorPayload(Vector2 xy, float z, float lean) =>
        MathF.Abs(xy.X) > 0.0001f
        || MathF.Abs(xy.Y) > 0.0001f
        || MathF.Abs(z) > 0.0001f
        || MathF.Abs(lean) > 0.0001f;
}
