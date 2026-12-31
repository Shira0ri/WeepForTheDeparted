using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_LegacyPlayerRenderer.DrawPlayerInternal += DrawWithNaughtArmPose;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        On_LegacyPlayerRenderer.DrawPlayerInternal -= DrawWithNaughtArmPose;
    }

    private void UpdateClientPresentation()
    {
        if (Main.dedServ)
            return;

        if (DashBlinkHideTicks > 0)
            DashBlinkHideTicks--;

        bool timeStopFrozen = NihilityTimeStopSystem.IsFrozen;
        bool naughtActive = IsNaughtActive;
        ClientSync.UpdateAmbientEffects(Player, Charms, timeStopFrozen, IsInUltimate, naughtActive);
        NaughtClientSync.SyncLocalBuffMirrors(Player, Charms, timeStopFrozen, naughtActive);
        if (Player.whoAmI == Main.myPlayer && !Main.gamePaused)
            Camera.UpdateLocalPresentation();

        if (!IsInUltimate && (IsUltVisualActive || UltCameraLocked || ActiveUltProjIndex >= 0))
            ResetUltVisualAndCameraState(immediateCamera: false);
    }

    internal static void SpawnPassiveDreamSparks(int playerSlot, Vector2 center) =>
        NaughtClientSync.SpawnPassiveDreamSparks(playerSlot, center);

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (
            !drawInfo.headOnlyRender
            && IsUltVisualActive
            && DomainNet.CanPresent(Player)
            && drawInfo.drawPlayer.whoAmI == Player.whoAmI
            && NaughtClientSync.IsUltRenderHealthy
        )
            PlayerDrawLayers.HeldItem.Hide();
    }

    public override void TransformDrawData(ref PlayerDrawSet drawInfo)
    {
        if (
            drawInfo.headOnlyRender
            || drawInfo.drawPlayer.whoAmI != Player.whoAmI
            || NaughtClientSync.IsGhostDrawPassActive(drawInfo.drawPlayer)
        )
            return;

        if (DashBlinkHideTicks > 0)
        {
            drawInfo.DrawDataCache.Clear();
            return;
        }

        if (IsUltVisualActive)
        {
            SlashedDreamUltimate? ult = FindActiveUltimate();
            if (ult != null)
            {
                NaughtClientSync.ApplyUltPlayerProjection(
                    ref drawInfo,
                    Player.MountedCenter,
                    ult.PlayerPos3D,
                    ult.SafeFrameOrigin,
                    ult.LockedFacingDir,
                    ult.PlayerWidthScale,
                    ult.PlayerSquashY,
                    ult.PlayerStretchDir2D,
                    ult.PlayerStretchAmount,
                    ult.PlayerLeanShear,
                    ult.PlayerBodyTilt
                );
            }
            return;
        }

        if (VoidPhasingTimer > 0)
            NaughtClientSync.ApplyVoidPhasingTint(ref drawInfo, VoidPhasingTimer);
    }

    internal static bool CanDrawIdleSheath(Player player)
    {
        if (!NaughtArmPoseHook.IsHoldingNaught(player))
            return false;

        if (NaughtArmPoseHook.IsWorldPlayer(player))
            return player.itemAnimation <= 0 && FindArmPoseController(player) == null;

        return player.itemAnimation <= 0
            && player.ownedProjectileCounts[WeepProjectileKinds.NaughtHeldSwingType] == 0
            && player.ownedProjectileCounts[WeepProjectileKinds.NaughtDashType] == 0
            && player.ownedProjectileCounts[WeepProjectileKinds.SlashedDreamUltimateType] == 0;
    }

    private static ModProjectile? FindArmPoseController(Player player)
    {
        NaughtDash? dash = null;
        NaughtHeldSwing? swing = null;

        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (
                projectile.ModProjectile
                    is not (SlashedDreamUltimate or NaughtDash or NaughtHeldSwing)
                || CasterProjectile.GetCaster(projectile) != player
            )
                continue;

            switch (projectile.ModProjectile)
            {
                case SlashedDreamUltimate ultimate:
                    return ultimate;
                case NaughtDash activeDash:
                    dash ??= activeDash;
                    break;
                case NaughtHeldSwing activeSwing:
                    if (swing == null || projectile.whoAmI == player.heldProj)
                        swing = activeSwing;
                    break;
            }
        }

        return (ModProjectile?)dash ?? swing;
    }

    private static void DrawWithNaughtArmPose(
        On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
        LegacyPlayerRenderer renderer,
        Camera camera,
        Player drawPlayer,
        Vector2 position,
        float rotation,
        Vector2 rotationOrigin,
        float shadow,
        float alpha,
        float scale,
        bool headOnly
    )
    {
        ModProjectile? controller =
            !headOnly
            && NaughtArmPoseHook.IsWorldPlayer(drawPlayer)
            && drawPlayer.active
            && !drawPlayer.dead
            && !drawPlayer.ghost
                ? FindArmPoseController(drawPlayer)
                : null;
        if (
            headOnly
            || !NaughtArmPoseHook.IsWorldPlayer(drawPlayer)
            || !drawPlayer.active
            || drawPlayer.dead
            || drawPlayer.ghost
            || (
                controller is not SlashedDreamUltimate
                && !NaughtArmPoseHook.IsHoldingNaught(drawPlayer)
            )
        )
        {
            orig(
                renderer,
                camera,
                drawPlayer,
                position,
                rotation,
                rotationOrigin,
                shadow,
                alpha,
                scale,
                headOnly
            );
            return;
        }

        NaughtArmPoseHook.PoseOverride pose = ResolvePoseOverride(drawPlayer, controller);
        NaughtArmPoseHook.DrawWithSavedPose(
            orig,
            renderer,
            camera,
            drawPlayer,
            position,
            rotation,
            rotationOrigin,
            shadow,
            alpha,
            scale,
            headOnly,
            in pose
        );
    }

    private static NaughtArmPoseHook.PoseOverride ResolvePoseOverride(
        Player drawPlayer,
        ModProjectile? controller
    )
    {
        if (controller is SlashedDreamUltimate ultimate)
            return NaughtArmPoseHook.PoseOverride.FromUlt(ultimate.GetPlayerPose(drawPlayer));

        if (
            controller is NaughtHeldSwing swing
            && swing.TryGetArmPose(
                out float frontRotation,
                out var frontStretch,
                out float backRotation,
                out var backStretch
            )
        )
            return NaughtArmPoseHook.PoseOverride.FromSwing(
                frontRotation,
                frontStretch,
                backRotation,
                backStretch
            );

        if (controller is NaughtDash)
            return NaughtArmPoseHook.PoseOverride.Dash;

        return drawPlayer.itemAnimation <= 0 && controller == null
            ? NaughtArmPoseHook.PoseOverride.IdleSheath
            : default;
    }
}
