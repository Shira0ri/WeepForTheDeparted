using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Visuals.Particles;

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
        // Keep logical naughtPlayer.Player.position safely anchored at ultStartPos (zero tile clipping)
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

        // Keep player well-lit in dark caves and Nihility Domain dimness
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

    private static bool IsValidUltimateTarget(NPC npc)
    {
        if (npc == null || !npc.active || npc.life <= 0 || npc.friendly || npc.isLikeATownNPC)
            return false;

        if (npc.type == NPCID.TargetDummy)
            return true;

        if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.realLife >= 0)
            return true;

        return npc.CanBeChasedBy();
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
            if (IsValidUltimateTarget(target))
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
                IsValidUltimateTarget(cached)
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
        ScreenBreakFinisherSystem.Cancel(ownerSlot);
        hasPendingPreemptiveStrike = false;
        hasPendingStrike = false;
        preemptiveHitDone = false;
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
            {
                np.ThunderCoreBuffTimer = WeepBalance.Active.ThunderCoreBuffTicks;
            }

            if (Main.netMode == NetmodeID.Server)
                Publish(ended: true, casterOverride: np);
            if (WeepNet.Authority)
                DomainNet.EndUlt(np, IsPartialDomain, interruptedBeforeClick: !sheathDamageDone);
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDomainSystem.TargetMusicSilence = 0f;
        DismemberNet.EndCast(ownerSlot, CastId);
        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDismember.ReassembleFactor = 0f;
        pendingResurgeHits.Clear();
        Afterimages.Clear();
        BladeGhosts.Clear();
        WaterRipples.Clear();
        ActiveRibbons.Clear();
        ActiveSeams.Clear();
        ActiveGleams.Clear();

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
                if (!Main.dedServ && Owner.whoAmI == Main.myPlayer)
                {
                    SoundEngine.PlaySound(
                        SoundID.Run with
                        {
                            Pitch = 0.35f,
                            Volume = 0.7f,
                        },
                        Owner.Center
                    );
                    for (int i = 0; i < 10; i++)
                    {
                        float ang = MathHelper.TwoPi * i / 10f;
                        Vector2 dir = ang.ToRotationVector2();
                        WeepParticles.SpawnNaught<VoidSparkPrt>(
                            CasterProjectile.Slot(Projectile),
                            Owner.MountedCenter + dir * 8f,
                            dir * 3.5f,
                            new Color(255, 80, 120),
                            0.75f
                        );
                    }
                }
            }
        }
    }
}
