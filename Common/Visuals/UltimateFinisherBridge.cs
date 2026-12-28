using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals.Dismember;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateFinisherBridge
{
    internal static void ApplyDomainFlashPulse(float anomalyPulse, float negativeFlash)
    {
        NihilityDomainSystem.AnomalyPulse = MathF.Max(
            NihilityDomainSystem.AnomalyPulse,
            anomalyPulse
        );
        NihilityDomainSystem.NegativeFlash = MathF.Max(
            NihilityDomainSystem.NegativeFlash,
            negativeFlash
        );
    }

    internal static void SetSinglePlayerMusicSilence(float value)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDomainSystem.TargetMusicSilence = value;
    }

    internal static void ResetSinglePlayerDismemberReassemble()
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDismember.ReassembleFactor = 0f;
    }

    internal static void StartUltMusic(int ownerSlot, uint castId)
    {
        if (!Main.dedServ)
            UltMusicSystem.StartOrClaim(ownerSlot, castId);
    }

    internal static void StopUltMusic(int ownerSlot, uint castId) =>
        UltMusicSystem.StopForOwner(ownerSlot, castId);

    internal static void UpdateUltMusic(
        int ownerSlot,
        uint castId,
        bool isSheathing,
        int fadeTicks
    ) => UltMusicSystem.Update(ownerSlot, castId, isSheathing, fadeTicks);

    internal static bool ShouldCreateRainbladeFlower(ushort target) =>
        RainbladeFlowerSystem.ShouldCreate(target);

    internal static void SpawnRainbladeFlower(
        byte variant,
        int owner,
        Vector2 position,
        ushort target,
        uint generation,
        Vector2 impactSize,
        float angle,
        float durationScale
    ) =>
        RainbladeFlowerSystem.SpawnFromRainbladeImpact(
            variant,
            owner,
            position,
            target,
            generation,
            impactSize,
            angle,
            durationScale
        );

    internal static bool IsClassicSheathEnabled() =>
        ScreenBreakFinisherSystem.IsClassicSheathEnabled();

    internal static bool IsFinisherPresentingFor(int owner) =>
        ScreenBreakFinisherSystem.IsPresentingFor(owner);

    internal static bool IsFinisherCrimsonOpaqueFor(int owner) =>
        ScreenBreakFinisherSystem.IsCrimsonOpaqueFor(owner);

    internal static void BeginFinisherFracture(
        int owner,
        Vector2 position,
        ushort target,
        uint generation,
        int facingDir
    ) => ScreenBreakFinisherSystem.BeginFracture(owner, position, target, generation, facingDir);

    internal static void UpdateFinisherProgress(
        int owner,
        float progress,
        Vector2 focal,
        bool isFastUltimate
    ) => ScreenBreakFinisherSystem.UpdateProgress(owner, progress, focal, isFastUltimate);

    internal static void TriggerFinisherDetonation(int owner, Vector2 focal) =>
        ScreenBreakFinisherSystem.TriggerDetonation(owner, focal);

    internal static void CancelFinisher(int owner) => ScreenBreakFinisherSystem.Cancel(owner);

    internal static float GetSeamAngle(int facingDir) =>
        ScreenBreakFinisherSystem.GetSeamAngle(facingDir);

    internal static Vector2 GetEpicenterScreenPos(Vector2 screenSize, int facingDir) =>
        ScreenBreakFinisherSystem.GetEpicenterScreenPos(screenSize, facingDir);

    internal static Matrix ResolveResurgeViewTransform(
        float? appliedZoom,
        Vector2 screenSize,
        out float zoom
    )
    {
        Matrix viewTransform = Main.dedServ
            ? Matrix.Identity
            : ScreenBreakFinisherSystem.AdjustViewTransformZoom(
                Main.GameViewMatrix?.TransformationMatrix ?? Matrix.Identity,
                screenSize,
                appliedZoom ?? 1f,
                1.00f
            );
        float scaleX = MathF.Abs(viewTransform.M11);
        zoom =
            !Main.dedServ && scaleX > 0.1f && float.IsFinite(scaleX) ? MathF.Max(scaleX, 0.5f) : 1f;
        return viewTransform;
    }

    internal static (Vector2 SeamCenter, float SeamAngle) GetResurgeSeamWorld(
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        int facingDir,
        Vector2 fallbackWorld
    ) =>
        ScreenBreakFinisherSystem.GetResurgeSeamWorld(
            screenOrigin,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );

    internal static (
        Vector2 WindupWorld,
        Vector2 FlashEndWorld,
        Vector2 FinalSettleWorld,
        Vector2 EpicenterWorld,
        float WorldSeamAngle
    ) ComputeResurgeSeamPointsForViewport(
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        int facingDir,
        Vector2 fallbackWorld
    )
    {
        var (epicenterWorld, worldSeamAngle) = ScreenBreakFinisherSystem.GetResurgeSeamWorld(
            screenOrigin,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );
        Vector2 windupWorld = ScreenBreakFinisherSystem.ScreenPosToWorld(
            ScreenBreakFinisherSystem.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeWindupArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        Vector2 flashEndWorld = ScreenBreakFinisherSystem.ScreenPosToWorld(
            ScreenBreakFinisherSystem.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeOvershootArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        Vector2 finalSettleWorld = ScreenBreakFinisherSystem.ScreenPosToWorld(
            ScreenBreakFinisherSystem.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeHoldArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        return (windupWorld, flashEndWorld, finalSettleWorld, epicenterWorld, worldSeamAngle);
    }
}
