using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    internal static void ApplyUltInvulnerability(Player player)
    {
        player.immune = true;
        player.immuneTime = Math.Max(player.immuneTime, 2);
        player.immuneAlpha = 0;
        player.immuneNoBlink = true;
    }

    private void LockCaster(NaughtPlayer naughtPlayer)
    {
        naughtPlayer.Player.position = freezePosition;
        naughtPlayer.Player.velocity = Vector2.Zero;
        naughtPlayer.Player.gravity = 0f;
        naughtPlayer.Player.gfxOffY = 0f;
        naughtPlayer.Player.fallStart = (int)(naughtPlayer.Player.position.Y / 16f);
        ApplyUltInvulnerability(naughtPlayer.Player);
        naughtPlayer.Player.itemAnimation = 2;
        naughtPlayer.Player.itemTime = 2;
        Projectile.Center = UltOrigin;

        if (!Main.dedServ)
        {
            naughtPlayer.IsUltVisualActive = DomainNet.CanPresent(naughtPlayer.Player);
            naughtPlayer.ActiveUltProjIndex = Projectile.whoAmI;
        }

        naughtPlayer.Player.heldProj = Projectile.whoAmI;
        if (!Main.dedServ)
            Lighting.AddLight(
                (int)(naughtPlayer.Player.position.X + naughtPlayer.Player.width * 0.5f) / 16,
                (int)(naughtPlayer.Player.position.Y + naughtPlayer.Player.height * 0.5f) / 16,
                0.95f,
                1.0f,
                1.0f
            );
    }

    private int ResolveInitialFacingDir(Player owner)
    {
        NPC? primary = FindPrimaryTarget();
        if (primary != null)
        {
            float dx = primary.Center.X - owner.MountedCenter.X;
            if (Math.Abs(dx) > 4f)
                return dx >= 0f ? 1 : -1;
        }

        if (WeepNet.Authority)
        {
            float dx = owner.GetModPlayer<NaughtPlayer>().AimWorld.X - owner.MountedCenter.X;
            if (Math.Abs(dx) > 4f)
                return dx >= 0f ? 1 : -1;
        }

        return owner.direction >= 0 ? 1 : -1;
    }

    public NPC? FindPrimaryTarget() =>
        Owner == null
            ? null
            : UltimateRainbladeExecutor.FindPrimaryTarget(Owner.MountedCenter, ResolveKnotInfo);

    private NPC? FindPrimaryTargetForCamera()
    {
        uint tick = Main.GameUpdateCount;
        if (
            cameraDirector.TryGetCachedPrimaryTarget(tick, out NPC? cached, out uint expectedGen)
            && (
                cached == null
                || (
                    UltimateStrikePlanner.IsValidUltimateTarget(cached)
                    && cached.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == expectedGen
                )
            )
        )
            return cached;

        NPC? target = FindPrimaryTarget();
        cameraDirector.CachePrimaryTarget(
            tick,
            target != null ? target.whoAmI : -1,
            target != null ? target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration : 0u
        );
        return target;
    }

    public override void OnKill(int timeLeft)
    {
        int ownerSlot = OwnerSlot;
        timeline.ClearPendingStrikes();
        cameraDirector.HiddenCameraReleased = false;
        NihilityTimeStopSystem.Exit("SlashedDreamUltimate");

        Player? slotPlayer = Owner
            ?? ((uint)ownerSlot < Main.maxPlayers ? Main.player[ownerSlot] : null);
        uint expectedSession = CasterProjectile.Session(Projectile);
        if (
            slotPlayer != null
            && slotPlayer.TryGetModPlayer<NaughtPlayer>(out var np)
            && (
                Owner != null
                || Main.netMode == NetmodeID.SinglePlayer
                || (expectedSession != 0 && np.MatchesActiveSession(expectedSession))
            )
        )
        {
            if (WeepNet.Authority)
                np.StartUltimateRecastCooldown();
            bool immediateCam = !slotPlayer.active || slotPlayer.dead || slotPlayer.ghost;
            np.ResetUltVisualAndCameraState(immediateCamera: immediateCam);

            if (
                WeepNet.Authority
                && slotPlayer.active
                && !slotPlayer.dead
                && sheathDamageDone
                && NaughtPlayer.HasThunderCore
            )
                np.ThunderCoreBuffTimer = UltimateRainbladeExecutor.ThunderCoreBuffTicks;

            if (Main.netMode == NetmodeID.Server)
                Publish(ended: true, casterOverride: np);
            if (WeepNet.Authority)
                DomainNet.EndUlt(np, IsPartialDomain, interruptedBeforeClick: !sheathDamageDone);
        }

        DismemberNet.EndCast(ownerSlot, CastId);
        UltimateCuePresenter.EndPresentation(ownerSlot, CastId);
        finaleExecutor.ClearPendingHits();
        Scene.Clear();

        ApplyPostUltimateSiphonHaste();
    }

    private void ApplyPostUltimateSiphonHaste()
    {
        if (
            WeepNet.Authority
            && Owner != null
            && Owner.active
            && !Owner.dead
            && !Owner.ghost
            && finaleExecutor.TotalKnotsDetonatedInUlt > 0
        )
        {
            var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
            if (naughtPlayer.HasDepartedSiphon)
            {
                naughtPlayer.SiphonMoveSpeedTimer = UltimateRainbladeExecutor.SiphonMoveSpeedTicks;
                if (Owner.whoAmI == Main.myPlayer)
                {
                    UltimateCuePresenter.SpawnSiphonHasteFeedback(
                        CasterProjectile.Slot(Projectile),
                        Owner.Center,
                        Owner.MountedCenter
                    );
                }
            }
        }
    }
}
