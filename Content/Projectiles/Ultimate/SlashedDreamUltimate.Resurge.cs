using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void ExecuteStygianResurge(float resurgeAngle)
    {
        if (Owner == null)
            return;

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        var ctx = new UltimateFinaleExecutor.ResurgeContext(
            OwnerSlot: CasterProjectile.Slot(Projectile),
            OwnerMountedCenter: Owner.MountedCenter,
            IsLocalOwner: Owner.whoAmI == Main.myPlayer,
            SafeFrameOrigin: SafeFrameOrigin,
            LockedFacingDir: LockedFacingDir,
            ProjectileDamage: Projectile.damage,
            AbilityDamage: naughtPlayer.GetNaughtAbilityDamage(),
            HasEidolon5: NaughtPlayer.HasEidolon5,
            HasKarmaSever: naughtPlayer.HasKarmaSever,
            HiddenCameraReleased: hiddenCameraReleased,
            OverflowDream: naughtPlayer.OverflowDream,
            HasEmancipatorWill: naughtPlayer.HasEmancipatorWill,
            OwnerPlayer: naughtPlayer.Player
        );
        var host = BuildResurgeHost(naughtPlayer);
        finaleExecutor.ExecuteStygianResurge(
            in ctx,
            in host,
            ref resurgeAnchorWorld,
            ref resurgeAnchorInitialized,
            ref resurgeAnchorLocked,
            resurgeAngle
        );
    }

    private UltimateFinaleExecutor.ResurgeHost BuildResurgeHost(NaughtPlayer naughtPlayer) =>
        new(
            FindPrimaryTarget: FindPrimaryTarget,
            EmitResurgeCue: () => Cue(WeepCueId.UltResurge),
            SendResurgeImpact: (variant, pos, target) =>
                SendImpact(WeepCueId.UltResurge, variant, pos, target),
            ApplyDomainFlashPulse: ApplyDomainFlashPulse,
            ApplyHitstop: ticks => timeline.ApplyHitstop(ticks, minTicks: 0),
            ResolveViewTransform: screenSize =>
            {
                Matrix vt = ResolveResurgeViewTransform(naughtPlayer, screenSize, out float zoom);
                return (vt, zoom);
            },
            HoldCameraAt: screenOrigin =>
                naughtPlayer.HoldUltCameraAt(screenOrigin, zoom: 1.00f, vignette: 0.52f),
            SetFinisherFocal: focal => cuePresenter.FinisherFocal = focal,
            PresentAuthorityResurge: PresentAuthorityResurgeImpact,
            ResolveKnot: ResolveKnotInfo,
            ClearKnots: root => root.GetGlobalNPC<CrimsonKnotGlobalNpc>().ClearCrimsonKnot(),
            GetSpawnGeneration: target =>
                target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration,
            TriggerSiphon: (center, knots) => TryTriggerDepartedSiphon(naughtPlayer, center, knots),
            TriggerDismember: (target, angle, duration, slices) =>
                DismemberNet.TriggerGroup(naughtPlayer, CastId, target, angle, duration, slices),
            SpawnTargetDust: targetCenter =>
                UltimateCuePresenter.SpawnResurgeTargetDust(
                    CasterProjectile.Slot(Projectile),
                    targetCenter
                ),
            SetSlashedDream: refunded =>
                naughtPlayer.SlashedDream =
                    refunded == int.MaxValue ? NaughtPlayer.MaxSlashedDream : refunded,
            ClearOverflowDream: () => naughtPlayer.OverflowDream = 0,
            AddSlashedDream: naughtPlayer.AddSlashedDream
        );

    private void PresentAuthorityResurgeImpact(
        Vector2 cleaveCenter,
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        float zoom,
        NPC? primaryTarget,
        bool beginSinglePlayerFracture
    ) =>
        UltimateCuePresenter.PresentAuthorityResurgeImpact(
            Scene,
            CasterProjectile.Slot(Projectile),
            cleaveCenter,
            screenOrigin,
            screenSize,
            viewTransform,
            zoom,
            primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI,
            primaryTarget?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
            LockedFacingDir,
            beginSinglePlayerFracture
        );
}
