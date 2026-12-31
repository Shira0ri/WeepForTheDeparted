using System;
using System.IO;
using System.Runtime.InteropServices;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal sealed class CrimsonKnotNetCodec
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct Snapshot(
        int Stacks,
        int MarionetteTethers,
        int WitheredRiverFallbackTimer,
        int CrucibleOverlaps,
        int CrucibleOwnerWhoAmI,
        float CrucibleDisplayedChargeRatio
    );

    internal readonly record struct ReadContext(
        bool IsAuthority,
        bool IsSinglePlayer,
        uint CurrentGeneration,
        uint CurrentTick,
        Action<BinaryReader> ReadOwner,
        Func<uint, uint, bool> IsNewer
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct Payload(
        uint Generation,
        uint Revision,
        byte Stacks,
        byte Tethers,
        ushort Fallback,
        byte Overlap,
        float Charge
    );

    private const int MalformedLogCooldownTicks = 300;
    private static uint lastMalformedLogTick;
    private static bool hasLoggedMalformed;

    private uint netRevision;
    private int syncedStacks;
    private int syncedTethers;
    private int syncedFallback;
    private int syncedOverlap;
    private int syncedOwner = -1;
    private float syncedCharge;

    internal static void ResetStatics()
    {
        lastMalformedLogTick = 0;
        hasLoggedMalformed = false;
    }

    internal void Reset()
    {
        netRevision = 0;
        syncedStacks = 0;
        syncedTethers = 0;
        syncedFallback = 0;
        syncedOverlap = 0;
        syncedOwner = -1;
        syncedCharge = 0f;
    }

    internal bool ShouldMarkNetUpdate(in Snapshot snapshot)
    {
        int fallback = snapshot.WitheredRiverFallbackTimer;
        bool shouldSync =
            syncedStacks != snapshot.Stacks
            || syncedTethers != snapshot.MarionetteTethers
            || (syncedFallback == 0) != (fallback == 0)
            || fallback > syncedFallback + 1
            || syncedOverlap != snapshot.CrucibleOverlaps
            || syncedOwner != snapshot.CrucibleOwnerWhoAmI
            || Math.Abs(syncedCharge - snapshot.CrucibleDisplayedChargeRatio) >= 0.05f;
        if (shouldSync)
            syncedCharge = snapshot.CrucibleDisplayedChargeRatio;

        syncedStacks = snapshot.Stacks;
        syncedTethers = snapshot.MarionetteTethers;
        syncedFallback = fallback;
        syncedOverlap = snapshot.CrucibleOverlaps;
        syncedOwner = snapshot.CrucibleOwnerWhoAmI;
        return shouldSync;
    }

    internal void WriteExtraAi(
        BinaryWriter binaryWriter,
        uint spawnGeneration,
        in Snapshot snapshot,
        Action<BinaryWriter> writeOwnerRef
    )
    {
        binaryWriter.Write(spawnGeneration);
        binaryWriter.Write(++netRevision);
        binaryWriter.Write((byte)snapshot.Stacks);
        binaryWriter.Write(
            (byte)Math.Clamp(snapshot.MarionetteTethers, 0, WeepBalance.MaxMarionetteClones)
        );
        binaryWriter.Write(
            (ushort)Math.Clamp(snapshot.WitheredRiverFallbackTimer, 0, ushort.MaxValue)
        );
        binaryWriter.Write((byte)snapshot.CrucibleOverlaps);
        writeOwnerRef(binaryWriter);
        binaryWriter.Write(snapshot.CrucibleDisplayedChargeRatio);
    }

    internal bool TryReadExtraAi(
        BinaryReader binaryReader,
        int maxKnotStacks,
        in ReadContext context,
        out Payload payload
    )
    {
        payload = default;
        uint generation;
        uint revision;
        byte stacks;
        byte tethers;
        ushort fallback;
        byte overlap;
        float charge;
        try
        {
            generation = binaryReader.ReadUInt32();
            revision = binaryReader.ReadUInt32();
            stacks = binaryReader.ReadByte();
            tethers = binaryReader.ReadByte();
            fallback = binaryReader.ReadUInt16();
            overlap = binaryReader.ReadByte();
            context.ReadOwner(binaryReader);
            charge = binaryReader.ReadSingle();
        }
        catch (IOException error)
        {
            LogMalformedExtraAi(error, context.IsSinglePlayer, context.CurrentTick);
            return false;
        }

        if (
            context.IsAuthority
            || generation == 0
            || stacks > maxKnotStacks
            || tethers > WeepBalance.MaxMarionetteClones
            || overlap > WeepBalance.MaxCrucibleClones
            || !float.IsFinite(charge)
            || charge is < 0f or > 1f
            || (
                generation == context.CurrentGeneration
                    ? !context.IsNewer(revision, netRevision)
                    : context.CurrentGeneration != 0
                        && !context.IsNewer(generation, context.CurrentGeneration)
            )
        )
            return false;

        payload = new Payload(generation, revision, stacks, tethers, fallback, overlap, charge);
        return true;
    }

    internal void AcceptRevision(uint revision) => netRevision = revision;

    private static void LogMalformedExtraAi(
        IOException error,
        bool isSinglePlayer,
        uint currentTick
    )
    {
        if (
            isSinglePlayer
            || (
                hasLoggedMalformed
                && unchecked(currentTick - lastMalformedLogTick) < MalformedLogCooldownTicks
            )
        )
            return;

        hasLoggedMalformed = true;
        lastMalformedLogTick = currentTick;
        WeepModRuntime.Warn("Discarded malformed CrimsonKnotGlobalNpc extra-AI.", error);
    }
}
