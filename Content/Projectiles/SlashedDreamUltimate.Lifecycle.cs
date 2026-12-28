using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;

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

    public NPC? FindPrimaryTarget()
    {
        if (Owner == null)
            return null;

        NPC? bestTarget = null;
        int highestPriority = -1;
        int highestKnots = -1;
        int highestHp = -1;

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
                    int knots = knotNPC != null ? knotNPC.CrimsonKnotStacks : 0;
                    bool isBoss =
                        target.boss
                        || NPCID.Sets.ShouldBeCountedAsBoss[target.type]
                        || (
                            target.realLife >= 0
                            && target.realLife < Main.maxNPCs
                            && Main.npc[target.realLife].boss
                        );
                    int priority = isBoss ? 2 : 0;
                    if (!isBoss && target.type != NPCID.TargetDummy)
                        priority = 1;

                    if (
                        priority > highestPriority
                        || (
                            priority == highestPriority
                            && (
                                knots > highestKnots
                                || (knots == highestKnots && target.life > highestHp)
                            )
                        )
                    )
                    {
                        highestPriority = priority;
                        highestKnots = knots;
                        highestHp = target.life;
                        bestTarget = target;
                    }
                }
            }
        }

        return bestTarget;
    }

    private NPC? FindPrimaryTargetForCamera()
    {
        uint tick = Main.GameUpdateCount;
        if (cachedPrimaryTargetTick == tick)
        {
            if (cachedPrimaryTargetSlot < 0 || cachedPrimaryTargetSlot >= Main.maxNPCs)
                return null;
            NPC cached = Main.npc[cachedPrimaryTargetSlot];
            if (
                UltimateStrikePlanner.IsValidUltimateTarget(cached)
                && cached.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
                    == cachedPrimaryTargetGen
            )
                return cached;
        }

        NPC? target = FindPrimaryTarget();
        cachedPrimaryTargetTick = tick;
        if (target != null)
        {
            cachedPrimaryTargetSlot = target.whoAmI;
            cachedPrimaryTargetGen = target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
        }
        else
        {
            cachedPrimaryTargetSlot = -1;
            cachedPrimaryTargetGen = 0;
        }
        return target;
    }

    public override void OnKill(int timeLeft)
    {
        int ownerSlot = OwnerSlot;
        UltimateFinisherBridge.CancelFinisher(ownerSlot);
        timeline.ClearPendingStrikes();
        hiddenCameraReleased = false;
        StopUltMusic();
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
                np.ThunderCoreBuffTimer = WeepBalance.Active.ThunderCoreBuffTicks;

            if (Main.netMode == NetmodeID.Server)
                Publish(ended: true, casterOverride: np);
            if (WeepNet.Authority)
                DomainNet.EndUlt(np, IsPartialDomain, interruptedBeforeClick: !sheathDamageDone);
        }

        UltimateFinisherBridge.SetSinglePlayerMusicSilence(0f);
        DismemberNet.EndCast(ownerSlot, CastId);
        UltimateFinisherBridge.ResetSinglePlayerDismemberReassemble();
        pendingResurgeHits.Clear();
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
            && totalKnotsDetonatedInUlt > 0
        )
        {
            var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
            if (naughtPlayer != null && naughtPlayer.HasDepartedSiphon)
            {
                naughtPlayer.SiphonMoveSpeedTimer = WeepBalance.SiphonMoveSpeedTicks;
                if (Owner.whoAmI == Main.myPlayer)
                {
                    UltimateVfxPresenter.SpawnSiphonHasteFeedback(
                        CasterProjectile.Slot(Projectile),
                        Owner.Center,
                        Owner.MountedCenter
                    );
                }
            }
        }
    }
}
