using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed partial class NaughtClone
{
    private readonly List<WeepNpcRef> replicaTethers = new(MaxMarionetteTethersPerClone);

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write(SpawnSequence);
        writer.Write(CycleId);
        writer.Write(Age);
        writer.Write(
            (byte)(
                (poseCaptured ? 1 : 0)
                | (SuppressCycleOnKill ? 2 : 0)
                | (IsMarionetteIndefinite ? 4 : 0)
                | (SyncDissipating ? 8 : 0)
                | (CrucibleHasBurningTarget ? 16 : 0)
                | (AwaitingChainEnd ? 32 : 0)
                | (IsBeingCollected ? 64 : 0)
                | (syncEmitRuptureFlash ? 128 : 0)
            )
        );
        writer.Write((sbyte)snapshotDirection);
        writer.Write((sbyte)snapshotGravDir);
        writer.WriteVector(snapshotDrawOffset);
        writer.WriteVector(snapshotFullRotationOrigin);
        writer.Write(snapshotFullRotation);
        WriteRectangle(writer, snapshotBodyFrame);
        WriteRectangle(writer, snapshotLegFrame);
        writer.Write((byte)Math.Clamp(syncDissipateTimer, 0, SyncDissipateDuration));
        writer.Write((byte)Math.Clamp(syncCrossSlashTimer, 0, SyncCrossSlashDuration));
        writer.Write(PoseVariant);
        writer.Write(collectionPulseSeq);
        writer.WriteVector(syncCrossSlashStart);
        writer.WriteVector(syncCrossSlashEnd);
        writer.WriteVector(syncCrossSlashTargetCenter);
        writer.Write((byte)MarionetteTetherNPCs.Count);
        foreach (WeepNpcRef tether in MarionetteTetherNPCs)
            tether.Write(writer);
        writer.Write((byte)(DomainRed ? 1 : 0));
        writer.Write(
            (byte)Math.Clamp(collectPopTimer, 0, WeepOctoboltTuning.CloneCollectionPopTicks)
        );
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        uint sequence = reader.ReadUInt32(),
            cycle = reader.ReadUInt32();
        int age = reader.ReadInt32();
        byte flags = reader.ReadByte();
        sbyte facing = reader.ReadSByte(),
            gravity = reader.ReadSByte();
        Vector2 offset = reader.ReadFiniteVector(),
            origin = reader.ReadFiniteVector();
        float rotation = reader.ReadSingle();
        Rectangle body = ReadRectangle(reader),
            legs = ReadRectangle(reader);
        byte dissipate = reader.ReadByte(),
            cross = reader.ReadByte();
        byte poseVar = reader.ReadByte();
        byte pulseSeq = reader.ReadByte();
        Vector2 start = reader.ReadFiniteVector(),
            end = reader.ReadFiniteVector(),
            target = reader.ReadFiniteVector();
        List<WeepNpcRef> tethers = ReadReplicaTethers(reader);
        byte red = reader.ReadByte();
        byte popTimer = reader.ReadByte();
        if (
            !accepted
            || age < 0
            || red > 1
            || popTimer > WeepOctoboltTuning.CloneCollectionPopTicks
            || facing is not (-1 or 1)
            || gravity is not (-1 or 1)
            || !float.IsFinite(rotation)
            || dissipate > SyncDissipateDuration
            || cross > SyncCrossSlashDuration
            || poseVar >= WeepOctoboltTuning.ClonePoseCount
        )
            return;

        replicaTethers.Clear();
        replicaTethers.AddRange(tethers);
        SpawnSequence = sequence;
        CycleId = cycle;
        Age = age;
        PoseVariant = poseVar;
        DomainRed = red != 0;
        if (pulseSeq != collectionPulseSeq)
        {
            collectionPulseSeq = pulseSeq;
            TriggerCollectionPulseLocal();
        }
        bool prevSyncDissipating = SyncDissipating;
        ApplyReceivedFlags(flags, popTimer);
        snapshotDirection = facing;
        snapshotGravDir = gravity;
        snapshotDrawOffset = offset;
        snapshotFullRotationOrigin = origin;
        snapshotFullRotation = rotation;
        snapshotBodyFrame = body;
        snapshotLegFrame = legs;
        syncDissipateTimer = dissipate;
        ApplyReceivedCrossSlash(cross, start, end, target);
        if (!prevSyncDissipating && SyncDissipating && syncCrossSlashTimer > 0)
            NaughtCloneVfx.SpawnCrossSlashReleaseVfx(
                CasterProjectile.Slot(Projectile),
                syncCrossSlashTargetCenter,
                syncCrossSlashEnd - syncCrossSlashStart,
                DomainRed
            );
    }

    private static List<WeepNpcRef> ReadReplicaTethers(BinaryReader reader)
    {
        byte count = reader.ReadByte();
        if (count > MaxMarionetteTethersPerClone)
            throw new InvalidDataException($"Oversized NaughtClone tether count ({count}).");

        var tethers = new List<WeepNpcRef>(count);
        for (int i = 0; i < count; i++)
            tethers.Add(WeepNpcRef.Read(reader));
        return tethers;
    }

    private void ApplyReceivedFlags(byte flags, byte popTimer)
    {
        poseCaptured = (flags & 1) != 0;
        SuppressCycleOnKill = (flags & 2) != 0;
        IsMarionetteIndefinite = (flags & 4) != 0;
        SyncDissipating = (flags & 8) != 0;
        CrucibleHasBurningTarget = (flags & 16) != 0;
        AwaitingChainEnd = (flags & 32) != 0;
        bool nextCollected = (flags & 64) != 0;
        IsBeingCollected = nextCollected;
        collectPopTimer = nextCollected ? popTimer : 0;
        syncEmitRuptureFlash = (flags & 128) != 0;
    }

    private void ApplyReceivedCrossSlash(byte cross, Vector2 start, Vector2 end, Vector2 target)
    {
        syncCrossSlashTimer = cross;
        syncCrossSlashStart = start;
        syncCrossSlashEnd = end;
        syncCrossSlashTargetCenter = target;
        syncShaderSeed = (Projectile.identity % 17) * 0.19f;
    }

    private static void WriteRectangle(BinaryWriter writer, Rectangle value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Width);
        writer.Write(value.Height);
    }

    private static Rectangle ReadRectangle(BinaryReader reader) =>
        new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}
