using System;
using System.IO;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
{
    private sealed class NonSeekableReadStream : Stream
    {
        private readonly MemoryStream inner;

        public NonSeekableReadStream(byte[] data) =>
            inner = new MemoryStream(data, writable: false);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) =>
            inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }
    }

    internal static void RunWave4ClonePacketTests()
    {
        VerifyRuptureFlashFlagRoundTrip();
        VerifyOversizedClonePayload();
        VerifyOversizedWeftPayload();
        VerifyMirageWeftChainClamp();
        VerifyDashAndLotusTimeLeftSync();
        VerifyBloodLotusReplicaRotation();
        VerifyVoidFissureReadState();
        VerifyVoidFissurePerPlayerCooldownIsolation();
        VerifyThunderCoreBoltReadState();
        VerifyExWaveSplitOwnerGateAndSeedNormalization();
    }

    private static byte[] BuildOversizedClonePayload(
        int count,
        bool writeRefs,
        bool writeRed,
        bool writeSentinel
    )
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        WriteHeaderThroughTarget(writer);
        writer.Write((byte)count);
        if (writeRefs)
        {
            for (int i = 0; i < count; i++)
                new WeepNpcRef((ushort)i, (uint)(i + 1)).Write(writer);
        }
        if (writeRed)
            writer.Write((byte)1);
        if (writeSentinel)
            writer.Write((byte)0x5A);
        return stream.ToArray();
    }

    private static void VerifyRuptureFlashFlagRoundTrip()
    {
        var proj = new Projectile { identity = 2 };
        var src = (NaughtClone)new NaughtClone().NewInstance(proj);
        src.SpawnSequence = 2;
        src.snapshotDirection = 1;
        src.snapshotGravDir = 1;
        src.syncEmitRuptureFlash = true;
        src.IsBeingCollected = true;
        src.collectPopTimer = 3;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        src.WriteState(writer);
        stream.Position = 0;

        var dst = (NaughtClone)new NaughtClone().NewInstance(new Projectile { identity = 2 });
        using var reader = new BinaryReader(stream);
        dst.ReadState(reader, accepted: true);
        if (!dst.syncEmitRuptureFlash)
            throw new InvalidOperationException(
                "Clone rupture flash flag was lost during replication."
            );
        if (!dst.IsBeingCollected || dst.collectPopTimer != 3)
            throw new InvalidOperationException(
                "Clone collectPopTimer was lost during replication."
            );
    }

    private static void VerifyOversizedClonePayload()
    {
        var dst = (NaughtClone)new NaughtClone().NewInstance(new Projectile { identity = 2 });
        var sentinelTether = new WeepNpcRef(7, 99u);
        dst.replicaTethers.Add(sentinelTether);
        byte[] badCloneBytes = BuildOversizedClonePayload(
            MaxMarionetteTethersPerClone + 5,
            writeRefs: false,
            writeRed: false,
            writeSentinel: false
        );
        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new MemoryStream(badCloneBytes));
                dst.ReadState(r, accepted: true);
            },
            "NaughtClone truncated oversized payload did not throw InvalidDataException."
        );
        AssertSingleTether(dst, sentinelTether, "truncated oversized payload");
        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new NonSeekableReadStream(badCloneBytes));
                dst.ReadState(r, accepted: true);
            },
            "NaughtClone non-seekable oversized payload did not throw InvalidDataException."
        );
        AssertSingleTether(dst, sentinelTether, "non-seekable oversized payload");

        int oversizeClone = MaxMarionetteTethersPerClone + 2;
        byte[] missingRedBytes = BuildOversizedClonePayload(
            oversizeClone,
            writeRefs: true,
            writeRed: false,
            writeSentinel: false
        );
        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new MemoryStream(missingRedBytes));
                dst.ReadState(r, accepted: true);
            },
            "NaughtClone oversized payload missing trailing byte did not throw InvalidDataException."
        );
        AssertSingleTether(dst, sentinelTether, "oversized payload missing trailing byte");

        byte[] fullCloneBytes = BuildOversizedClonePayload(
            oversizeClone,
            writeRefs: true,
            writeRed: true,
            writeSentinel: true
        );
        int expectedCloneStopPos = fullCloneBytes.Length - (oversizeClone * 6 + 2);
        using var fullCloneStream = new MemoryStream(fullCloneBytes);
        dst.DomainRed = false;
        ExpectInvalidData(
            () =>
            {
                using var fullCloneReader = new BinaryReader(
                    fullCloneStream,
                    System.Text.Encoding.UTF8,
                    leaveOpen: true
                );
                dst.ReadState(fullCloneReader, accepted: true);
            },
            "NaughtClone seekable full oversized payload did not throw InvalidDataException."
        );
        if (fullCloneStream.Position != expectedCloneStopPos || dst.DomainRed)
            throw new InvalidOperationException(
                "NaughtClone oversized payload drained residual bytes or applied DomainRed."
            );
        AssertSingleTether(dst, sentinelTether, "seekable full oversized payload");

        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new NonSeekableReadStream(fullCloneBytes));
                dst.ReadState(r, accepted: true);
            },
            "NaughtClone non-seekable full oversized payload did not throw InvalidDataException."
        );
        AssertSingleTether(dst, sentinelTether, "non-seekable full oversized payload");
    }

    private static void VerifyOversizedWeftPayload()
    {
        var weft = (MirageWeftThread)new MirageWeftThread().NewInstance(new Projectile());
        var sentinelRef = new WeepProjectileRef(1, 42, 7, 13u);
        weft.chain.Add(sentinelRef);
        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new MemoryStream(new byte[] { 20 }));
                weft.ReadState(r, accepted: true);
            },
            "MirageWeftThread truncated oversized payload did not throw InvalidDataException."
        );
        AssertSingleChainRef(weft, sentinelRef, "truncated oversized payload");
        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new NonSeekableReadStream(new byte[] { 20 }));
                weft.ReadState(r, accepted: true);
            },
            "MirageWeftThread non-seekable oversized payload did not throw InvalidDataException."
        );
        AssertSingleChainRef(weft, sentinelRef, "non-seekable oversized payload");

        using var fullWeftStream = new MemoryStream();
        using var fullWeftWriter = new BinaryWriter(fullWeftStream);
        fullWeftWriter.Write((byte)8);
        for (int i = 0; i < 8; i++)
            new WeepProjectileRef(0, i, 1, (uint)(i + 1)).Write(fullWeftWriter);
        fullWeftWriter.Write((byte)0xA5);
        byte[] fullWeftBytes = fullWeftStream.ToArray();
        fullWeftStream.Position = 0;
        ExpectInvalidData(
            () =>
            {
                using var fullWeftReader = new BinaryReader(
                    fullWeftStream,
                    System.Text.Encoding.UTF8,
                    leaveOpen: true
                );
                weft.ReadState(fullWeftReader, accepted: true);
            },
            "MirageWeftThread seekable full oversized payload did not throw InvalidDataException."
        );
        if (fullWeftStream.Position != 1)
            throw new InvalidOperationException(
                "MirageWeftThread oversized payload drained residual bytes."
            );
        AssertSingleChainRef(weft, sentinelRef, "seekable full oversized payload");

        ExpectInvalidData(
            () =>
            {
                using var r = new BinaryReader(new NonSeekableReadStream(fullWeftBytes));
                weft.ReadState(r, accepted: true);
            },
            "MirageWeftThread non-seekable full oversized payload did not throw InvalidDataException."
        );
        AssertSingleChainRef(weft, sentinelRef, "non-seekable full oversized payload");

        using var truncWeftStream = new MemoryStream();
        using var truncWeftWriter = new BinaryWriter(truncWeftStream);
        truncWeftWriter.Write((byte)3);
        new WeepProjectileRef(2, 9, 5, 11u).Write(truncWeftWriter);
        byte[] truncWeftBytes = truncWeftStream.ToArray();
        ExpectEndOfStream(
            () =>
            {
                using var r = new BinaryReader(new MemoryStream(truncWeftBytes));
                weft.ReadState(r, accepted: true);
            },
            "MirageWeftThread valid-count truncated payload did not throw EndOfStreamException."
        );
        AssertSingleChainRef(weft, sentinelRef, "valid-count truncated payload");
    }

    private static void AssertSingleTether(NaughtClone clone, WeepNpcRef expected, string scenario)
    {
        if (clone.replicaTethers.Count != 1 || clone.replicaTethers[0] != expected)
            throw new InvalidOperationException(
                $"NaughtClone mutated replicaTethers on {scenario}."
            );
    }

    private static void AssertSingleChainRef(
        MirageWeftThread weft,
        WeepProjectileRef expected,
        string scenario
    )
    {
        if (weft.chain.Count != 1 || weft.chain[0] != expected)
            throw new InvalidOperationException($"MirageWeftThread mutated chain on {scenario}.");
    }

    private static void VerifyDashAndLotusTimeLeftSync()
    {
        var dashProj = new Projectile { owner = Main.maxPlayers };
        var dash = (NaughtDash)new NaughtDash().NewInstance(dashProj);
        bool accepted = dash.ApplyReceivedState(
            Microsoft.Xna.Framework.Vector2.Zero,
            new Microsoft.Xna.Framework.Vector2(100f, 0f),
            elapsed: 4,
            flags: 0,
            chargeIdx: 1
        );
        if (!accepted || dash.Projectile.timeLeft != NaughtDash.DashDuration - 4)
            throw new InvalidOperationException(
                "NaughtDash did not restore timeLeft from elapsed."
            );

        var lotusProj = new Projectile();
        var lotus = (BloodLotusShockwave)new BloodLotusShockwave().NewInstance(lotusProj);
        using (var stream = new MemoryStream())
        {
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write((ushort)12);
                w.Write(1.25f);
            }
            stream.Position = 0;
            using var r = new BinaryReader(stream);
            lotus.ReadState(r, accepted: true);
        }
        if (lotus.Projectile.timeLeft != 35 - 12)
            throw new InvalidOperationException(
                "BloodLotusShockwave did not restore timeLeft from age."
            );
    }

    private static void VerifyMirageWeftChainClamp()
    {
        var weft = (MirageWeftThread)new MirageWeftThread().NewInstance(new Projectile());
        var clones = new System.Collections.Generic.List<NaughtClone>(8);
        for (int i = 0; i < 8; i++)
        {
            var proj = new Projectile
            {
                whoAmI = i,
                identity = i + 10,
                owner = 0,
            };
            clones.Add((NaughtClone)new NaughtClone().NewInstance(proj));
        }

        static WeepProjectileRef MakeRef(Projectile p) =>
            new((byte)p.owner, p.identity, p.type, (uint)(p.whoAmI + 1));

        weft.SyncChainFromClones(clones, MakeRef);
        if (weft.chain.Count != 6)
            throw new InvalidOperationException(
                $"MirageWeftThread.SyncChainFromClones expected 6 entries, got {weft.chain.Count}."
            );
        if (weft.chain[^1] != MakeRef(clones[^1].Projectile))
            throw new InvalidOperationException(
                "MirageWeftThread.SyncChainFromClones dropped the newest owner-tether clone."
            );
        if (weft.chain[0] != MakeRef(clones[2].Projectile))
            throw new InvalidOperationException(
                "MirageWeftThread.SyncChainFromClones did not keep the most recent 6 clones."
            );
    }

    private static void VerifyBloodLotusReplicaRotation()
    {
        var lotusProj = new Projectile { owner = Main.maxPlayers };
        var lotus = (BloodLotusShockwave)new BloodLotusShockwave().NewInstance(lotusProj);
        using (var stream = new MemoryStream())
        {
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write((ushort)4);
                w.Write(1.75f);
            }
            stream.Position = 0;
            using var r = new BinaryReader(stream);
            lotus.ReadState(r, accepted: true);
        }

        bool prevDedServ = Main.dedServ;
        Main.dedServ = true;
        try
        {
            lotus.InitializeRuntimeState(resolveCaster: false);
        }
        finally
        {
            Main.dedServ = prevDedServ;
        }

        if (MathF.Abs(lotus.BaseRotation - 1.75f) > 1e-5f)
            throw new InvalidOperationException(
                $"BloodLotusShockwave.AI overwrote replicated baseRotation (got {lotus.BaseRotation})."
            );
    }

    private static void VerifyVoidFissureReadState()
    {
        var fissureProj = new Projectile();
        var fissure = (VoidFissure)new VoidFissure().NewInstance(fissureProj);
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(320f);
            w.Write(480f);
            w.Write(1.5f);
            w.Write(-0.5f);
            w.Write(2.25f);
            w.Write(0.75f);
            w.Write((ushort)120);
            w.Write((byte)1);
        }
        stream.Position = 0;
        using var r = new BinaryReader(stream);
        fissure.ReadState(r, accepted: true);

        if (
            fissure.Projectile.Center != new Microsoft.Xna.Framework.Vector2(320f, 480f)
            || MathF.Abs(fissure.Projectile.ai[0] - 1f) > 1e-5f
            || fissure.Projectile.timeLeft != VoidFissure.PortalLifetime - 120
        )
            throw new InvalidOperationException(
                "VoidFissure.ReadState failed to snap Center, restore IsFallbackPortal flag, or reconstruct timeLeft."
            );
    }

    private static void VerifyVoidFissurePerPlayerCooldownIsolation()
    {
        VoidFissure.ClearCooldowns();
        try
        {
            if (
                !VoidFissure.TryConsumeDamageCooldown(
                    ownerSlot: 0,
                    npcIndex: 5,
                    generation: 1u,
                    tickStamp: 100u
                )
            )
                throw new InvalidOperationException(
                    "Player 0 first VoidFissure strike on NPC 5 should succeed."
                );

            if (
                VoidFissure.TryConsumeDamageCooldown(
                    ownerSlot: 0,
                    npcIndex: 5,
                    generation: 1u,
                    tickStamp: 110u
                )
            )
                throw new InvalidOperationException(
                    "Player 0 second VoidFissure strike within cooldown should be blocked."
                );

            if (
                !VoidFissure.TryConsumeDamageCooldown(
                    ownerSlot: 1,
                    npcIndex: 5,
                    generation: 1u,
                    tickStamp: 100u
                )
            )
                throw new InvalidOperationException(
                    "Player 1 VoidFissure strike on same NPC 5 should not be blocked by Player 0."
                );

            if (
                VoidFissure.TryConsumeDamageCooldown(
                    ownerSlot: -1,
                    npcIndex: 5,
                    generation: 1u,
                    tickStamp: 100u
                )
                || VoidFissure.TryConsumeDamageCooldown(
                    ownerSlot: Main.maxPlayers,
                    npcIndex: 5,
                    generation: 1u,
                    tickStamp: 100u
                )
            )
                throw new InvalidOperationException(
                    "Out-of-bounds ownerSlot should be rejected by VoidFissure cooldown."
                );

            VoidFissure.ClearCooldowns();
            if (
                !VoidFissure.TryConsumeDamageCooldown(
                    ownerSlot: 0,
                    npcIndex: 5,
                    generation: 1u,
                    tickStamp: 110u
                )
            )
                throw new InvalidOperationException(
                    "VoidFissure.ClearCooldowns did not reset per-player cooldowns."
                );
        }
        finally
        {
            VoidFissure.ClearCooldowns();
        }
    }

    private static void VerifyExWaveSplitOwnerGateAndSeedNormalization()
    {
        var liveOwner = new Player
        {
            active = true,
            dead = false,
            ghost = false,
        };
        var deadOwner = new Player
        {
            active = true,
            dead = true,
            ghost = false,
        };
        var ghostOwner = new Player
        {
            active = true,
            dead = false,
            ghost = true,
        };
        var inactiveOwner = new Player
        {
            active = false,
            dead = false,
            ghost = false,
        };

        if (
            !NaughtExWave.CanOwnerExecuteSplit(liveOwner)
            || NaughtExWave.CanOwnerExecuteSplit(deadOwner)
            || NaughtExWave.CanOwnerExecuteSplit(ghostOwner)
            || NaughtExWave.CanOwnerExecuteSplit(inactiveOwner)
            || NaughtExWave.CanOwnerExecuteSplit(null)
        )
            throw new InvalidOperationException(
                "NaughtExWave.CanOwnerExecuteSplit did not gate dead/ghost/inactive owners."
            );

        float normalizedNeg = NaughtExWave.NormalizeSeed(-0.35f);
        float normalizedPos = NaughtExWave.NormalizeSeed(0.42f);
        if (MathF.Abs(normalizedNeg - 0.65f) > 1e-5f || MathF.Abs(normalizedPos - 0.42f) > 1e-5f)
            throw new InvalidOperationException(
                $"NaughtExWave.NormalizeSeed returned unexpected values ({normalizedNeg}, {normalizedPos})."
            );
    }

    private static void VerifyThunderCoreBoltReadState()
    {
        var boltProj = new Projectile();
        var bolt = (ThunderCoreBolt)new ThunderCoreBolt().NewInstance(boltProj);
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(320f);
            w.Write(480f);
            w.Write((short)3);
            w.Write(64f);
            w.Write(48f);
            w.Write(0.5f);
            w.Write((ushort)4);
            w.Write((ushort)(ThunderCoreBolt.MaxLifetime - 4));
            w.Write((byte)5);
            w.Write((byte)1);
            w.Write((short)3);
            w.Write((short)7);
            w.Write(320f);
            w.Write(480f);
            w.Write(420f);
            w.Write(480f);
            w.Write((ushort)2);
            w.Write((byte)1);
        }
        stream.Position = 0;
        using var r = new BinaryReader(stream);
        bolt.ReadState(r, accepted: true);
        if (
            bolt.Projectile.Center != new Microsoft.Xna.Framework.Vector2(320f, 480f)
            || bolt.Projectile.timeLeft != ThunderCoreBolt.MaxLifetime - 4
            || !bolt.SoloCoronaActive
            || bolt.ActiveArcs.Count != 1
            || bolt.ActiveArcs[0].TargetWhoAmI != 7
        )
            throw new InvalidOperationException(
                "ThunderCoreBolt did not restore chain state/arcs on ReadState."
            );
    }

    private static void ExpectEndOfStream(Action action, string message)
    {
        try
        {
            action();
        }
        catch (EndOfStreamException)
        {
            return;
        }
        throw new InvalidOperationException(message);
    }

    private static void ExpectInvalidData(Action action, string message)
    {
        try
        {
            action();
        }
        catch (InvalidDataException)
        {
            return;
        }
        throw new InvalidOperationException(message);
    }

    private static void WriteHeaderThroughTarget(BinaryWriter writer)
    {
        writer.Write(1u);
        writer.Write(1u);
        writer.Write(0);
        writer.Write((byte)0);
        writer.Write((sbyte)1);
        writer.Write((sbyte)1);
        for (int i = 0; i < 5; i++)
            writer.Write(0f);
        for (int i = 0; i < 8; i++)
            writer.Write(0);
        for (int i = 0; i < 4; i++)
            writer.Write((byte)0);
        for (int i = 0; i < 6; i++)
            writer.Write(0f);
    }
}
