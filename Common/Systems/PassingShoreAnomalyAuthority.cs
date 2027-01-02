using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Systems;

internal static class PassingShoreAnomalyAuthority
{
    internal enum RiteActionKind : byte
    {
        StartRite = 1,
        AbortRite = 2,
        CompleteClaim = 3,
        ReclaimMissing = 4,
    }

    internal const string TagLocked = "PassingShoreLocked";
    internal const string TagSide = "PassingShoreSide";
    internal const string TagAnchorX = "PassingShoreAnchorX";
    internal const string TagAnchorY = "PassingShoreAnchorY";
    internal const string TagClaimed = "PassingShoreClaimed";
    internal const string TagOwnerId = "PassingShoreOwnerId";
    private const string GiftContext = "PassingShoreAnomaly";

    private static bool isLocked;
    private static PassingShoreAnomalyPlacement.OceanSide lockedSide;
    private static Vector2 worldAnchor;
    private static bool isClaimed;
    private static string ownerId = string.Empty;
    private static PassingShoreAnomalyTimeline.RiteLease riteLease = PassingShoreAnomalyTimeline
        .RiteLease
        .Empty;
    private static bool worldSyncReceived;
    private static int syncRevision;

    internal static bool IsLocked => isLocked;
    internal static PassingShoreAnomalyPlacement.OceanSide LockedSide => lockedSide;
    internal static Vector2 WorldAnchor => worldAnchor;
    internal static bool IsClaimed => isClaimed;
    internal static string OwnerId => ownerId;
    internal static int ActiveRitePlayer => riteLease.ActivePlayerWhoAmI;
    internal static int SyncRevision => syncRevision;
    internal static bool WorldSyncReceived =>
        worldSyncReceived || Main.netMode != NetmodeID.MultiplayerClient;

    internal static void ResetAllState()
    {
        isLocked = false;
        lockedSide = PassingShoreAnomalyPlacement.OceanSide.None;
        worldAnchor = Vector2.Zero;
        isClaimed = false;
        ownerId = string.Empty;
        riteLease = PassingShoreAnomalyTimeline.RiteLease.Empty;
        worldSyncReceived = false;
        syncRevision = 0;
        PassingShorePresentation.Clear();
    }

