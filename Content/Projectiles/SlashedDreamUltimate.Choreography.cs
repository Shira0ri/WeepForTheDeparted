using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static float ComputeSheathGleamRotation(int facingDir, float gravDir) =>
        UltimateChoreoState.ComputeSheathGleamRotation(facingDir, gravDir);

    internal static Vector2 ComputeSheathMouthOffset(int facingDir, float gravDir, float persp) =>
        UltimateChoreoState.ComputeSheathMouthOffset(facingDir, gravDir, persp);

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
    ) =>
        UltimateFinisherBridge.ComputeResurgeSeamPointsForViewport(
            screenOrigin,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );

    internal UltCoord3D WorldPosTo3DAtZ(Vector2 worldPos, float z) =>
        UltimateChoreoState.WorldPosTo3DAtZ(worldPos, z, SafeFrameOrigin, LockedFacingDir);

    private void UpdateChoreographyAndPlayerPose()
    {
        if (Owner == null)
            return;

        float preFwd = 58f;
        Vector2 windupWorld = Vector2.Zero;
        Vector2 flashEndWorld = Vector2.Zero;
        Vector2 finalSettleWorld = Vector2.Zero;
        Vector2 epicenterWorld = Vector2.Zero;
        float worldSeamAngle = 0f;
        float ribbonZoom = 1f;

        if (Timer > UnsheathDuration && !isSheathing && isSwinging)
        {
            if (swingType == 0)
                preFwd = ResolvePreemptiveForwardOffset(58f);
            else if (swingType == 1)
                preFwd = ResolvePreemptiveForwardOffset(56f);
            else if (swingType == 3)
            {
                UpdateResurgeAnchor();
                ResolveResurgeSeamGeometry(
                    out windupWorld,
                    out flashEndWorld,
                    out finalSettleWorld,
                    out epicenterWorld,
                    out worldSeamAngle,
                    out ribbonZoom
                );
            }
        }

        var frameInput = new UltimateChoreographyEvaluator.FrameInput
        {
            OwnerSlot = CasterProjectile.Slot(Projectile),
            SafeFrameOrigin = SafeFrameOrigin,
            LockedFacingDir = LockedFacingDir,
            Timer = Timer,
            SlashStage = SlashStage,
            UnsheathDuration = UnsheathDuration,
            UnsheathWaveTick = UnsheathWaveTick,
            UnsheathCueTick = UnsheathCueTick,
            UnsheathGleamEndTick = UnsheathGleamEndTick,
            UnsheathEndGleamStartTick = UnsheathEndGleamStartTick,
            IsSwinging = isSwinging,
            SwingType = swingType,
            SwingTimer = swingTimer,
            SwingDuration = swingDuration,
            PrePhaseEndTick = prePhaseEndTick,
            CoilEndTick = coilEndTick,
            BlurEndTick = blurEndTick,
            IsSheathing = isSheathing,
            SheathTimer = sheathTimer,
            SheathSlideDuration = SheathSlideDuration,
            SheathGleamDuration = SheathGleamDuration,
            SheathSettleDuration = SheathSettleDuration,
            IsFastUltimateEnabled = IsFastUltimateEnabled,
            PreemptiveForwardOffset = preFwd,
            ResurgeWindupWorld = windupWorld,
            ResurgeFlashEndWorld = flashEndWorld,
            ResurgeFinalSettleWorld = finalSettleWorld,
            ResurgeEpicenterWorld = epicenterWorld,
            ResurgeWorldSeamAngle = worldSeamAngle,
            ResurgeRibbonZoom = ribbonZoom,
        };

        UltimateChoreographyEvaluator.UpdateFrame(
            choreo,
            Scene,
            Owner,
            in frameInput,
            out bool triggerWindupCue,
            out int katanaVariantCue
        );

        if (triggerWindupCue)
            PlayWindupSounds();
        if (katanaVariantCue >= 0)
            DispatchKatanaVariantCue(katanaVariantCue);
    }

    private void DispatchKatanaVariantCue(int variant)
    {
        if (Owner == null)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            SoundStyle sound = variant switch
            {
                0 => WeepSound.KatanaA with { Volume = 0.62f, Pitch = 0.25f },
                1 => WeepSound.KatanaB with { Volume = 0.62f, Pitch = 0.28f },
                _ => SoundID.Item29 with { Pitch = 0.65f, Volume = 0.65f },
            };
            SoundEngine.PlaySound(sound, Owner.Center);
        }
        else if (Main.netMode == NetmodeID.Server)
        {
            Cue(WeepCueId.UltKatanaVariant, (byte)variant);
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

    private void UpdateResurgeAnchor()
    {
        bool isRemoteSpectator =
            !WeepNet.Authority && Owner != null && Owner.whoAmI != Main.myPlayer;
        if (isRemoteSpectator)
        {
            if (!resurgeAnchorInitialized)
            {
                resurgeAnchorWorld = SafeFrameOrigin;
                resurgeAnchorInitialized = true;
            }
            return;
        }

        if (!resurgeAnchorInitialized)
        {
            NPC? initial = FindPrimaryTarget();
            resurgeAnchorWorld = initial != null ? initial.Center : SafeFrameOrigin;
            resurgeAnchorInitialized = true;
        }

        if (!resurgeAnchorLocked)
        {
            NPC? primary = FindPrimaryTarget();
            if (primary != null)
                resurgeAnchorWorld = primary.Center;
            if (WeepNet.Authority && swingTimer >= coilEndTick)
                resurgeAnchorLocked = true;
        }
    }

    private void ResolveResurgeSeamGeometry(
        out Vector2 windupWorld,
        out Vector2 flashEndWorld,
        out Vector2 finalSettleWorld,
        out Vector2 epicenterWorld,
        out float worldSeamAngle,
        out float ribbonZoom
    )
    {
        Vector2 anchor = resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin;
        bool isLocalOwner = Owner != null && Owner.whoAmI == Main.myPlayer;
        bool projectFromViewport =
            !Main.dedServ
            && Main.screenWidth > 0
            && Main.screenHeight > 0
            && (
                isLocalOwner
                || (Owner != null && UltimateFinisherBridge.IsFinisherPresentingFor(Owner.whoAmI))
            );
        if (!projectFromViewport)
        {
            (windupWorld, flashEndWorld, finalSettleWorld, epicenterWorld, worldSeamAngle) =
                UltimateChoreographyEvaluator.ComputeFallbackResurgeSeamGeometry(
                    anchor,
                    LockedFacingDir
                );
            ribbonZoom = 1f;
            return;
        }

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        NaughtPlayer? np = isLocalOwner ? Owner!.GetModPlayer<NaughtPlayer>() : null;
        Matrix viewTransform = ResolveResurgeViewTransform(np, screenSize, out ribbonZoom);
        Vector2 screenOrigin =
            isLocalOwner && np != null
                ? ComputeResurgeFrameScreenPos(anchor, LockedFacingDir, screenSize, viewTransform)
                : Main.screenPosition;

        (windupWorld, flashEndWorld, finalSettleWorld, epicenterWorld, worldSeamAngle) =
            ComputeResurgeSeamPointsForViewport(
                screenOrigin,
                screenSize,
                viewTransform,
                LockedFacingDir,
                anchor
            );
    }
}
