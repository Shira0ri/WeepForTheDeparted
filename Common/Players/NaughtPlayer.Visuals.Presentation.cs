using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    private void UpdateClientPresentation()
    {
        if (Main.dedServ)
            return;

        if (DashBlinkHideTicks > 0)
            DashBlinkHideTicks--;

        bool timeStopFrozen = NihilityTimeStopSystem.IsFrozen;
        ClientSync.UpdateAmbientEffects(
            Player,
            timeStopFrozen,
            IsInUltimate,
            HasRainleafPhasing,
            VoidPhasingTimer,
            VoidPhasingCooldown,
            IsStillWaterActive,
            HasEmancipatorWill,
            EmancipatorCritBuffTimer,
            HasDepartedSiphon,
            SiphonMoveSpeedTimer,
            HasFleetingStep,
            FleetingStepSlowTimer
        );
        NaughtClientSync.SyncLocalBuffMirrors(
            Player,
            timeStopFrozen,
            VoidPhasingCooldown,
            IsEmancipatorCritActive,
            EmancipatorCritBuffTimer,
            IsSiphonMoveSpeedActive,
            SiphonMoveSpeedTimer,
            IsStillWaterActive
        );
        if (Player.whoAmI == Main.myPlayer && !Main.gamePaused)
            Camera.UpdateLocalPresentation();

        if (!IsInUltimate)
        {
            ultLockedSlot = -1;
            if (IsUltVisualActive || UltCameraLocked || ActiveUltProjIndex >= 0)
                ResetUltVisualAndCameraState(immediateCamera: false);
        }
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
}
