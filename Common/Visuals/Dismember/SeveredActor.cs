using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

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
    public int FailedCaptures;
    public readonly List<SeverPlane> Planes = new();
    public readonly List<SeverShard> Shards = new();

    public const int FadeTicks = 25;

    public (int Slot, uint CastId) TargetKey => (Slot, CastId);

    public float Opacity =>
        1f - MathHelper.Clamp((Age - (MaxAge - FadeTicks)) / (float)FadeTicks, 0f, 1f);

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
