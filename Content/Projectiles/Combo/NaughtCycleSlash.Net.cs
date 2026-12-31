using System;
using System.IO;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash
{
    internal override void WriteState(BinaryWriter writer)
    {
        targetRef.Write(writer);
        writer.WriteVector(anchorWorld);
        writer.WriteVector(startOffset);
        writer.WriteVector(midOffset);
        writer.WriteVector(endOffset);
        writer.Write((ushort)timer);
        writer.Write((ushort)lingerDuration);
        writer.Write(legFlags);
        writer.Write(travelTicks);
        writer.Write(dstPosePacked);
        writer.Write(strikeTick);
        writer.Write(srcPosePacked);
        writer.Write(seed);
        writer.Write((byte)(domainRed ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        var target = WeepNpcRef.Read(reader);
        Vector2 anchor = reader.ReadFiniteVector();
        Vector2 sOff = reader.ReadFiniteVector();
        Vector2 mOff = reader.ReadFiniteVector();
        Vector2 eOff = reader.ReadFiniteVector();
        ushort elapsed = reader.ReadUInt16();
        ushort linger = reader.ReadUInt16();
        byte flags = reader.ReadByte();
        byte travel = reader.ReadByte();
        byte dstPose = reader.ReadByte();
        byte strike = reader.ReadByte();
        byte srcPose = reader.ReadByte();
        float suppliedSeed = reader.ReadSingle();
        byte red = reader.ReadByte();

        if (
            !accepted
            || linger is < 1 or > 240
            || elapsed > linger
            || flags > 63
            || travel is < 1 or > 60
            || !IsValidPackedPose(dstPose)
            || strike < 1
            || strike > travel
            || !IsValidPackedPose(srcPose)
            || red > 1
            || !float.IsFinite(suppliedSeed)
        )
            return;

        targetRef = target;
        anchorWorld = anchor;
        startOffset = sOff;
        midOffset = mOff;
        endOffset = eOff;
        timer = elapsed;
        lingerDuration = linger;
        legFlags = flags;
        travelTicks = travel;
        dstPosePacked = dstPose;
        strikeTick = strike;
        srcPosePacked = srcPose;
        seed = suppliedSeed;
        domainRed = red != 0;
        initialized = true;
        Projectile.Center = anchor;
        Projectile.timeLeft = Math.Max(1, linger - elapsed + 2);
    }
}
