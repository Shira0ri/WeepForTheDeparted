using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal static class NihilityDismemberGeometry
{
    public const int SlideFrames = 24;
    public const float MinShardArea = 20f;
    public const int MaxShardCount = 64;

    private const int MaxPlanesPerActor = 12;
    private const int MaxMiniCutsPerActor = 4;
    private const float PadFraction = 0.25f;
    private const float MinPadPx = 24f;
    private const float MaxPadPx = 160f;
    private const int MinTargetPx = 64;
    private const int MaxTargetPx = 1600;

    private static readonly List<Vector2> posHalfScratch = new(16);
    private static readonly List<Vector2> negHalfScratch = new(16);
    private static readonly List<SeverShard> nextShardsScratch = new(MaxShardCount);

    internal static void ClearScratch()
    {
        posHalfScratch.Clear();
        negHalfScratch.Clear();
        nextShardsScratch.Clear();
    }

    internal static void EnforceMiniCutCap(SeveredActor actor)
    {
        while (CountMiniCuts(actor) >= MaxMiniCutsPerActor)
        {
            if (!TryRemoveOldestMiniCut(actor))
                break;
        }
    }

    internal static int CountMiniCuts(SeveredActor actor)
    {
        int count = 0;
        for (int i = 0; i < actor.Planes.Count; i++)
        {
            if (actor.Planes[i].IsMiniCut)
                count++;
        }
        return count;
    }

    internal static bool TryRemoveOldestMiniCut(SeveredActor actor)
    {
        int oldestIndex = -1;
        int oldestTick = int.MaxValue;
        for (int i = 0; i < actor.Planes.Count; i++)
        {
            SeverPlane plane = actor.Planes[i];
            if (plane.IsMiniCut && plane.SpawnTick < oldestTick)
            {
                oldestTick = plane.SpawnTick;
                oldestIndex = i;
            }
        }

        if (oldestIndex < 0)
            return false;

        RemovePlaneAt(actor, oldestIndex);
        return true;
    }

    private static Vector2 MeasureRotatedBounds(NPC npc)
    {
        float boxW = Math.Max(npc.width, 0f);
        float boxH = Math.Max(npc.height, 0f);

        float frameW = npc.frame.Width > 0 ? npc.frame.Width : boxW;
        float frameH = npc.frame.Height > 0 ? npc.frame.Height : boxH;
        if (
            (frameW <= 0f || frameH <= 0f)
            && !Main.dedServ
            && npc.type >= NPCID.None
            && npc.type < TextureAssets.Npc.Length
        )
        {
            Main.instance.LoadNPC(npc.type);
            Texture2D tex = TextureAssets.Npc[npc.type].Value;
            int rows = Math.Max(Main.npcFrameCount[npc.type], 1);
            if (frameW <= 0f)
                frameW = tex.Width;
            if (frameH <= 0f)
                frameH = tex.Height / (float)rows;
        }

        float scale = float.IsFinite(npc.scale) ? Math.Abs(npc.scale) : 1f;
        float rot = float.IsFinite(npc.rotation) ? npc.rotation : 0f;
        float c = Math.Abs(MathF.Cos(rot));
        float s = Math.Abs(MathF.Sin(rot));
        float sw = Math.Max(frameW, 1f) * scale;
        float sh = Math.Max(frameH, 1f) * scale;

        float outW = Math.Max(sw * c + sh * s, boxW);
        float outH = Math.Max(sw * s + sh * c, boxH);
        return new Vector2(
            float.IsFinite(outW) ? Math.Max(outW, 1f) : 1f,
            float.IsFinite(outH) ? Math.Max(outH, 1f) : 1f
        );
    }

    private static int EvenClampedDimension(float raw)
    {
        if (!float.IsFinite(raw))
            return MaxTargetPx;

        int px = (int)Math.Ceiling(Math.Max(raw, MinTargetPx));
        px = (px + 1) & ~1;
        return Math.Clamp(px, MinTargetPx, MaxTargetPx);
    }

    internal static void ComputeTargetBounds(NPC npc, out int width, out int height)
    {
        Vector2 body = MeasureRotatedBounds(npc);
        float padX = MathHelper.Clamp(body.X * PadFraction, MinPadPx, MaxPadPx);

        float yOff = npc.gfxOffY + (npc.ModNPC?.DrawOffsetY ?? 0f);
        if (!float.IsFinite(yOff))
            yOff = 0f;

        float padY = MathHelper.Clamp(body.Y * PadFraction + Math.Abs(yOff), MinPadPx, MaxPadPx);
        width = EvenClampedDimension(body.X + padX * 2f);
        height = EvenClampedDimension(body.Y + padY * 2f);
    }

    internal static void AppendPlane(
        SeveredActor actor,
        Vector2 cutWorld,
        float angle,
        int holdFrames,
        int durationTicks = 0,
        float scale = 1f,
        bool isMiniCut = false,
        float seamIntensity = 1f
    )
    {
        if (
            actor.SnapshotWidth <= 0
            || actor.Planes.Count >= MaxPlanesPerActor
            || !float.IsFinite(cutWorld.X)
            || !float.IsFinite(cutWorld.Y)
            || !float.IsFinite(angle)
            || !float.IsFinite(seamIntensity)
        )
            return;

        Vector2 local = cutWorld - actor.WorldPivot;
        local.X = MathHelper.Clamp(
            local.X,
            -actor.SnapshotWidth * 0.35f,
            actor.SnapshotWidth * 0.35f
        );
        local.Y = MathHelper.Clamp(
            local.Y,
            -actor.SnapshotHeight * 0.35f,
            actor.SnapshotHeight * 0.35f
        );

        Vector2 tangent = angle.ToRotationVector2();
        SeverPlane plane = new()
        {
            AnchorLocal = local,
            UnitNormal = new Vector2(-tangent.Y, tangent.X),
            SpawnTick = actor.Age,
            HoldTicks = holdFrames,
            Duration = durationTicks,
            Scale = scale,
            IsMiniCut = isMiniCut,
            SeamIntensity = seamIntensity,
        };

        if (!isMiniCut)
        {
            PartitionShards(actor, plane);
        }
        else
        {
            for (int i = 0; i < actor.Shards.Count; i++)
            {
                SeverShard shard = actor.Shards[i];
                shard.PlaneSigns.Add(0);
                shard.AngularRates.Add(0f);
            }
        }
        actor.Planes.Add(plane);
    }

    internal static void RemovePlaneAt(SeveredActor actor, int index)
    {
        actor.Planes.RemoveAt(index);
        for (int i = 0; i < actor.Shards.Count; i++)
        {
            SeverShard shard = actor.Shards[i];
            if (index < shard.PlaneSigns.Count)
                shard.PlaneSigns.RemoveAt(index);
            if (index < shard.AngularRates.Count)
                shard.AngularRates.RemoveAt(index);
        }
    }

    internal static void PartitionShards(SeveredActor actor, SeverPlane plane)
    {
        nextShardsScratch.Clear();
        for (int i = 0; i < actor.Shards.Count; i++)
        {
            SeverShard shard = actor.Shards[i];
            if (nextShardsScratch.Count + actor.Shards.Count - i >= MaxShardCount)
            {
                shard.PlaneSigns.Add(0);
                shard.AngularRates.Add(0f);
                nextShardsScratch.Add(shard);
                continue;
            }

            SplitConvexByPlane(
                shard.Polygon,
                plane.AnchorLocal,
                plane.UnitNormal,
                1f,
                posHalfScratch
            );
            SplitConvexByPlane(
                shard.Polygon,
                plane.AnchorLocal,
                plane.UnitNormal,
                -1f,
                negHalfScratch
            );

            if (
                posHalfScratch.Count >= 3
                && negHalfScratch.Count >= 3
                && ComputeArea(posHalfScratch) >= MinShardArea
                && ComputeArea(negHalfScratch) >= MinShardArea
            )
            {
                nextShardsScratch.Add(SpawnChildShard(shard, posHalfScratch, 1));
                nextShardsScratch.Add(SpawnChildShard(shard, negHalfScratch, -1));
            }
            else
            {
                shard.PlaneSigns.Add(0);
                shard.AngularRates.Add(0f);
                nextShardsScratch.Add(shard);
            }
        }

        actor.Shards.Clear();
        actor.Shards.AddRange(nextShardsScratch);
        nextShardsScratch.Clear();
    }

    private static SeverShard SpawnChildShard(SeverShard parent, List<Vector2> poly, sbyte sign)
    {
        SeverShard child = new() { Polygon = poly.ToArray(), CenterOfMass = ComputeCentroid(poly) };
        child.PlaneSigns.AddRange(parent.PlaneSigns);
        child.AngularRates.AddRange(parent.AngularRates);
        child.PlaneSigns.Add(sign);
        child.AngularRates.Add(sign * Main.rand.NextFloat(0.015f, 0.045f));
        return child;
    }

    private static void SplitConvexByPlane(
        Vector2[] poly,
        Vector2 origin,
        Vector2 normal,
        float sign,
        List<Vector2> dst
    )
    {
        dst.Clear();
        int count = poly.Length;
        for (int i = 0; i < count; i++)
        {
            Vector2 p0 = poly[i];
            Vector2 p1 = poly[(i + 1) % count];
            float d0 = Vector2.Dot(p0 - origin, normal) * sign;
            float d1 = Vector2.Dot(p1 - origin, normal) * sign;

            if (d0 >= 0f)
                dst.Add(p0);

            if ((d0 >= 0f) != (d1 >= 0f))
            {
                float denom = d0 - d1;
                if (MathF.Abs(denom) > 1e-6f)
                    dst.Add(Vector2.Lerp(p0, p1, Math.Clamp(d0 / denom, 0f, 1f)));
            }
        }
    }

    private static float ComputeArea(List<Vector2> poly)
    {
        float twiceArea = 0f;
        int n = poly.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % n];
            twiceArea += a.X * b.Y - b.X * a.Y;
        }
        return Math.Abs(twiceArea) * 0.5f;
    }

    private static Vector2 ComputeCentroid(List<Vector2> poly)
    {
        float signed = 0f;
        Vector2 sum = Vector2.Zero;
        int n = poly.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % n];
            float det = a.X * b.Y - b.X * a.Y;
            signed += det;
            sum += (a + b) * det;
        }

        if (Math.Abs(signed) < 1e-4f)
        {
            Vector2 avg = Vector2.Zero;
            for (int i = 0; i < n; i++)
                avg += poly[i];
            return avg / Math.Max(n, 1);
        }

        return sum / (3f * signed);
    }

    internal static float SlideEase(int age, int holdTicks)
    {
        if (age < holdTicks)
            return 0f;

        float t = MathHelper.Clamp((age - holdTicks) / (float)SlideFrames, 0f, 1f);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    internal static void EvaluateShardMotion(
        SeveredActor actor,
        SeverShard shard,
        float reassembleFactor,
        out Vector2 shift,
        out float angle
    )
    {
        shift = Vector2.Zero;
        angle = 0f;
        const float slidePx = 22f;

        for (int i = 0; i < actor.Planes.Count; i++)
        {
            sbyte sign = i < shard.PlaneSigns.Count ? shard.PlaneSigns[i] : (sbyte)0;
            if (sign == 0)
                continue;

            SeverPlane plane = actor.Planes[i];
            float ease = SlideEase(actor.Age - plane.SpawnTick, plane.HoldTicks);
            shift += plane.UnitNormal * (sign * slidePx * ease);
            if (i < shard.AngularRates.Count)
                angle += shard.AngularRates[i] * ease;
        }

        if (reassembleFactor > 0f)
        {
            float keep = MathHelper.Clamp(1f - reassembleFactor, 0f, 1f);
            shift *= keep;
            angle *= keep;
        }
    }
}
