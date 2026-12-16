using System;
using System.Collections.Generic;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Systems;

public sealed partial class SpatialPortalSystem : ModSystem
{
    private static readonly SpatialPortalPool[] Pools = new SpatialPortalPool[Main.maxPlayers];
    private static readonly SpatialPortalPool.EchoQueue[] EchoQueues =
        new SpatialPortalPool.EchoQueue[Main.maxPlayers];
    private static readonly SpatialPortalPool.FlashRateLimiter[] FlashLimiters =
        new SpatialPortalPool.FlashRateLimiter[Main.maxPlayers];
    private static readonly List<(uint Id, SpatialPortalPool.ClearReason Reason)> RemovedScratch =
        new(12);
    private static readonly List<SpatialPortalPool.EchoOrder> ReadyEchoScratch = new(8);

    private static uint nextPortalId = 1u;

    static SpatialPortalSystem()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Pools[i] = new SpatialPortalPool(WeepBalance.SpatialPortalMaxCount);
            EchoQueues[i] = new SpatialPortalPool.EchoQueue();
            FlashLimiters[i] = new SpatialPortalPool.FlashRateLimiter(
                WeepBalance.SpatialPortalMaxBrightFlashesPerSec
            );
        }
    }

    internal static SpatialPortalPool GetPool(int ownerSlot) => Pools[ownerSlot];

    internal static bool HasAnyActivePortal()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (Pools[i].Count > 0)
                return true;
        }

        return false;
    }

    internal static void ResetAll()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Pools[i].Clear();
            EchoQueues[i].Clear();
            FlashLimiters[i].Clear();
        }

        SpatialPortalRenderSystem.ClearExitPortals();
        nextPortalId = 1u;
    }

    public override void ClearWorld() => ResetAll();

    public override void OnWorldLoad() => ResetAll();

    public override void OnWorldUnload() => ResetAll();

    public override void Unload() => ResetAll();

    public override void PostUpdateEverything()
    {
        bool authority = WeepNet.Authority;
        for (int i = 0; i < Main.maxPlayers; i++)
            UpdateOwnerSlot(i, authority);

        if (!Main.dedServ)
            SpatialPortalRenderSystem.TickExitPortals();
    }

    private static void UpdateOwnerSlot(int i, bool authority)
    {
        Player player = Main.player[i];
        SpatialPortalPool pool = Pools[i];

        if (!player.active || player.dead || player.ghost)
        {
            if (pool.Count > 0)
            {
                if (authority)
                    ClearOwnerPortals(player, SpatialPortalPool.ClearReason.LifecycleReset);
                else
                    pool.Clear();
            }

            EchoQueues[i].Clear();
            return;
        }

        if (authority && DomainNet.IsFullActive(i))
        {
            if (pool.Count > 0)
                ClearOwnerPortals(player, SpatialPortalPool.ClearReason.DomainSuppressed);
            EchoQueues[i].Clear();
            return;
        }

        if (pool.Count > 0)
            TickOwnerPool(player, pool, authority);

        if (authority && EchoQueues[i].Count > 0)
            DrainOwnerEchoes(player, EchoQueues[i]);
    }

    private static void TickOwnerPool(Player player, SpatialPortalPool pool, bool authority)
    {
        RemovedScratch.Clear();
        pool.Tick(
            player.MountedCenter,
            WeepBalance.SpatialPortalMaxDistancePx,
            authority,
            authority ? RemovedScratch : null
        );

        if (!authority || RemovedScratch.Count == 0)
            return;

        NaughtPlayer naught = player.GetModPlayer<NaughtPlayer>();
        for (int r = 0; r < RemovedScratch.Count; r++)
            BroadcastRemove(naught, RemovedScratch[r].Id);
    }

    private static void DrainOwnerEchoes(Player player, SpatialPortalPool.EchoQueue queue)
    {
        ReadyEchoScratch.Clear();
        queue.TickAndDrain(ReadyEchoScratch);
        for (int e = 0; e < ReadyEchoScratch.Count; e++)
            NaughtHeldSwing.ExecuteDelayedPortalEcho(player, ReadyEchoScratch[e]);
    }

    internal static void TrySpawnRingPortals(Player owner, int count)
    {
        if (
            !WeepNet.Authority
            || (uint)owner.whoAmI >= Main.maxPlayers
            || count <= 0
            || DomainNet.IsFullActive(owner.whoAmI)
        )
            return;

        NaughtPlayer naught = owner.GetModPlayer<NaughtPlayer>();
        SpatialPortalPool pool = Pools[owner.whoAmI];
        Vector2 origin = owner.MountedCenter;
        float halfSpan = WeepBalance.SpatialPortalHitRadiusPx * 0.45f;
        int boxSize = (int)(halfSpan * 2f);

        float minSpacingSq =
            WeepBalance.SpatialPortalMinSpacingPx * WeepBalance.SpatialPortalMinSpacingPx;

        for (int i = 0; i < count; i++)
        {
            float baseAngle = Main.rand.NextFloat(MathHelper.TwoPi);
            float radiusFrac = MathF.Sqrt(Main.rand.NextFloat());

            bool resolved = SpatialPortalPool.Geometry.TryResolveRingPosition(
                origin,
                baseAngle,
                WeepBalance.SpatialPortalMinRingPx,
                WeepBalance.SpatialPortalMaxRingPx,
                radiusFrac,
                pos =>
                    IsPortalSpawnClear(origin, pos, halfSpan, boxSize)
                    && HasMinPortalSpacing(pool, pos, minSpacingSq),
                out Vector2 pos
            );

            if (!resolved)
            {
                resolved = SpatialPortalPool.Geometry.TryResolveRingPosition(
                    origin,
                    baseAngle,
                    WeepBalance.SpatialPortalMinRingPx,
                    WeepBalance.SpatialPortalMaxRingPx,
                    radiusFrac,
                    candidate => IsPortalSpawnClear(origin, candidate, halfSpan, boxSize),
                    out pos
                );
            }

            if (!resolved)
                continue;

            CommitSpawnedPortal(owner, naught, pool, pos);
        }
    }

    private static bool HasMinPortalSpacing(
        SpatialPortalPool pool,
        Vector2 candidate,
        float minSpacingSq
    )
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (Vector2.DistanceSquared(pool[i].Position, candidate) < minSpacingSq)
                return false;
        }

        return true;
    }

    private static bool IsPortalSpawnClear(Vector2 origin, Vector2 pos, float halfSpan, int boxSize)
    {
        if (
            pos.X < 64f
            || pos.X > Main.maxTilesX * 16f - 64f
            || pos.Y < 64f
            || pos.Y > Main.maxTilesY * 16f - 64f
        )
            return false;

        return !Collision.SolidCollision(pos - new Vector2(halfSpan, halfSpan), boxSize, boxSize)
            && Collision.CanHitLine(origin, 1, 1, pos, 1, 1);
    }

    private static void CommitSpawnedPortal(
        Player owner,
        NaughtPlayer naught,
        SpatialPortalPool pool,
        Vector2 pos
    )
    {
        uint id = AllocatePortalId();
        float tearAngle = Main.rand.NextFloat(MathF.PI);
        bool evicted = pool.Spawn(
            id,
            pos,
            tearAngle,
            WeepBalance.SpatialPortalIdleTimeoutTicks,
            out uint evictedId
        );

        if (evicted)
            BroadcastRemove(naught, evictedId);

        BroadcastSpawn(naught, id, pos, tearAngle, WeepBalance.SpatialPortalIdleTimeoutTicks);
        PlaySpawnFeedback(owner, pos);
    }

    internal static bool TryCrackOpen(Player owner, uint portalId, Vector2 aimDir)
    {
        if (!WeepNet.Authority || (uint)owner.whoAmI >= Main.maxPlayers)
            return false;

        SpatialPortalPool pool = Pools[owner.whoAmI];
        if (
            !pool.TryCrackOpen(
                portalId,
                WeepBalance.SpatialPortalOpenDurationTicks,
                out Vector2 pos
            )
        )
            return false;

        NaughtPlayer naught = owner.GetModPlayer<NaughtPlayer>();
        BroadcastCrackOpen(naught, portalId, WeepBalance.SpatialPortalOpenDurationTicks);
        PlayCrackOpenFeedback(owner, pos, aimDir);
        return true;
    }

    internal static void NotifyPortalFlare(Player owner, uint portalId, Vector2 aimDir)
    {
        if ((uint)owner.whoAmI >= Main.maxPlayers)
            return;

        bool allowBright = FlashLimiters[owner.whoAmI].TryConsumeBrightFlash(WeepNet.Tick);
        Pools[owner.whoAmI].TriggerFlare(portalId, allowBright);

        if (WeepNet.Authority)
        {
            NaughtPlayer naught = owner.GetModPlayer<NaughtPlayer>();
            BroadcastFlare(naught, portalId, allowBright, aimDir);
        }

        if (!Main.dedServ && Pools[owner.whoAmI].TryGetById(portalId, out var entry))
            SpawnPortalFlareSparks(entry.Position, aimDir);
    }

    internal static void NotifyPortalStrikeFeedback(
        Player owner,
        Vector2 targetPos,
        Vector2 aimDir,
        int beat,
        bool isEcho,
        int echoIndex
    )
    {
        if (WeepNet.Authority && Main.netMode == NetmodeID.Server)
        {
            BroadcastStrikeFeedback(
                owner.GetModPlayer<NaughtPlayer>(),
                targetPos,
                aimDir,
                (byte)Math.Clamp(beat, 0, 3),
                isEcho,
                (byte)Math.Clamp(echoIndex, 0, 15)
            );
            return;
        }

        ApplyLocalStrikeFeedback(owner, targetPos, aimDir, beat, isEcho, echoIndex);
    }

    private static void ApplyLocalStrikeFeedback(
        Player owner,
        Vector2 targetPos,
        Vector2 aimDir,
        int beat,
        bool isEcho,
        int echoIndex
    )
    {
        if (Main.dedServ)
            return;

        bool isLocalOwner = owner.whoAmI == Main.myPlayer;
        if (!isEcho)
            SpatialPortalRenderSystem.TriggerExitPortal(owner, targetPos, aimDir, beat);

        PlayPortalSeverSound(targetPos, isEcho, echoIndex, isLocalOwner);
        if (!isLocalOwner)
            return;

        if (isEcho)
            NaughtHeldSwing.TriggerPortalEchoJuice(targetPos, aimDir, echoIndex);
        else
            NaughtHeldSwing.TriggerPortalPrimaryJuice(beat, targetPos, aimDir);
    }

    internal static void SpawnPortalFlareSparks(Vector2 pos, Vector2 aimDir)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 8; i++)
        {
            Vector2 dir = aimDir.RotatedBy(Main.rand.NextFloat(-0.65f, 0.65f));
            Vector2 vel = dir * Main.rand.NextFloat(2.5f, 6.2f);
            int dustType = (i & 1) == 0 ? DustID.Shadowflame : DustID.RedTorch;
            var d = Dust.NewDustPerfect(pos, dustType, vel, 60, default, 1.05f);
            d.noGravity = true;
        }
    }

    internal static void EnqueueEcho(Player owner, in SpatialPortalPool.EchoOrder order)
    {
        if (!WeepNet.Authority || (uint)owner.whoAmI >= Main.maxPlayers)
            return;

        EchoQueues[owner.whoAmI].Enqueue(order);
    }

    internal static void ClearOwnerPortals(Player owner, SpatialPortalPool.ClearReason reason)
    {
        if ((uint)owner.whoAmI >= Main.maxPlayers)
            return;

        bool hadAny = Pools[owner.whoAmI].Count > 0;
        Pools[owner.whoAmI].Clear();
        EchoQueues[owner.whoAmI].Clear();

        if (WeepNet.Authority && hadAny)
            BroadcastClearAll(owner.GetModPlayer<NaughtPlayer>());
    }

    private static uint AllocatePortalId()
    {
        uint id = nextPortalId++;
        if (id == 0u || (id & 0x8000_0000u) != 0u)
        {
            nextPortalId = 2u;
            id = 1u;
        }

        return id;
    }

    private static void PlaySpawnFeedback(Player owner, Vector2 pos)
    {
        if (Main.dedServ)
            return;

        if (owner.whoAmI == Main.myPlayer)
        {
            SoundStyle chime = SoundID.Item71 with
            {
                Volume = 0.28f,
                Pitch = 0.55f,
                PitchVariance = 0.08f,
            };
            SoundEngine.PlaySound(chime, pos);
        }

        for (int i = 0; i < 3; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(1.8f, 1.8f);
            var d = Dust.NewDustPerfect(
                pos + vel * 4f,
                DustID.Shadowflame,
                vel,
                100,
                default,
                0.95f
            );
            d.noGravity = true;
        }
    }

    private static void PlayCrackOpenFeedback(Player owner, Vector2 pos, Vector2 aimDir)
    {
        if (Main.dedServ)
            return;

        SoundStyle shatter = SoundID.Shatter with
        {
            Volume = owner.whoAmI == Main.myPlayer ? 0.58f : 0.28f,
            Pitch = 0.35f,
            PitchVariance = 0.06f,
        };
        SoundEngine.PlaySound(shatter, pos);

        for (int i = 0; i < 10; i++)
        {
            Vector2 vel =
                Main.rand.NextVector2CircularEdge(3.2f, 3.2f) * Main.rand.NextFloat(0.6f, 1.25f);
            int dustType = (i % 3) switch
            {
                0 => DustID.Shadowflame,
                1 => DustID.RedTorch,
                _ => DustID.SilverFlame,
            };
            var d = Dust.NewDustPerfect(pos, dustType, vel, 80, default, 1.05f);
            d.noGravity = true;
        }

        if (owner.whoAmI == Main.myPlayer)
        {
            ChrysosJuice.Trigger(
                ChrysosJuiceTier.Medium,
                pos,
                aimDir,
                traumaCap: WeepBalance.SpatialPortalCrackTraumaCap,
                allowZoom: false,
                hitStopOverride: WeepBalance.SpatialPortalCrackHitStopTicks
            );
        }
    }

    internal static void PlayPortalSeverSound(
        Vector2 pos,
        bool isEcho,
        int echoIndex,
        bool isLocalOwner
    )
    {
        if (Main.dedServ)
            return;

        float pitchOffset = isEcho
            ? MathF.Min(
                WeepBalance.SpatialPortalEchoMaxPitchOffset,
                echoIndex * WeepBalance.SpatialPortalEchoPitchStep
            )
            : 0f;
        float baseVol = isEcho ? 0.42f : 0.56f;
        SoundStyle sever = SoundID.Item71 with
        {
            Volume = isLocalOwner ? baseVol : baseVol * 0.45f,
            Pitch = 0.22f + pitchOffset,
            PitchVariance = 0.04f,
        };
        SoundEngine.PlaySound(sever, pos);
    }
}
