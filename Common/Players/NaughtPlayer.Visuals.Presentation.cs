using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    private int prevClientVoidPhasingTimer;
    private int prevClientVoidPhasingCooldown;
    private bool prevClientStillWaterReady;

    private void SyncLocalBuffMirrors()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        bool alive = Player.active && !Player.dead && !Player.ghost;

        int rainleafTicks = 0;
        if (VoidPhasingCooldown > 0)
            rainleafTicks = NihilityTimeStopSystem.IsFrozen
                ? Math.Max(2, VoidPhasingCooldown)
                : VoidPhasingCooldown;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            Player,
            ModContent.BuffType<RainleafCooldownBuff>(),
            alive && rainleafTicks > 0,
            rainleafTicks
        );

        int emancipatorTicks = IsEmancipatorCritActive ? Math.Max(2, EmancipatorCritBuffTimer) : 0;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            Player,
            ModContent.BuffType<EmancipatorWillBuff>(),
            alive && emancipatorTicks > 0,
            emancipatorTicks
        );

        int siphonTicks = IsSiphonMoveSpeedActive ? Math.Max(2, SiphonMoveSpeedTimer) : 0;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            Player,
            ModContent.BuffType<SiphonHasteBuff>(),
            alive && siphonTicks > 0,
            siphonTicks
        );

        ChrysosBuffMirrorHelper.SyncLocalBuff(
            Player,
            ModContent.BuffType<StillWaterFocusBuff>(),
            alive && IsStillWaterActive,
            2
        );
    }

    private void UpdateClientPresentation()
    {
        if (Main.dedServ)
            return;

        if (DashBlinkHideTicks > 0)
            DashBlinkHideTicks--;

        UpdateClientAmbientEffects();
        SyncLocalBuffMirrors();
        if (Player.whoAmI == Main.myPlayer && !Main.gamePaused)
            UpdateLocalCameraPresentation();

        if (!IsInUltimate)
        {
            ultLockedSlot = -1;
            if (IsUltVisualActive || UltCameraLocked || ActiveUltProjIndex >= 0)
                ResetUltVisualAndCameraState(immediateCamera: false);
        }
    }

    private void UpdateClientAmbientEffects()
    {
        if (
            Main.netMode == NetmodeID.MultiplayerClient
            && prevClientVoidPhasingTimer == 0
            && VoidPhasingTimer > 0
        )
            SpawnVoidPhasingBurst();
        prevClientVoidPhasingTimer = VoidPhasingTimer;

        if (VoidPhasingTimer > 0 && VoidPhasingTimer % 4 == 0)
            SpawnVoidPhasingSpark();

        bool isLocal = Player.whoAmI == Main.myPlayer;
        if (
            isLocal
            && prevClientVoidPhasingCooldown > 0
            && VoidPhasingCooldown == 0
            && HasRainleafPhasing
        )
            SoundEngine.PlaySound(
                SoundID.MaxMana with
                {
                    Pitch = 0.25f,
                    Volume = 0.65f,
                },
                Player.Center
            );
        prevClientVoidPhasingCooldown = VoidPhasingCooldown;

        bool stillWaterReady = IsStillWaterActive;
        if (
            isLocal
            && !prevClientStillWaterReady
            && stillWaterReady
            && !IsInUltimate
            && Player.active
            && !Player.dead
            && !Player.ghost
        )
            SpawnStillWaterReadyFx();
        prevClientStillWaterReady = stillWaterReady;

        if (
            !isLocal
            || !Player.active
            || Player.dead
            || Player.ghost
            || NihilityTimeStopSystem.IsFrozen
        )
            return;

        UpdateLocalCharmAmbientParticles();
    }

    private void UpdateLocalCharmAmbientParticles()
    {
        if (
            HasEmancipatorWill
            && EmancipatorCritBuffTimer > 0
            && !IsInUltimate
            && EmancipatorCritBuffTimer % 10 == 0
        )
        {
            Vector2 offset = Main.rand.NextVector2Circular(26f, 34f);
            var vel = new Vector2(
                Main.rand.NextFloat(-0.4f, 0.4f),
                Main.rand.NextFloat(-1.4f, -0.5f)
            );
            Color col = Main.rand.NextBool() ? new Color(255, 45, 75) : new Color(255, 195, 75);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Player.whoAmI,
                Player.MountedCenter + offset,
                vel,
                col,
                0.58f
            );
        }

        if (
            HasDepartedSiphon
            && SiphonMoveSpeedTimer > 0
            && !IsInUltimate
            && Player.velocity.LengthSquared() > 4f
            && SiphonMoveSpeedTimer % 5 == 0
        )
        {
            Vector2 offset = Main.rand.NextVector2Circular(12f, 16f);
            Vector2 vel = -Player.velocity * 0.2f + Main.rand.NextVector2Circular(0.6f, 0.6f);
            Color col = Main.rand.NextBool()
                ? new Color(255, 75, 115, 220)
                : new Color(235, 30, 65, 210);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Player.whoAmI,
                Player.MountedCenter + offset,
                vel,
                col,
                0.65f
            );
        }

        if (HasFleetingStep && FleetingStepSlowTimer > 0 && FleetingStepSlowTimer % 8 == 0)
        {
            Vector2 offset = Main.rand.NextVector2Circular(34f, 38f);
            var vel = new Vector2(
                Main.rand.NextFloat(-0.6f, 0.6f),
                Main.rand.NextFloat(-1.2f, -0.3f)
            );
            Color col = Main.rand.NextBool()
                ? new Color(238, 26, 56, 220)
                : new Color(185, 45, 255, 210);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                Player.whoAmI,
                Player.MountedCenter + offset,
                vel,
                col,
                0.65f
            );
        }
    }

    private void SpawnVoidPhasingBurst()
    {
        for (int i = 0; i < 16; i++)
        {
            float ang = MathHelper.TwoPi * i / 16f + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 dir = ang.ToRotationVector2();
            Color sparkCol = i % 2 == 0 ? new Color(185, 95, 255) : new Color(255, 65, 110);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Player.whoAmI,
                Player.MountedCenter + dir * 10f,
                dir * Main.rand.NextFloat(3.5f, 7.5f),
                sparkCol,
                0.9f
            );
        }

        for (int i = 0; i < 8; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f) + new Vector2(0f, -1.0f);
            Color petalCol = Main.rand.NextBool()
                ? new Color(210, 120, 255, 225)
                : new Color(245, 45, 85, 225);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                Player.whoAmI,
                Player.MountedCenter + Main.rand.NextVector2Circular(16f, 22f),
                vel,
                petalCol,
                0.75f
            );
        }
    }

    private void SpawnStillWaterReadyFx()
    {
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.55f }, Player.Center);
        for (int i = 0; i < 12; i++)
        {
            float ang = MathHelper.TwoPi * i / 12f;
            Vector2 dir = ang.ToRotationVector2();
            Color col = i % 2 == 0 ? new Color(150, 230, 255) : new Color(210, 175, 255);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Player.whoAmI,
                Player.MountedCenter + dir * 10f,
                dir * 3.2f,
                col,
                0.70f
            );
        }
    }

    internal static void SpawnPassiveDreamSparks(int playerSlot, Vector2 center)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 6; i++)
        {
            Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
            Color col = i % 2 == 0 ? new Color(185, 65, 255) : new Color(245, 35, 75);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                playerSlot,
                center + dir * 10f,
                dir * Main.rand.NextFloat(1.8f, 3.8f),
                col,
                0.72f
            );
        }
    }

    private void UpdateLocalCameraPresentation()
    {
        if (OctoboltVignetteTimer > 0)
            OctoboltVignetteTimer--;

        if (UltCameraRecoil.LengthSquared() > 0.01f)
        {
            UltCameraRecoil *= 0.80f;
            if (UltCameraRecoil.LengthSquared() < 0.04f)
                UltCameraRecoil = Vector2.Zero;
        }

        if (!UltCameraLocked || ultCameraHeld)
            return;

        const float dt = 1f / 60f;
        ultCamCurrentScreenPos = ClampScreenPosition(
            StepCriticallyDampedSpring(
                ultCamCurrentScreenPos,
                ref ultCamVelocity,
                ultCamDesiredScreenPos,
                ultCamStiffness,
                dt
            )
        );
        UltCameraZoom = MathHelper.Clamp(
            StepCriticallyDampedSpring(
                UltCameraZoom,
                ref ultCamZoomVel,
                ultCamDesiredZoom,
                ultCamZoomStiffness,
                dt
            ),
            0.94f,
            1.10f
        );
        UltCameraVignetteIntensity = MathHelper.Lerp(
            UltCameraVignetteIntensity,
            ultCamDesiredVignette,
            0.14f
        );
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (
            !drawInfo.headOnlyRender
            && IsUltVisualActive
            && DomainNet.CanPresent(Player)
            && drawInfo.drawPlayer.whoAmI == Player.whoAmI
            && Ult3DRenderHandle.IsUltShaderAndRenderHealthy
        )
            PlayerDrawLayers.HeldItem.Hide();
    }

    public override void TransformDrawData(ref PlayerDrawSet drawInfo)
    {
        if (
            DashBlinkHideTicks > 0
            && !drawInfo.headOnlyRender
            && drawInfo.drawPlayer.whoAmI == Player.whoAmI
            && !NihilityAfterimageRenderer.IsGhostPassActive(drawInfo.drawPlayer)
        )
        {
            drawInfo.DrawDataCache.Clear();
            return;
        }

        if (
            !drawInfo.headOnlyRender
            && IsUltVisualActive
            && drawInfo.drawPlayer.whoAmI == Player.whoAmI
            && !NihilityAfterimageRenderer.IsGhostPassActive(drawInfo.drawPlayer)
        )
        {
            ApplyUltPlayerProjection(ref drawInfo);
            return;
        }

        if (
            VoidPhasingTimer <= 0
            || drawInfo.headOnlyRender
            || drawInfo.drawPlayer.whoAmI != Player.whoAmI
            || NihilityAfterimageRenderer.IsGhostPassActive(drawInfo.drawPlayer)
        )
            return;

        ApplyVoidPhasingTint(ref drawInfo);
    }

    private void ApplyUltPlayerProjection(ref PlayerDrawSet drawInfo)
    {
        SlashedDreamUltimate? ult = FindActiveUltimate();
        if (ult == null)
            return;

        Vector2 sourceCenterScreen = Player.MountedCenter - Main.screenPosition;
        Vector2 targetWorld = Ult3DProjection.Project(
            ult.PlayerPos3D,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            out float perspScale
        );
        Ult3DProjection.ComputeAnisotropicScale(
            perspScale,
            ult.PlayerWidthScale,
            ult.PlayerSquashY,
            ult.PlayerStretchDir2D,
            ult.PlayerStretchAmount,
            out float scaleX,
            out float scaleY
        );

        float farFactor = MathHelper.Clamp(-ult.PlayerPos3D.Z / 340f, 0f, 1f);
        var depthTint = Color.Lerp(Color.White, new Color(155, 108, 138), farFactor * 0.55f);
        Ult3DProjection.TransformPlayerDrawData(
            ref drawInfo,
            sourceCenterScreen,
            targetWorld - Main.screenPosition,
            scaleX,
            scaleY,
            ult.PlayerLeanShear,
            ult.PlayerBodyTilt,
            depthTint,
            tintStrength: 0f,
            alpha: 1f,
            minOpaqueFloor: 0.72f
        );
    }

    private void ApplyVoidPhasingTint(ref PlayerDrawSet drawInfo)
    {
        float pulse = 0.38f + MathF.Sin(Main.GlobalTimeWrappedHourly * 14f) * 0.06f;
        float alpha =
            VoidPhasingTimer < 15 ? MathHelper.Lerp(1f, pulse, VoidPhasingTimer / 15f) : pulse;
        var ghostTint = new Color(175, 115, 255);
        float tintStrength =
            VoidPhasingTimer < 15 ? MathHelper.Lerp(0f, 0.45f, VoidPhasingTimer / 15f) : 0.45f;

        for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
        {
            DrawData data = drawInfo.DrawDataCache[i];
            Color src = data.color;
            var blended = Color.Lerp(src, ghostTint, tintStrength);
            blended.A = src.A;
            data.color = blended * alpha;
            drawInfo.DrawDataCache[i] = data;
        }
    }
}
