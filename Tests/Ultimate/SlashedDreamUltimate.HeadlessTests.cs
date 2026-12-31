using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static void RunCastIsolationTests()
    {
        int mode = Main.netMode;
        bool dedicated = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = false;
            var ultimate = (SlashedDreamUltimate)
                new SlashedDreamUltimate().NewInstance(new Projectile { owner = Main.maxPlayers });
            ultimate.CastId = 11;
            NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 11 });
            NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 12 });
            NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 0 });
            ultimate.OnKill(0);
            if (
                NihilityDismember.Actors.Count != 2
                || NihilityDismember.Actors.Exists(actor => actor.CastId == 11)
                || !NihilityDismember.Actors.Exists(actor => actor.CastId == 12)
                || !NihilityDismember.Actors.Exists(actor => actor.CastId == 0)
            )
                throw new InvalidOperationException(
                    "Ultimate cleanup affected another cast or mini-cut."
                );
        }
        finally
        {
            NihilityDismember.SnapBackAll();
            Main.netMode = mode;
            Main.dedServ = dedicated;
        }
    }

    private static void VerifyMissingOwnerSwingRetirement(Projectile projectile)
    {
        var swing = (NaughtHeldSwing)new NaughtHeldSwing().NewInstance(projectile);
        foreach (bool dedicated in new[] { true, false })
        {
            Main.dedServ = dedicated;
            swing.ActiveSlashes.Add(new NaughtHeldSwingActiveSlash());
            swing.OnKill(0);
            if (swing.ActiveSlashes.Count != 0)
                throw new InvalidOperationException(
                    "Missing-caster held swing retained active slashes."
                );
        }
    }

    internal static void RunMissingOwnerRetirementTests()
    {
        int mode = Main.netMode;
        bool server = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            var projectile = new Projectile { owner = Main.maxPlayers };
            var ultimate = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(projectile);
            if (ultimate.Owner != null)
                throw new InvalidOperationException("Retirement admitted a dummy caster.");
            ultimate.timeline.SeedPendingStrikesForTest();
            ultimate.Scene.Afterimages.Add(default);
            ultimate.Scene.BladeGhosts.Add(default);
            ultimate.Scene.WaterRipples.Add(default);
            ultimate.OnKill(0);
            if (
                ultimate.timeline.HasPendingPreemptiveStrike
                || ultimate.timeline.HasPendingStrike
                || ultimate.timeline.PreemptiveHitDone
                || ultimate.Scene.Afterimages.Count != 0
                || ultimate.Scene.BladeGhosts.Count != 0
                || ultimate.Scene.WaterRipples.Count != 0
            )
                throw new InvalidOperationException(
                    "Missing-caster retirement skipped owned cleanup."
                );
            ultimate.OnKill(0);
            VerifyMissingOwnerSwingRetirement(projectile);
            VerifyReadyStanceAndWaterImpulses();
            VerifyWave2UltIsolationAndHygiene();
        }
        finally
        {
            Main.netMode = mode;
            Main.dedServ = server;
        }
    }

    private static void VerifyWave2UltIsolationAndHygiene()
    {
        VerifyFlashPulsePreservesHigherValues();
        VerifySheathGleamGravityFlip();
        VerifyWaterImpulseOwnerFilter();
        VerifyRibbonCachePruning();
        VerifyUltMusicClaimPriority();
    }

    private static void VerifyFlashPulsePreservesHigherValues()
    {
        float prevAnomaly = NihilityDomainSystem.AnomalyPulse;
        float prevFlash = NihilityDomainSystem.NegativeFlash;
        try
        {
            NihilityDomainSystem.AnomalyPulse = 0.2f;
            NihilityDomainSystem.NegativeFlash = 0.1f;
            UltimateCuePresenter.ApplyDomainFlashPulse(1.0f, 1.0f);
            UltimateCuePresenter.ApplyDomainFlashPulse(0.36f, 0f);
            if (
                MathF.Abs(NihilityDomainSystem.AnomalyPulse - 1.0f) > 0.001f
                || MathF.Abs(NihilityDomainSystem.NegativeFlash - 1.0f) > 0.001f
            )
                throw new InvalidOperationException(
                    "Lower cue pulse overwrote higher AnomalyPulse/NegativeFlash."
                );
        }
        finally
        {
            NihilityDomainSystem.AnomalyPulse = prevAnomaly;
            NihilityDomainSystem.NegativeFlash = prevFlash;
        }
    }

    private static void VerifySheathGleamGravityFlip()
    {
        float rotNormal = UltimateChoreoState.ComputeSheathGleamRotation(1, 1f);
        float rotInverted = UltimateChoreoState.ComputeSheathGleamRotation(1, -1f);
        Vector2 offNormal = UltimateChoreoState.ComputeSheathMouthOffset(1, 1f, 1f);
        Vector2 offInverted = UltimateChoreoState.ComputeSheathMouthOffset(1, -1f, 1f);
        if (
            MathF.Abs(rotNormal + rotInverted) > 0.001f
            || MathF.Abs(offNormal.Y + offInverted.Y) > 0.001f
            || MathF.Abs(offNormal.X - offInverted.X) > 0.001f
        )
            throw new InvalidOperationException(
                "Sheath gleam rotation/offset did not flip symmetrically with gravDir."
            );
    }

    private static void VerifyWaterImpulseOwnerFilter()
    {
        var proj = new Projectile { active = true, owner = 3 };
        var ult = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(proj);
        ult.Scene.WaterRipples.Add(
            new UltWaterRipple3D
            {
                Center3D = new UltCoord3D(0f, WaterPlaneU, 0f),
                MaxRadius = 120f,
                Age = 4,
                MaxAge = 24,
                Opacity = 0.8f,
            }
        );
        ult.SyncScene();
        Span<Vector4> output = stackalloc Vector4[UltWaterImpulse.MaxImpulses];
        int denied = UltWaterImpulse.PackActive(
            [ult.Scene],
            new Vector2(1920f, 1080f),
            Matrix.Identity,
            output,
            static slot => slot == 0
        );
        int allowed = UltWaterImpulse.PackActive(
            [ult.Scene],
            new Vector2(1920f, 1080f),
            Matrix.Identity,
            output,
            static slot => slot == 3
        );
        if (denied != 0 || allowed != 1)
            throw new InvalidOperationException(
                $"UltWaterImpulse owner filter failed (denied={denied}, allowed={allowed})."
            );
    }

    private static void VerifyRibbonCachePruning()
    {
        Ult3DRenderHandle.ResetSessionHealth();
        try
        {
            var proj = new Projectile
            {
                active = true,
                whoAmI = 7,
                owner = Main.maxPlayers,
            };
            var ult = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(proj);
            ult.Scene.ActiveRibbons.Add(default);
            ult.SyncScene();
            Ult3DRenderHandle.MarkRibbonCacheFrame(7, 0, 1);
            Ult3DRenderHandle.MarkRibbonCacheFrame(7, 1, 1);
            Ult3DRenderHandle.MarkRibbonCacheFrame(9, 0, 1);
            Ult3DRenderHandle.PruneInactiveRibbonCache([ult.Scene]);
            if (Ult3DRenderHandle.RibbonCacheEntryCount != 1)
                throw new InvalidOperationException(
                    $"Expected 1 retained ribbon cache entry, got {Ult3DRenderHandle.RibbonCacheEntryCount}."
                );
        }
        finally
        {
            Ult3DRenderHandle.ResetSessionHealth();
        }
    }

    private static void VerifyUltMusicClaimPriority()
    {
        int prevMyPlayer = Main.myPlayer;
        try
        {
            Main.myPlayer = 1;
            if (
                !UltMusicSystem.ShouldClaim(-1, 2)
                || UltMusicSystem.ShouldClaim(2, 3)
                || !UltMusicSystem.ShouldClaim(2, 1)
                || UltMusicSystem.ShouldClaim(1, 2)
                || !UltMusicSystem.ShouldClaim(1, 1)
            )
                throw new InvalidOperationException(
                    "UltMusicSystem claim priority failed for local vs remote owners."
                );
        }
        finally
        {
            Main.myPlayer = prevMyPlayer;
        }
    }

    private static void VerifyReadyStanceAndWaterImpulses()
    {
        var active = new UltWaterRipple3D
        {
            Center3D = new UltCoord3D(0f, WaterPlaneU, 0f),
            MaxRadius = 120f,
            Age = 4,
            MaxAge = 24,
            Opacity = 0.8f,
        };
        if (
            !UltWaterImpulse.TryPackRipple(
                active,
                new Vector2(960f, 540f),
                1,
                new Vector2(1920f, 1080f),
                Matrix.Identity,
                out Vector4 packed
            )
            || packed.Z <= 0f
            || packed.W <= 0f
        )
            throw new InvalidOperationException("Active water ripple failed to pack.");

        var expired = active with { Age = active.MaxAge };
        if (
            UltWaterImpulse.TryPackRipple(
                expired,
                new Vector2(960f, 540f),
                1,
                new Vector2(1920f, 1080f),
                Matrix.Identity,
                out _
            )
        )
            throw new InvalidOperationException("Expired water ripple should not pack.");

        var projectile = new Projectile { active = true, owner = Main.maxPlayers };
        var ultimate = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(projectile);
        for (int i = 0; i < 30; i++)
            ultimate.choreo.UpdateIdleZanshinStance(
                ultimate.OwnerSlot,
                UltCoord3D.Zero,
                ultimate.SafeFrameOrigin,
                ultimate.LockedFacingDir,
                ultimate.SlashStage
            );
        if (ultimate.Scene.WaterRipples.Count != 0)
            throw new InvalidOperationException(
                "Ready stance should not spawn repeating water ripples."
            );
    }
}
