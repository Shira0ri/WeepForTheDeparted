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

    internal const int MiniCutCasterSlot = -2;
    private const int MaxPlanesPerActor = 12;
    private const int MaxMiniCutsPerActor = 4;
    private const float DefaultMiniCutScale = 0.55f;
    private const float PadFraction = 0.25f;
    private const float MinPadPx = 24f;
    private const float MaxPadPx = 160f;
    private const int MinTargetPx = 64;
    private const int MaxTargetPx = 1600;

    internal static readonly List<SeveredActor> Actors = new();
    internal static readonly Dictionary<
        (int Slot, int CasterSlot, uint CastId),
        RenderTarget2D
    > Targets = new();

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
        SeveredActor? miniCutFallback = null;
        for (int i = 0; i < Actors.Count; i++)
        {
            SeveredActor actor = Actors[i];
            if (actor.Slot != npcIndex)
                continue;

            if (
                actor.CastId != 0
                && (
                    Main.netMode == NetmodeID.SinglePlayer
                    || actor.CasterSlot == DomainNet.SelectedCaster
                )
            )
                return actor;

            if (actor.CastId == 0 && actor.CasterSlot != MiniCutCasterSlot)
                return actor;

            if (actor.CastId == 0 && miniCutFallback == null)
                miniCutFallback = actor;
        }
        return miniCutFallback;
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
        int age = 0,
        float seamIntensity = 1f
    )
    {
        if (
            Main.dedServ
            || npc == null
            || !npc.active
            || !float.IsFinite(cutPointWorld.X)
            || !float.IsFinite(cutPointWorld.Y)
            || !float.IsFinite(cutAngle)
            || !float.IsFinite(seamIntensity)
        )
            return false;

        bool trackLive =
            cast != 0
            || npc.boss
            || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]
            || npc.realLife >= 0
            || npc.type == NPCID.TargetDummy
            || !npc.noGravity
            || npc.velocity != Vector2.Zero;

        SeveredActor? actor = FindActor(npc.whoAmI, caster, cast);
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

        AppendPlane(actor, cutPointWorld, cutAngle, holdFrames, seamIntensity: seamIntensity);
        BackdateLastPlane(actor, age);
        return true;
    }

    public static bool TriggerMiniCut(
        NPC npc,
        float cutAngle,
        int durationTicks,
        int holdTicks = 2,
        float scale = DefaultMiniCutScale
    )
    {
        if (
            Main.dedServ
            || npc is null
            || !npc.active
            || durationTicks <= 0
            || !float.IsFinite(cutAngle)
        )
            return false;

        int clampedHold = Math.Clamp(holdTicks, 0, durationTicks);
        float safeScale = float.IsFinite(scale) && scale > 0f ? scale : DefaultMiniCutScale;
        uint generation = npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot)
            ? knot.SpawnGeneration
            : 0u;

        SeveredActor? actor = FindActor(npc.whoAmI, caster: MiniCutCasterSlot, cast: 0);
        if (actor == null || actor.TypeId != npc.type || actor.GenerationId != generation)
        {
            if (actor != null)
                DiscardActor(actor);

            actor = AllocateActor(
                npc,
                durationTicks,
                cast: 0,
                caster: MiniCutCasterSlot,
                generation: generation,
                age: 0,
                trackLive: true
            );
            Actors.Add(actor);
        }
        else
        {
            actor.MaxAge = Math.Max(actor.MaxAge, actor.Age + durationTicks);
            actor.FollowActor = true;
            actor.WorldPivot = npc.Center;
        }

        EnforceMiniCutCap(actor);
        AppendPlane(
            actor,
            npc.Center,
            cutAngle,
            clampedHold,
            durationTicks,
            safeScale,
            isMiniCut: true
        );
        return true;
    }

    internal static void BackdateLatestMiniCut(int slot, uint generation, int age)
    {
        SeveredActor? actor = FindActor(slot, caster: MiniCutCasterSlot, cast: 0);
        if (actor == null)
            return;

        if (generation != 0 && actor.GenerationId == 0)
            actor.GenerationId = generation;

        BackdateLastPlane(actor, age);
    }

    private static void BackdateLastPlane(SeveredActor actor, int age)
    {
        if (age <= 0 || actor.Planes.Count == 0)
            return;

        int lastIdx = actor.Planes.Count - 1;
        SeverPlane plane = actor.Planes[lastIdx];
        plane.SpawnTick = actor.Age - age;
        actor.Planes[lastIdx] = plane;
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

    private static SeveredActor? FindActor(int slot, int caster, uint cast)
    {
        for (int i = 0; i < Actors.Count; i++)
        {
            SeveredActor actor = Actors[i];
            if (actor.Slot == slot && actor.CasterSlot == caster && actor.CastId == cast)
                return actor;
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

    internal static void RemoveCast(int casterSlot, uint cast)
    {
        for (int i = Actors.Count - 1; i >= 0; i--)
        {
            if (Actors[i].CasterSlot == casterSlot && Actors[i].CastId == cast)
                DiscardActorAt(i);
        }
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
        int holdFrames = DefaultHoldFrames,
        uint cast = 0,
        int caster = -1,
        float seamIntensity = 1f,
        uint spawnGeneration = 0
    )
    {
        if (
            Main.dedServ
            || npc == null
            || !npc.active
            || !float.IsFinite(cutPointWorld.X)
            || !float.IsFinite(cutPointWorld.Y)
            || !float.IsFinite(cutAngle)
            || !float.IsFinite(seamIntensity)
        )
            return false;

        try
        {
            CollectGroup(npc, groupBuffer);
            if (groupBuffer.Count <= 1)
                return Trigger(
                    npc,
                    cutPointWorld,
                    cutAngle,
                    duration,
                    holdFrames,
                    cast,
                    caster,
                    generation: ResolveSpawnGeneration(npc, npc.whoAmI, spawnGeneration),
                    seamIntensity: seamIntensity
                );

            bool triggered = false;
            for (int i = 0; i < groupBuffer.Count; i++)
            {
                NPC part = groupBuffer[i];
                triggered |= Trigger(
                    part,
                    part.Center,
                    cutAngle,
                    duration,
                    holdFrames,
                    cast,
                    caster,
                    generation: ResolveSpawnGeneration(part, npc.whoAmI, spawnGeneration),
                    seamIntensity: seamIntensity
                );
            }
            return triggered;
        }
        finally
        {
            groupBuffer.Clear();
        }
    }

    private static uint ResolveSpawnGeneration(NPC part, int rootSlot, uint overrideGen)
    {
        if (overrideGen != 0 && part.whoAmI == rootSlot)
            return overrideGen;
        return part.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot) ? knot.SpawnGeneration : 0u;
    }

    private static void EmitSeverBurst(SeveredActor actor, SeverPlane plane)
    {
        if (!plane.IsMiniCut && Main.GameUpdateCount != lastAudioTick)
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

        float scale = plane.EffectiveScale;
        int sparkCount = plane.IsMiniCut ? 3 : 6;
        float dustScale = plane.IsMiniCut ? 1.0f : 1.4f;
        Vector2 along = new(-plane.UnitNormal.Y, plane.UnitNormal.X);
        float spread = Math.Min(actor.SnapshotWidth, actor.SnapshotHeight) * 0.35f * scale;
        for (int k = 0; k < sparkCount; k++)
        {
            Vector2 pos =
                actor.WorldPivot + plane.AnchorLocal + along * Main.rand.NextFloat(-spread, spread);
            Vector2 vel =
                plane.UnitNormal * Main.rand.NextFloat(2f, 5f) * (Main.rand.NextBool() ? 1f : -1f)
                + along * Main.rand.NextFloat(-1f, 1f);
            var spark = Dust.NewDustPerfect(pos, DustID.CrimsonTorch, vel, 100, default, dustScale);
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
                DiscardActorAt(i);
                continue;
            }

            NPC npc = Main.npc[actor.Slot];
            if (!IsActorValid(actor, npc))
            {
                DiscardActorAt(i);
                continue;
            }

            PruneExpiredPlanes(actor);
            if (actor.Planes.Count == 0 || (!actor.HasAnyTimedPlane && actor.Age >= actor.MaxAge))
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

    internal static bool IsGenerationMatch(uint actorGeneration, uint npcGeneration) =>
        actorGeneration == 0 || actorGeneration == npcGeneration;

    internal static bool IsCaptureGenerationMatch(
        uint actorGeneration,
        uint npcGeneration,
        bool isMultiplayerClient
    ) =>
        actorGeneration == 0
        || actorGeneration == npcGeneration
        || (isMultiplayerClient && npcGeneration == 0);

    private static bool IsActorValid(SeveredActor actor, NPC npc)
    {
        if (!npc.active || npc.type != actor.TypeId)
            return false;

        return IsCaptureGenerationMatch(
            actor.GenerationId,
            npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot) ? knot.SpawnGeneration : 0u,
            Main.netMode == NetmodeID.MultiplayerClient
        );
    }

    private static void PruneExpiredPlanes(SeveredActor actor)
    {
        for (int p = actor.Planes.Count - 1; p >= 0; p--)
        {
            SeverPlane plane = actor.Planes[p];
            if (plane.Duration > 0 && actor.Age - plane.SpawnTick >= plane.Duration)
                RemovePlaneAt(actor, p);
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
