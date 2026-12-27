using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Projectiles.Charms;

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
        hitstopFrames = ScaleUltTicks(5, minTicks: 0);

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

        var (seamCenter, seamAngle) = Main.dedServ
            ? (anchorWorld, ScreenBreakFinisherSystem.GetSeamAngle(LockedFacingDir))
            : ScreenBreakFinisherSystem.GetResurgeSeamWorld(
                screenOrigin,
                screenSize,
                viewTransform,
                LockedFacingDir,
                anchorWorld
            );
        Vector2 cleaveCenter = anchorWorld;
        BeginSinglePlayerFracture(cleaveCenter, primaryTarget);
        SendImpact(
            WeepCueId.UltResurge,
            EncodeResurgeFacingVariant(LockedFacingDir),
            cleaveCenter,
            primaryTarget
        );

        EmitResurgeSeam(seamCenter, seamAngle, zoom);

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
        {
            RefundResurgeDream(naughtPlayer, profile);
        }
    }

    private void EmitResurgeSeam(Vector2 seamCenter, float seamAngle, float zoom)
    {
        bool persistSeam = ScreenBreakFinisherSystem.IsClassicSheathEnabled();
        float safeZoom = MathF.Max(zoom, 0.5f);
        ActiveSeams.Add(
            new UltCleaveSeam3D
            {
                WorldCenter = seamCenter,
                Angle = seamAngle,
                HalfLength = MathF.Max(Main.screenWidth, 960) * 0.95f / safeZoom,
                HalfWidth = 52f / safeZoom,
                Seed = 0.91f,
                Age = 0,
                MaxAge = persistSeam ? 240 : 32,
                PersistUntilSnap = persistSeam,
            }
        );

        SpawnImpactVisuals(CasterProjectile.Slot(Projectile), seamCenter, true);
    }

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
            if (IsValidUltimateTarget(target))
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
                    {
                        knotNPC.ClearCrimsonKnot();
                    }

                    totalKnotsDetonatedInUlt += remainingKnots;
                    if (remainingKnots > 0 && naughtPlayer != null)
                    {
                        TryTriggerDepartedSiphon(naughtPlayer, target.Center, remainingKnots);
                    }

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
        float resurgeBaseMult = hasE5 ? profile.E5ResurgeBaseMult : profile.ResurgeBaseMult;
        float resurgeKnotMult = hasE5 ? profile.E5ResurgeKnotMult : profile.ResurgeKnotMult;
        float resurgeKarmaScale = hasKarma ? profile.KarmaSeverResurgeBonusMult : 1f;
        int resurgeDamage = (int)(
            (baseDamage * resurgeBaseMult + remainingKnots * baseDamage * resurgeKnotMult)
            * resurgeKarmaScale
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

        for (int d = 0; !Main.dedServ && d < 25; d++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(8f, 8f);
            var dust = DomainWater.SpawnReflectedDust(
                CasterProjectile.Slot(Projectile),
                target.Center,
                DustID.CrimsonTorch,
                vel,
                100,
                default,
                1.8f
            );
            dust.noGravity = true;
        }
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
