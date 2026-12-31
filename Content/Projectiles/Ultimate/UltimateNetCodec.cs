using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed class UltimateNetCodec
{
    private uint netRevision;
    private uint lastPublishTick;
    private (byte Phase, int Stage, bool Hitstop, byte Flags, int Facing) lastPublished;

    internal uint ReplicaRevision { get; set; }

    internal static void WriteState(
        BinaryWriter writer,
        uint castId,
        uint fallbackGeneration,
        bool isPartialDomain
    )
    {
        writer.Write(castId == 0 ? fallbackGeneration : castId);
        writer.Write((byte)(isPartialDomain ? 1 : 0));
    }

    internal static void ReadState(
        BinaryReader reader,
        bool accepted,
        ref uint castId,
        ref bool isPartialDomain
    )
    {
        uint cast = reader.ReadUInt32();
        byte partial = reader.ReadByte();
        if (accepted && castId == 0 && cast != 0)
            castId = cast;
        if (accepted && partial <= 1)
            isPartialDomain = partial == 1;
    }

    internal bool ShouldSkipPublish(
        int toWho,
        bool ended,
        (byte Phase, int Stage, bool Hitstop, byte Flags, int Facing) transition,
        uint currentTick
    ) =>
        toWho < 0
        && !ended
        && transition == lastPublished
        && unchecked(currentTick - lastPublishTick) < 15;

    internal void RecordPublished(
        (byte Phase, int Stage, bool Hitstop, byte Flags, int Facing) transition,
        uint currentTick
    )
    {
        lastPublished = transition;
        lastPublishTick = currentTick;
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct PublishPayload(
        uint CastId,
        uint Tick,
        bool Ended,
        byte Owner,
        int Identity,
        int Type,
        uint Generation,
        byte Phase,
        byte Stage,
        sbyte Facing,
        Vector2 FreezePosition,
        Vector2 UltOrigin,
        int Timer,
        int SwingTimer,
        int SwingDuration,
        int SheathTimer,
        int RemainingSlashingTime,
        int HitstopFrames,
        byte SwingType,
        byte NetFlags,
        Vector2 StageStartXY,
        float StageStartZ,
        float StageStartLean,
        Vector2 SheathStartXY,
        float SheathStartZ,
        float SheathStartLean,
        float CinematicSpeed,
        Vector2 ResurgeAnchor
    );

    internal void WritePublishPayload(BinaryWriter writer, in PublishPayload payload)
    {
        writer.Write(payload.CastId);
        writer.Write(++netRevision);
        writer.Write(payload.Tick);
        writer.Write(payload.Ended ? (byte)0 : payload.Owner);
        writer.Write(payload.Ended ? -1 : payload.Identity);
        writer.Write(payload.Ended ? 0 : payload.Type);
        writer.Write(payload.Ended ? 0u : payload.Generation);
        writer.Write(payload.Phase);
        writer.Write(payload.Stage);
        writer.Write(payload.Facing);
        WriteVector(writer, payload.FreezePosition);
        WriteVector(writer, payload.UltOrigin);
        writer.Write(ClampUShort(payload.Timer));
        writer.Write(ClampUShort(payload.SwingTimer));
        writer.Write(ClampUShort(payload.SwingDuration));
        writer.Write(ClampUShort(payload.SheathTimer));
        writer.Write(ClampUShort(payload.RemainingSlashingTime));
        writer.Write(ClampUShort(payload.HitstopFrames));
        writer.Write(payload.SwingType);
        writer.Write(payload.NetFlags);
        WriteVector(writer, payload.StageStartXY);
        writer.Write(payload.StageStartZ);
        writer.Write(payload.StageStartLean);
        WriteVector(writer, payload.SheathStartXY);
        writer.Write(payload.SheathStartZ);
        writer.Write(payload.SheathStartLean);
        writer.Write(payload.CinematicSpeed);
        WriteVector(writer, payload.ResurgeAnchor);
    }

    internal static void ApplyReplicaResurgeState(
        UltimateChoreoState choreo,
        UltimateCameraDirector cameraDirector,
        bool newSwing,
        int swingType,
        int stage,
        bool isSheathing,
        bool resurgeAnchorLocked,
        Vector2 stateResurgeAnchor,
        ref Vector2 resurgeAnchorWorld,
        ref bool resurgeAnchorInitialized
    )
    {
        if (newSwing && swingType == 3)
            cameraDirector.ResetResurgeCapture();
        if (stage >= 4 || resurgeAnchorLocked)
        {
            resurgeAnchorWorld = stateResurgeAnchor;
            resurgeAnchorInitialized = true;
        }

        if (
            isSheathing
            && (stage >= 4 || resurgeAnchorLocked)
            && choreo.ResurgeSettlePos3D.F == 0f
            && choreo.ResurgeSettlePos3D.U == 0f
            && choreo.ResurgeSettlePos3D.Z == 0f
        )
            choreo.ResurgeSettlePos3D = choreo.SheathStartPos3D;
    }

    private static ushort ClampUShort(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

    private static void WriteVector(BinaryWriter writer, Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }
}