    internal static void MarkLocalWorldReady()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            worldSyncReceived = true;
    }

    internal static void WriteWorldTag(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        tag[TagLocked] = (byte)(isLocked ? 1 : 0);
        tag[TagSide] = (byte)lockedSide;
        tag[TagAnchorX] = worldAnchor.X;
        tag[TagAnchorY] = worldAnchor.Y;
        tag[TagClaimed] = (byte)(isClaimed ? 1 : 0);
        tag[TagOwnerId] = ownerId;
    }

    internal static void ReadWorldTag(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ResetAllState();

        bool savedLocked = ReadFlag(tag, TagLocked);
        byte rawSide = tag.ContainsKey(TagSide) ? tag.GetByte(TagSide) : (byte)0;
        var parsedSide = rawSide
            is (byte)PassingShoreAnomalyPlacement.OceanSide.Left
                or (byte)PassingShoreAnomalyPlacement.OceanSide.Right
            ? (PassingShoreAnomalyPlacement.OceanSide)rawSide
            : PassingShoreAnomalyPlacement.OceanSide.None;

        if (!savedLocked || parsedSide == PassingShoreAnomalyPlacement.OceanSide.None)
            return;

        float ax = tag.GetFloat(TagAnchorX);
        float ay = tag.GetFloat(TagAnchorY);
        isLocked = true;
        lockedSide = parsedSide;
        worldAnchor = float.IsFinite(ax) && float.IsFinite(ay) ? new Vector2(ax, ay) : Vector2.Zero;
        isClaimed = ReadFlag(tag, TagClaimed);
        ownerId = isClaimed ? SanitizeOwnerId(tag.GetString(TagOwnerId)) : string.Empty;
    }

    internal static bool ReadFlag(TagCompound tag, string key) =>
        tag.ContainsKey(key)
        && tag.Get<object>(key) switch
        {
            bool b => b,
            byte by => by != 0,
            int i => i != 0,
            _ => false,
        };

    internal static void ValidateLoadedAnchor()
    {
        if (isLocked && Main.tile.Width > 0 && Main.maxTilesX > 0 && Main.maxTilesY > 0)
        {
            worldAnchor = PassingShoreAnomalyPlacement.ValidateAndResolveAnchor(
                worldAnchor,
                Main.maxTilesX,
                Main.maxTilesY,
                PassingShoreAnomalyPlacement.ProbeWorldTile
            );
        }

        worldSyncReceived = true;
    }

    internal static void TickWorldAuthority()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!isLocked)
            TryLockOnFirstOceanApproach();

        if (riteLease.IsActive)
            TickServerRiteLease();
    }

    internal static bool AnyBossActive()
    {
        if (Main.npc is null)
            return false;

        int limit = Math.Min(Main.maxNPCs, Main.npc.Length);
        for (int i = 0; i < limit; i++)
        {
            if (IsActiveBossNpc(Main.npc[i]))
                return true;
        }

        return false;
    }

    internal static bool IsActiveBossNpc(NPC? npc) =>
        npc is { active: true, life: > 0, lifeMax: > 5 } && ChrysosTargeting.IsBossTarget(npc);

    internal static bool TryLockAtSide(
        PassingShoreAnomalyPlacement.OceanSide side,
        int maxTilesX,
        int maxTilesY,
        double worldSurfaceTiles,
        Func<int, int, PassingShoreAnomalyPlacement.TileProbe> probe
    )
    {
        if (
            isLocked
            || side
                is not (
                    PassingShoreAnomalyPlacement.OceanSide.Left
                    or PassingShoreAnomalyPlacement.OceanSide.Right
                )
        )
            return false;

        isLocked = true;
        lockedSide = side;
        worldAnchor = PassingShoreAnomalyPlacement.ComputeAnchor(
            side,
            maxTilesX,
            maxTilesY,
            worldSurfaceTiles,
            probe
        );
        return true;
    }

    internal static void OnPlayerLeftOrDied(int playerWhoAmI)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (riteLease.IsActive && riteLease.ActivePlayerWhoAmI == playerWhoAmI)
        {
            riteLease.Release();
            BroadcastSync();
        }
    }

    internal static bool RequestRiteAction(
        RiteActionKind action,
        Player player,
        string characterGuid
    )
    {
        string sanitized = SanitizeOwnerId(characterGuid);
        if (player is not { active: true } || string.IsNullOrEmpty(sanitized))
            return false;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            WeepModRuntime.SendFramedPacket(WeepPacketType.PassingShoreRiteAction, writer =>
            {
                writer.Write((byte)action);
                writer.Write(sanitized);
            });
            return true;
        }

        return ExecuteAuthoritativeAction(action, player, sanitized, includeClientMouse: true);
    }

    internal static void ReceiveSync(BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ReadSyncPayload(reader);
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException();
        worldSyncReceived = true;
    }

    internal static void ReceiveRiteAction(BinaryReader reader, int sender)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (Main.netMode != NetmodeID.Server)
            return;

        var action = (RiteActionKind)reader.ReadByte();
        string guid = SanitizeOwnerId(reader.ReadString());
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException();

        if (
            (uint)sender >= Main.maxPlayers
            || Main.player[sender] is not { active: true } player
            || string.IsNullOrEmpty(guid)
        )
            return;

        bool accepted = ExecuteAuthoritativeAction(action, player, guid, includeClientMouse: false);
        if (
            !accepted
            && action
                is RiteActionKind.StartRite
                    or RiteActionKind.CompleteClaim
                    or RiteActionKind.ReclaimMissing
        )
            BroadcastSync(toClient: sender);
    }

    internal static void BroadcastSync(int toClient = -1)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        WeepModRuntime.SendFramedPacket(
            WeepPacketType.PassingShoreAnomalySync,
            WriteSyncPayload,
            toWho: toClient
        );
    }

    internal static void WriteSyncPayload(BinaryWriter writer)
    {
        writer.Write(isLocked);
        writer.Write((byte)lockedSide);
        writer.Write(worldAnchor.X);
        writer.Write(worldAnchor.Y);
        writer.Write(isClaimed);
        writer.Write(ownerId);
        writer.Write((short)riteLease.ActivePlayerWhoAmI);
    }

    internal static void ReadSyncPayload(BinaryReader reader)
    {
        bool locked = reader.ReadBoolean();
        byte rawSide = reader.ReadByte();
        float ax = reader.ReadSingle();
        float ay = reader.ReadSingle();
        bool claimed = reader.ReadBoolean();
        string syncedOwner = SanitizeOwnerId(reader.ReadString());
        short activePlayer = reader.ReadInt16();

        if (!float.IsFinite(ax) || !float.IsFinite(ay))
            throw new InvalidDataException();

        var parsedSide = rawSide
            is (byte)PassingShoreAnomalyPlacement.OceanSide.Left
                or (byte)PassingShoreAnomalyPlacement.OceanSide.Right
            ? (PassingShoreAnomalyPlacement.OceanSide)rawSide
            : PassingShoreAnomalyPlacement.OceanSide.None;

        isLocked = locked && parsedSide != PassingShoreAnomalyPlacement.OceanSide.None;
        lockedSide = isLocked ? parsedSide : PassingShoreAnomalyPlacement.OceanSide.None;
        worldAnchor = isLocked ? new Vector2(ax, ay) : Vector2.Zero;
        isClaimed = isLocked && claimed;
        ownerId = isClaimed ? syncedOwner : string.Empty;
        riteLease.ActivePlayerWhoAmI = activePlayer is >= 0 and < Main.maxPlayers
            ? activePlayer
            : -1;
        worldSyncReceived = true;
        syncRevision++;
    }

    internal static string SanitizeOwnerId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        string trimmed = raw.Trim();
        return trimmed.Length > PassingShoreAnomalyTuning.MaxOwnerIdLength
            ? trimmed[..PassingShoreAnomalyTuning.MaxOwnerIdLength]
            : trimmed;
    }

    private static void TryLockOnFirstOceanApproach()
    {
        if (Main.player is null || Main.tile.Width <= 0)
            return;

        int limit = Math.Min(Main.maxPlayers, Main.player.Length);
        for (int i = 0; i < limit; i++)
        {
            Player? player = Main.player[i];
            if (player is not { active: true, dead: false, ghost: false })
                continue;

            PassingShoreAnomalyPlacement.OceanSide side =
                PassingShoreAnomalyPlacement.TryDetectOuterOceanSide(
                    player.Center,
                    Main.maxTilesX,
                    Main.worldSurface
                );
            if (
                side != PassingShoreAnomalyPlacement.OceanSide.None
                && TryLockAtSide(
                    side,
                    Main.maxTilesX,
                    Main.maxTilesY,
                    Main.worldSurface,
                    PassingShoreAnomalyPlacement.ProbeWorldTile
                )
            )
            {
                BroadcastSync();
                return;
            }
        }
    }

    private static void TickServerRiteLease()
    {
        int holder = riteLease.ActivePlayerWhoAmI;
        bool valid =
            (uint)holder < Main.maxPlayers
            && Main.player[holder] is { active: true, dead: false, ghost: false } player
            && Vector2.Distance(player.Center, worldAnchor)
                <= PassingShoreAnomalyTuning.RiteAbortDistancePx;
        if (riteLease.TickAndShouldRelease(valid, AnyBossActive()))
            BroadcastSync();
    }

    private static bool ExecuteAuthoritativeAction(
        RiteActionKind action,
        Player player,
        string characterGuid,
        bool includeClientMouse
    )
    {
        if (!isLocked || player.dead || player.ghost)
            return false;

        bool bossActive = AnyBossActive();
        float distPx = Vector2.Distance(player.Center, worldAnchor);
        bool inStartRange = distPx <= PassingShoreAnomalyTuning.ServerProximityGracePx;
        bool inRiteRange = distPx <= PassingShoreAnomalyTuning.RiteAbortDistancePx;

        return action switch
        {
            RiteActionKind.StartRite => HandleStartRite(
                player,
                characterGuid,
                inStartRange,
                bossActive,
                includeClientMouse
            ),
            RiteActionKind.AbortRite => HandleAbortRite(player.whoAmI),
            RiteActionKind.CompleteClaim => HandleCompleteClaim(
                player,
                characterGuid,
                inRiteRange,
                bossActive
            ),
            RiteActionKind.ReclaimMissing => HandleReclaimMissing(
                player,
                characterGuid,
                inRiteRange,
                bossActive,
                includeClientMouse
            ),
            _ => false,
        };
    }

    private static bool HandleAbortRite(int playerWhoAmI)
    {
        if (riteLease.ActivePlayerWhoAmI != playerWhoAmI)
            return false;

        riteLease.Release();
        BroadcastSync();
        return true;
    }

    private static bool HandleStartRite(
        Player player,
        string characterGuid,
        bool inRange,
        bool bossActive,
        bool includeClientMouse
    )
    {
        if (!inRange || bossActive)
            return false;

        bool isReclaim = isClaimed;
        if (isReclaim)
        {
            PassingShoreAnomalyTimeline.Ownership own = ScanLiveOwnership(
                player,
                includeClientMouse
            );
            if (own.OwnsNaught && own.OwnsSignature)
                return false;
        }

        if (
            !riteLease.TryAcquire(
                player.whoAmI,
                characterGuid,
                isReclaim,
                isLocked,
                isClaimed,
                ownerId,
                bossActive
            )
        )
            return false;

        BroadcastSync();
        return true;
    }

    private static bool HandleCompleteClaim(
        Player player,
        string characterGuid,
        bool inRange,
        bool bossActive
    )
    {
        if (isClaimed)
            return false;

        if (
            !inRange
            || bossActive
            || !riteLease.CanComplete(player.whoAmI, characterGuid, isReclaim: false, bossActive)
        )
        {
            ReleaseLeaseIfHeldBy(player.whoAmI);
            return false;
        }

        isClaimed = true;
        ownerId = characterGuid;
        riteLease.Release();
        SpawnRewards(
            player,
            new PassingShoreAnomalyTimeline.RewardMask(GrantNaught: true, GrantSignature: true)
        );
        BroadcastSync();
        return true;
    }

    private static bool HandleReclaimMissing(
        Player player,
        string characterGuid,
        bool inRange,
        bool bossActive,
        bool includeClientMouse
    )
    {
        if (!isClaimed || !string.Equals(ownerId, characterGuid, StringComparison.Ordinal))
            return false;

        if (
            !inRange
            || bossActive
            || !riteLease.CanComplete(player.whoAmI, characterGuid, isReclaim: true, bossActive)
        )
        {
            ReleaseLeaseIfHeldBy(player.whoAmI);
            return false;
        }

        PassingShoreAnomalyTimeline.Ownership own = ScanLiveOwnership(player, includeClientMouse);
        PassingShoreAnomalyTimeline.RewardMask rewards = PassingShoreAnomalyTimeline.ResolveRewards(
            worldClaimed: true,
            isOwner: true,
            own
        );
        riteLease.Release();
        if (rewards.Any)
            SpawnRewards(player, rewards);
        BroadcastSync();
        return rewards.Any;
    }

    private static void ReleaseLeaseIfHeldBy(int playerWhoAmI)
    {
        if (riteLease.ActivePlayerWhoAmI != playerWhoAmI)
            return;

        riteLease.Release();
        BroadcastSync();
    }

    private static PassingShoreAnomalyTimeline.Ownership ScanLiveOwnership(
        Player player,
        bool includeClientMouse
    ) =>
        PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            WeepProjectileKinds.NaughtItemType,
            WeepProjectileKinds.SignatureItemType,
            includeClientMouse ? Main.mouseItem : null,
            includeClientMouse,
            Main.item
        );

    private static void SpawnRewards(Player player, PassingShoreAnomalyTimeline.RewardMask rewards)
    {
        var source = player.GetSource_GiftOrReward(GiftContext);
        if (rewards.GrantNaught && WeepProjectileKinds.NaughtItemType > 0)
            player.QuickSpawnItem(source, WeepProjectileKinds.NaughtItemType);
        if (rewards.GrantSignature && WeepProjectileKinds.SignatureItemType > 0)
            player.QuickSpawnItem(source, WeepProjectileKinds.SignatureItemType);
    }
}
