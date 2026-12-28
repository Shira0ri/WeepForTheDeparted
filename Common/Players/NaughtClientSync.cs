using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned client-side presentation transition tracker and buff-mirror synchronizer for NaughtPlayer.
/// Bridges NaughtPlayer to visual/buff leaves without adding particle, shader, or buff-mirror
/// edges to NaughtPlayer. Pure 0-cycle leaf.
/// </summary>
internal sealed class NaughtClientSync
{
    private int prevVoidPhasingTimer;
    private int prevVoidPhasingCooldown;
    private bool prevStillWaterReady;

    internal void Reset()
    {
        prevVoidPhasingTimer = 0;
        prevVoidPhasingCooldown = 0;
        prevStillWaterReady = false;
    }

    internal void LatchVoidPhasingAndBurst(int owner, Vector2 mountedCenter, int voidPhasingTimer)
    {
        prevVoidPhasingTimer = voidPhasingTimer;
        NaughtPlayerPresentation.SpawnVoidPhasingBurst(owner, mountedCenter);
    }

    internal static void ResetUltRenderSessionHealth() =>
        NaughtPlayerPresentation.ResetUltRenderSessionHealth();

    internal static bool IsUltRenderHealthy => NaughtPlayerPresentation.IsUltRenderHealthy;

    internal static bool IsGhostDrawPassActive(Player drawPlayer) =>
        NaughtPlayerPresentation.IsGhostDrawPassActive(drawPlayer);

    internal static void PlayRedOniOpenerSound(Vector2 pos) =>
        NaughtPlayerPresentation.PlayRedOniOpenerSound(pos);

    internal static void PlayOctoboltCycleRewardSound(Vector2 pos) =>
        NaughtPlayerPresentation.PlayOctoboltCycleRewardSound(pos);

    internal static void PlaySlashedDreamFullSound(Vector2 pos) =>
        NaughtPlayerPresentation.PlaySlashedDreamFullSound(pos);

    internal static void SpawnStillWaterBreakFx(int owner, Vector2 center, Vector2 mountedCenter) =>
        NaughtPlayerPresentation.SpawnStillWaterBreakFx(owner, center, mountedCenter);

    internal static void SpawnPassiveDreamSparks(int playerSlot, Vector2 center) =>
        NaughtPlayerPresentation.SpawnPassiveDreamSparks(playerSlot, center);

    internal static void SpawnWitheredRiverApplyBurst(
        int owner,
        Vector2 center,
        bool isFirstApply
    ) => NaughtPlayerPresentation.SpawnWitheredRiverApplyBurst(owner, center, isFirstApply);

    internal static void ApplyUltPlayerProjection(
        ref PlayerDrawSet drawInfo,
        Vector2 mountedCenter,
        UltCoord3D playerPos3D,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float widthScale,
        float squashY,
        Vector2 stretchDir2D,
        float stretchAmount,
        float leanShear,
        float bodyTilt
    ) =>
        NaughtPlayerPresentation.ApplyUltPlayerProjection(
            ref drawInfo,
            mountedCenter,
            playerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            widthScale,
            squashY,
            stretchDir2D,
            stretchAmount,
            leanShear,
            bodyTilt
        );

    internal static void ApplyVoidPhasingTint(ref PlayerDrawSet drawInfo, int voidPhasingTimer) =>
        NaughtPlayerPresentation.ApplyVoidPhasingTint(ref drawInfo, voidPhasingTimer);

    internal static void SyncLocalBuffMirrors(
        Player player,
        bool timeStopFrozen,
        int voidPhasingCooldown,
        bool emancipatorActive,
        int emancipatorCritBuffTimer,
        bool siphonActive,
        int siphonMoveSpeedTimer,
        bool stillWaterActive
    )
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        bool alive = player.active && !player.dead && !player.ghost;

        int rainleafTicks = 0;
        if (voidPhasingCooldown > 0)
            rainleafTicks = timeStopFrozen ? Math.Max(2, voidPhasingCooldown) : voidPhasingCooldown;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<RainleafCooldownBuff>(),
            alive && rainleafTicks > 0,
            rainleafTicks
        );

        int emancipatorTicks = emancipatorActive ? Math.Max(2, emancipatorCritBuffTimer) : 0;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<EmancipatorWillBuff>(),
            alive && emancipatorTicks > 0,
            emancipatorTicks
        );

        int siphonTicks = siphonActive ? Math.Max(2, siphonMoveSpeedTimer) : 0;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<SiphonHasteBuff>(),
            alive && siphonTicks > 0,
            siphonTicks
        );

        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<StillWaterFocusBuff>(),
            alive && stillWaterActive,
            2
        );
    }

    internal void UpdateAmbientEffects(
        Player player,
        bool timeStopFrozen,
        bool isInUltimate,
        bool hasRainleafPhasing,
        int voidPhasingTimer,
        int voidPhasingCooldown,
        bool stillWaterReady,
        bool hasEmancipatorWill,
        int emancipatorCritBuffTimer,
        bool hasDepartedSiphon,
        int siphonMoveSpeedTimer,
        bool hasFleetingStep,
        int fleetingStepSlowTimer
    )
    {
        if (
            Main.netMode == NetmodeID.MultiplayerClient
            && prevVoidPhasingTimer == 0
            && voidPhasingTimer > 0
        )
            NaughtPlayerPresentation.SpawnVoidPhasingBurst(player.whoAmI, player.MountedCenter);
        prevVoidPhasingTimer = voidPhasingTimer;

        if (voidPhasingTimer > 0 && voidPhasingTimer % 4 == 0)
            NaughtPlayerPresentation.SpawnVoidPhasingSpark(
                player.whoAmI,
                player.MountedCenter,
                player.velocity
            );

        bool isLocal = player.whoAmI == Main.myPlayer;
        if (
            isLocal
            && prevVoidPhasingCooldown > 0
            && voidPhasingCooldown == 0
            && hasRainleafPhasing
        )
            NaughtPlayerPresentation.PlayRainleafReadySound(player.Center);
        prevVoidPhasingCooldown = voidPhasingCooldown;

        if (
            isLocal
            && !prevStillWaterReady
            && stillWaterReady
            && !isInUltimate
            && player.active
            && !player.dead
            && !player.ghost
        )
            NaughtPlayerPresentation.SpawnStillWaterReadyFx(
                player.whoAmI,
                player.Center,
                player.MountedCenter
            );
        prevStillWaterReady = stillWaterReady;

        if (!isLocal || !player.active || player.dead || player.ghost || timeStopFrozen)
            return;

        NaughtPlayerPresentation.SpawnLocalCharmAmbientParticles(
            player.whoAmI,
            player.MountedCenter,
            player.velocity,
            isInUltimate,
            hasEmancipatorWill,
            emancipatorCritBuffTimer,
            hasDepartedSiphon,
            siphonMoveSpeedTimer,
            hasFleetingStep,
            fleetingStepSlowTimer
        );
    }
}
