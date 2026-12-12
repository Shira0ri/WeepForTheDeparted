using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public partial class NihilityDismember : ModSystem
{
    public const int DefaultDuration = 240;
    public const int DefaultHoldFrames = 14;
    public const int SlideFrames = 24;
    public const float MinShardArea = 20f;
    public const int MaxShardCount = 64;

    private const int MaxPlanesPerActor = 12;
    private const float PadFraction = 0.25f;
    private const float MinPadPx = 24f;
    private const float MaxPadPx = 160f;
    private const int MinTargetPx = 64;
    private const int MaxTargetPx = 1600;

    internal static readonly List<SeveredActor> Actors = new();
    internal static readonly Dictionary<(int Slot, uint CastId), RenderTarget2D> Targets = new();

    private static readonly List<NPC> groupBuffer = new();
    private static uint lastAudioTick;

    /// <summary>
    /// Normalized convergence [0, 1] pulling severed shards back together on sheath.
    /// </summary>
    public static float ReassembleFactor { get; set; }

    public static void SnapBackAll()
    {
        ReassembleFactor = 0f;
        DisposeAllSnapshots();
        Actors.Clear();
    }

    internal static SeveredActor? GetEntry(int npcIndex)
    {
        for (int i = 0; i < Actors.Count; i++)
        {
            SeveredActor actor = Actors[i];
            if (
                actor.Slot == npcIndex
                && (actor.CastId == 0 || actor.CasterSlot == DomainNet.SelectedCaster)
            )
                return actor;
        }
        return null;
    }

    public static bool IsDismembered(int npcIndex) => GetEntry(npcIndex) != null;

    public static bool Trigger(
        NPC npc,
        Vector2 cutPointWorld,
        float cutAngle,
        int duration = DefaultDuration,
        int holdFrames = DefaultHoldFrames,
        uint cast = 0,
        int caster = -1,
        uint generation = 0,
        int age = 0
    )
    {
        if (Main.dedServ || npc == null || !npc.active)
            return false;

        bool trackLive =
            cast != 0
            || npc.boss
            || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]
            || npc.realLife >= 0
            || npc.type == NPCID.TargetDummy
            || !npc.noGravity
            || npc.velocity != Vector2.Zero;

        SeveredActor? actor = FindActor(npc.whoAmI, cast);
        if (actor == null || actor.TypeId != npc.type || actor.GenerationId != generation)
        {
            if (actor != null)
                DiscardActor(actor);

            actor = AllocateActor(npc, duration, cast, caster, generation, age, trackLive);
            Actors.Add(actor);
        }
        else
        {
            actor.MaxAge = Math.Max(actor.MaxAge, actor.Age + duration - age);
            if (trackLive)
            {
                actor.FollowActor = true;
                actor.WorldPivot = npc.Center;
            }
        }

        AppendPlane(actor, cutPointWorld, cutAngle, holdFrames);
        if (age > 0 && actor.Planes.Count > 0)
        {
            int lastIdx = actor.Planes.Count - 1;
            SeverPlane plane = actor.Planes[lastIdx];
            plane.SpawnTick = actor.Age - age;
            actor.Planes[lastIdx] = plane;
        }
        return true;
    }

    private static SeveredActor? FindActor(int slot, uint cast)
    {
        for (int i = 0; i < Actors.Count; i++)
        {
            if (Actors[i].Slot == slot && Actors[i].CastId == cast)
                return Actors[i];
        }
        return null;
    }

    private static SeveredActor AllocateActor(
        NPC npc,
        int duration,
        uint cast,
        int caster,
        uint generation,
        int age,
        bool trackLive
    )
    {
        SeveredActor actor = new()
        {
            Slot = npc.whoAmI,
            TypeId = npc.type,
            MaxAge = duration,
            WorldPivot = npc.Center,
            CastId = cast,
            CasterSlot = caster,
            GenerationId = generation,
            Age = age,
            FollowActor = trackLive,
            BehindTiles = npc.behindTiles,
        };

        ComputeTargetBounds(npc, out int targetW, out int targetH);
        actor.SnapshotWidth = targetW;
        actor.SnapshotHeight = targetH;

        float halfW = targetW * 0.5f;
        float halfH = targetH * 0.5f;
        actor.Shards.Add(
            new SeverShard
            {
                Polygon =
                [
                    new Vector2(-halfW, -halfH),
                    new Vector2(halfW, -halfH),
                    new Vector2(halfW, halfH),
                    new Vector2(-halfW, halfH),
                ],
                CenterOfMass = Vector2.Zero,
            }
        );

        return actor;
    }

    internal static void RemoveCast(uint cast)
    {
        for (int i = Actors.Count - 1; i >= 0; i--)
        {
            if (Actors[i].CastId == cast)
                DiscardActorAt(i);
        }
    }

    public static void CollectGroup(NPC? root, IList<NPC> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        if (root == null || !root.active)
            return;

        int headIndex =
            root.realLife >= 0 && root.realLife < Main.maxNPCs && Main.npc[root.realLife].active
                ? root.realLife
                : root.whoAmI;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active)
                continue;

            if (
                candidate.whoAmI == headIndex
                || candidate.realLife == headIndex
                || candidate.whoAmI == root.whoAmI
            )
                output.Add(candidate);
        }
    }

    public static bool TriggerGroup(
        NPC npc,
        Vector2 cutPointWorld,
        float cutAngle,
        int duration = DefaultDuration,
        int holdFrames = DefaultHoldFrames
    )
    {
        if (npc == null || !npc.active)
            return false;

        CollectGroup(npc, groupBuffer);
        if (groupBuffer.Count <= 1)
            return Trigger(npc, cutPointWorld, cutAngle, duration, holdFrames);

        bool triggered = false;
        for (int i = 0; i < groupBuffer.Count; i++)
        {
            NPC part = groupBuffer[i];
            triggered |= Trigger(part, part.Center, cutAngle, duration, holdFrames);
        }
        groupBuffer.Clear();
        return triggered;
    }

    private static void EmitSeverBurst(SeveredActor actor, SeverPlane plane)
    {
        if (Main.GameUpdateCount != lastAudioTick)
        {
            lastAudioTick = Main.GameUpdateCount;
            SoundEngine.PlaySound(
                SoundID.Item71 with
                {
                    Pitch = 0.4f,
                    Volume = 0.65f,
                },
                actor.WorldPivot
            );
        }

        Vector2 along = new(-plane.UnitNormal.Y, plane.UnitNormal.X);
        float spread = Math.Min(actor.SnapshotWidth, actor.SnapshotHeight) * 0.35f;
        for (int k = 0; k < 6; k++)
        {
            Vector2 pos =
                actor.WorldPivot + plane.AnchorLocal + along * Main.rand.NextFloat(-spread, spread);
            Vector2 vel =
                plane.UnitNormal * Main.rand.NextFloat(2f, 5f) * (Main.rand.NextBool() ? 1f : -1f)
                + along * Main.rand.NextFloat(-1f, 1f);
            var spark = Dust.NewDustPerfect(pos, DustID.CrimsonTorch, vel, 100, default, 1.4f);
            spark.noGravity = true;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        for (int i = Actors.Count - 1; i >= 0; i--)
        {
            SeveredActor actor = Actors[i];
            actor.Age++;

            if ((uint)actor.Slot >= Main.maxNPCs)
            {
                Actors.RemoveAt(i);
                continue;
            }

            NPC npc = Main.npc[actor.Slot];
            if (
                !npc.active
                || npc.type != actor.TypeId
                || actor.Age >= actor.MaxAge
                || (
                    actor.CastId != 0
                    && npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
                        != actor.GenerationId
                )
            )
            {
                DiscardActorAt(i);
                continue;
            }

            if (actor.FollowActor)
                actor.WorldPivot = npc.Center;

            for (int p = 0; p < actor.Planes.Count; p++)
            {
                SeverPlane plane = actor.Planes[p];
                if (plane.HoldTicks > 0 && actor.Age - plane.SpawnTick == plane.HoldTicks)
                    EmitSeverBurst(actor, plane);
            }
        }
    }

    internal static void ResetSession()
    {
        SnapBackAll();
        groupBuffer.Clear();
        posHalfScratch.Clear();
        negHalfScratch.Clear();
        nextShardsScratch.Clear();
        lastAudioTick = 0;
        NihilityDismemberRender.ResetSession();
    }

    public override void OnWorldLoad() => ResetSession();

    public override void ClearWorld() => ResetSession();

    public override void OnWorldUnload() => ResetSession();

    public override void Unload() => ResetSession();
}
