using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void ExecuteStygianResurge(float resurgeAngle)
    {
        if (Owner == null)
            return;

        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();
        if (Main.netMode == NetmodeID.SinglePlayer)
            Cue(WeepCueId.UltResurge);

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        ApplyDomainFlashPulse(1.0f, 1.0f);
        timeline.ApplyHitstop(5, minTicks: 0);

        NPC? primaryTarget = FindPrimaryTarget();
        if (!resurgeAnchorInitialized)
        {
            resurgeAnchorWorld = primaryTarget != null ? primaryTarget.Center : SafeFrameOrigin;
            resurgeAnchorInitialized = true;
        }
        else if (!resurgeAnchorLocked && primaryTarget != null)
        {
            resurgeAnchorWorld = primaryTarget.Center;
        }
        resurgeAnchorLocked = true;

        Vector2 anchorWorld = resurgeAnchorWorld;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Matrix viewTransform = ResolveResurgeViewTransform(
            naughtPlayer,
            screenSize,
            out float zoom
        );
        Vector2 screenOrigin = Main.screenPosition;
        if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            screenOrigin = ComputeResurgeFrameScreenPos(
                anchorWorld,
                LockedFacingDir,
                screenSize,
                viewTransform
            );
            if (!hiddenCameraReleased)
                naughtPlayer.HoldUltCameraAt(screenOrigin, zoom: 1.00f, vignette: 0.52f);
        }

        Vector2 cleaveCenter = anchorWorld;
        bool beginSinglePlayerFracture = Main.netMode == NetmodeID.SinglePlayer;
        if (beginSinglePlayerFracture)
            finisherFocal = cleaveCenter;
        SendImpact(
            WeepCueId.UltResurge,
            EncodeResurgeFacingVariant(LockedFacingDir),
            cleaveCenter,
            primaryTarget
        );

        PresentAuthorityResurgeImpact(
            cleaveCenter,
            screenOrigin,
            screenSize,
            viewTransform,
            zoom,
            primaryTarget,
            beginSinglePlayerFracture
        );

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0
                ? Projectile.damage
                : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);

        QueueResurgeTargets(
            naughtPlayer,
            profile,
            baseDamage,
            uniqueKnotRootsScratch,
            cutRootsScratch,
            resurgeAngle
        );
        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();

        if (naughtPlayer != null)
            RefundResurgeDream(naughtPlayer, profile);
    }

    private void PresentAuthorityResurgeImpact(
        Vector2 cleaveCenter,
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        float zoom,
        NPC? primaryTarget,
        bool beginSinglePlayerFracture
    ) =>
        UltimateFinisherBridge.PresentResurgeImpact(
            new UltimateFinisherBridge.ResurgeImpactEvent
            {
                Scene = Scene,
                OwnerSlot = CasterProjectile.Slot(Projectile),
                FocalPosition = cleaveCenter,
                ImpactPosition = cleaveCenter,
                ScreenOrigin = screenOrigin,
                ScreenSize = screenSize,
                ViewTransform = viewTransform,
                Zoom = zoom,
                SeamSeed = 0.91f,
                Target = primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI,
                TargetGeneration = primaryTarget
                    ?.GetGlobalNPC<CrimsonKnotGlobalNpc>()
                    .SpawnGeneration ?? 0,
                FacingDir = LockedFacingDir,
                BeginFracture = beginSinglePlayerFracture,
                HasViewTransform = true,
                ProjectFromViewport = true,
                UseSeamCenterForImpactVisuals = true,
            }
        );

    private void QueueResurgeTargets(
        NaughtPlayer? naughtPlayer,
        NaughtBalanceProfile profile,
        int baseDamage,
        HashSet<int> uniqueKnotRoots,
        HashSet<int> cutRoots,
        float resurgeAngle
    )
    {
        if (Owner == null)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC target = Main.npc[i];
            if (UltimateStrikePlanner.IsValidUltimateTarget(target))
            {
                float dist = Vector2.Distance(Owner.MountedCenter, target.Center);
                if (dist < 2200f)
                {
                    NPC root = CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) ?? target;
                    var knotNPC = root.GetGlobalNPC<CrimsonKnotGlobalNpc>();
                    int remainingKnots = uniqueKnotRoots.Add(root.whoAmI)
                        ? knotNPC.CrimsonKnotStacks
                        : 0;
                    if (remainingKnots > 0)
                        knotNPC.ClearCrimsonKnot();

                    totalKnotsDetonatedInUlt += remainingKnots;
                    if (remainingKnots > 0 && naughtPlayer != null)
                        TryTriggerDepartedSiphon(naughtPlayer, target.Center, remainingKnots);

                    QueueResurgeHit(
                        naughtPlayer,
                        profile,
                        baseDamage,
                        cutRoots,
                        resurgeAngle,
                        target,
                        root,
                        remainingKnots
                    );
                }
            }
        }
    }

    private void QueueResurgeHit(
        NaughtPlayer? naughtPlayer,
        NaughtBalanceProfile profile,
        int baseDamage,
        HashSet<int> cutRoots,
        float resurgeAngle,
        NPC target,
        NPC root,
        int remainingKnots
    )
    {
        bool hasE5 = naughtPlayer != null && NaughtPlayer.HasEidolon5;
        bool hasKarma = naughtPlayer != null && naughtPlayer.HasKarmaSever;
        int resurgeDamage = UltimateStrikePlanner.ComputeResurgeDamage(
            profile,
            baseDamage,
            remainingKnots,
            hasE5,
            hasKarma
        );

        pendingResurgeHits.Add(
            new PendingResurgeHit
            {
                NpcWhoAmI = target.whoAmI,
                Generation = target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration,
                Damage = resurgeDamage,
            }
        );

        if (naughtPlayer != null && cutRoots.Add(root.whoAmI))
            DismemberNet.TriggerGroup(naughtPlayer, CastId, target, resurgeAngle, 280, 2);

        UltimateVfxPresenter.SpawnResurgeTargetDust(
            CasterProjectile.Slot(Projectile),
            target.Center
        );
    }

    private void RefundResurgeDream(NaughtPlayer naughtPlayer, NaughtBalanceProfile profile)
    {
        int refundedCharges = naughtPlayer.OverflowDream;
        naughtPlayer.SlashedDream = ChrysosDebug.InfiniteUltEnergy
            ? NaughtPlayer.MaxSlashedDream
            : refundedCharges;
        naughtPlayer.OverflowDream = 0;

        if (refundedCharges > 0 && !Main.dedServ)
            SoundEngine.PlaySound(
                SoundID.Item4 with
                {
                    Pitch = 0.35f,
                    Volume = 0.85f,
                },
                naughtPlayer.Player.Center
            );

        if (naughtPlayer.HasEmancipatorWill)
        {
            int knotRefund = Math.Min(
                totalKnotsDetonatedInUlt / 3,
                profile.EmancipatorMaxDreamRefund
            );
            if (knotRefund > 0)
            {
                naughtPlayer.AddSlashedDream(knotRefund);
                if (refundedCharges == 0 && !Main.dedServ)
                    SoundEngine.PlaySound(
                        SoundID.Item4 with
                        {
                            Pitch = 0.45f,
                            Volume = 0.85f,
                        },
                        naughtPlayer.Player.Center
                    );
                if (naughtPlayer.Player.whoAmI == Main.myPlayer && !Main.dedServ)
                {
                    CombatText.NewText(
                        naughtPlayer.Player.Hitbox,
                        new Color(255, 195, 75),
                        $"+{knotRefund} Slashed Dream",
                        dramatic: true
                    );
                }
            }
        }
    }
}
