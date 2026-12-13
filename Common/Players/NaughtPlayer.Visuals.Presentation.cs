using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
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

    private void UpdateLocalCameraPresentation()
    {
        if (octoboltShakeIntensity > 0.08f)
        {
            octoboltShakeIntensity *= 0.72f;
            if (octoboltShakeIntensity < 0.08f)
                octoboltShakeIntensity = 0f;
        }

        if (OctoboltVignetteTimer > 0)
            OctoboltVignetteTimer--;

        if (UltCameraRecoil.LengthSquared() > 0.01f)
        {
            UltCameraRecoil *= 0.80f;
            if (UltCameraRecoil.LengthSquared() < 0.04f)
                UltCameraRecoil = Vector2.Zero;
        }

        if (!UltCameraLocked)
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
