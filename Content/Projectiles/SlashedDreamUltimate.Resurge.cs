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
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void ExecuteStygianResurge(float resurgeAngle)
    {
        if (Owner == null)
            return;

        var uniqueKnotRoots = new HashSet<int>();
        var cutRoots = new HashSet<int>();
        if (Main.netMode == NetmodeID.SinglePlayer)
            Cue(10);

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            naughtPlayer.AddUltCameraRecoil(new Vector2(-24f, -4f));
            naughtPlayer.PunchUltCameraZoom(-0.56f, -0.014f);
        }

        NihilityDomainSystem.NegativeFlash = 1.0f;
        NihilityDomainSystem.AnomalyPulse = 1.0f;
        hitstopFrames = ScaleUltTicks(5, minTicks: 0);

        NPC? primaryTarget = FindPrimaryTarget();
        Vector2 lockedCenter;
        if (Main.netMode != NetmodeID.SinglePlayer)
            lockedCenter = UltOrigin + new Vector2(LockedFacingDir * 160f, 0f);
        else if (naughtPlayer != null && naughtPlayer.UltCameraLocked)
            lockedCenter =
                naughtPlayer.UltLockedScreenPos
                + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        else
            lockedCenter =
                Main.screenPosition
                + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 cleaveCenter = primaryTarget != null ? primaryTarget.Center : lockedCenter;
        BeginSinglePlayerFracture(cleaveCenter, primaryTarget);
        SendImpact(10, 0, cleaveCenter, primaryTarget);

        EmitResurgeSeam(lockedCenter, MathHelper.ToRadians(-11.5f));

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0
                ? Projectile.damage
                : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);

        QueueResurgeTargets(
            naughtPlayer,
            profile,
            baseDamage,
            uniqueKnotRoots,
            cutRoots,
            resurgeAngle
        );

        if (naughtPlayer != null)
        {
            RefundResurgeDream(naughtPlayer, profile);
        }
    }

    private void EmitResurgeSeam(Vector2 seamCenter, float seamAngle)
    {
        bool persistSeam = ScreenBreakFinisherSystem.IsClassicSheathEnabled();
        // Monumental diagonal screen-splitting cleave centered on screen, handing off into Pre-Snap 2
        ActiveSeams.Add(
            new UltCleaveSeam3D
            {
                WorldCenter = seamCenter,
                Angle = seamAngle,
                HalfLength = Main.screenWidth * 0.95f,
                HalfWidth = 52f,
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
                DetonatedKnots = remainingKnots,
            }
        );

        if (
            naughtPlayer != null
            && (Main.netMode == NetmodeID.SinglePlayer || cutRoots.Add(root.whoAmI))
        )
            DismemberNet.TriggerGroup(naughtPlayer, CastId, target, resurgeAngle, 280, 2);

        for (int d = 0; !Main.dedServ && d < 25; d++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(8f, 8f);
            var dust = NaughtDustReflection.Spawn(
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
