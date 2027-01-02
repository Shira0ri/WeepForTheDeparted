using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal sealed class SeveredActor
{
    public int Slot;
    public uint CastId;
    public uint GenerationId;
    public int CasterSlot = -1;
    public int TypeId;
    public int Age;
    public int MaxAge;
    public Vector2 WorldPivot;
    public bool FollowActor;
    public bool BehindTiles;
    public int SnapshotWidth;
    public int SnapshotHeight;
    public bool HasSnapshot;
    public int LastCaptureAge = -1;
    public int FailedCaptures;
    public RailBandEffect RailBand;
    public readonly List<SeverPlane> Planes = new();
    public readonly List<SeverShard> Shards = new();

    public const int FadeTicks = 25;

    public (int Slot, int CasterSlot, uint CastId) TargetKey => (Slot, CasterSlot, CastId);

    public float Opacity =>
        1f - MathHelper.Clamp((Age - (MaxAge - FadeTicks)) / (float)FadeTicks, 0f, 1f);

    public bool IsPureRailBand => Planes.Count == 0 && RailBand.Active;

    public bool HasActiveContent => Planes.Count > 0 || RailBand.Active;

    public bool IsPureMiniCut
    {
        get
        {
            if (Planes.Count == 0)
                return false;

            for (int i = 0; i < Planes.Count; i++)
            {
                if (!Planes[i].IsMiniCut)
                    return false;
            }
            return true;
        }
    }

    public bool HasAnyTimedPlane
    {
        get
        {
            for (int i = 0; i < Planes.Count; i++)
            {
                if (Planes[i].Duration > 0)
                    return true;
            }
            return false;
        }
    }
}
