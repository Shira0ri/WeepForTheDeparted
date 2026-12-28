using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalProjectiles;

public sealed partial class FleetingStepSystem : ModSystem
{
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Snapshot(
        WeepProjectileRef Ref,
        byte Phase,
        Vector2 Position,
        Vector2 Velocity,
        int Lifetime,
        float Rotation,
        short Frame,
        sbyte Direction,
        uint Revision,
        uint Tick,
        uint Lease = 0
    )
    {
        internal bool Valid =>
            Ref.Identity >= 0
            && Ref.Generation != 0
            && Ref.Type > 0
            && Ref.Type < ProjectileLoader.ProjectileCount
            && Phase <= 3
            && Lifetime > 0
            && float.IsFinite(Rotation)
            && Frame >= 0
            && Direction is >= -1 and <= 1;

        internal void Write(BinaryWriter writer)
        {
            Ref.Write(writer);
            writer.Write(Phase);
            writer.WriteVector(Position);
            writer.WriteVector(Velocity);
            writer.Write(Lifetime);
            writer.Write(Rotation);
            writer.Write(Frame);
            writer.Write(Direction);
        }

        internal static Snapshot Read(BinaryReader r, uint revision, uint tick, uint lease = 0) =>
            new(
                WeepProjectileRef.Read(r),
                r.ReadByte(),
                r.ReadFiniteVector(),
                r.ReadFiniteVector(),
                r.ReadInt32(),
                r.ReadSingle(),
                r.ReadInt16(),
                r.ReadSByte(),
                revision,
                tick,
                lease
            );

        internal bool ShouldApply(FleetingStepProjectile state, uint lastGen)
        {
            if (state.Generation == 0)
            {
                if (Phase is 0 or 3)
                    return false;

                return lastGen == 0 || WeepNet.Newer(Ref.Generation, lastGen);
            }

            return state.Generation != Ref.Generation
                ? WeepNet.Newer(Ref.Generation, state.Generation)
                : WeepNet.Newer(Revision, state.Revision)
                    || (Revision == state.Revision && WeepNet.Newer(Tick, state.SnapshotTick));
        }

        internal bool TryApply()
        {
            Projectile? projectile = Ref.ResolveMatchingIdentity();
            if (projectile == null)
                return Phase is 0 or 3;

            FleetingStepProjectile state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
            var identityKey = (Ref.Owner, Ref.Identity, Ref.Type);
            lastKnownGeneration.TryGetValue(identityKey, out uint lastGen);
            if (!ShouldApply(state, lastGen))
                return true;

            if (
                latestObservedGeneration == 0
                || WeepNet.Newer(Ref.Generation, latestObservedGeneration)
            )
                latestObservedGeneration = Ref.Generation;
            if (
                !lastKnownGeneration.ContainsKey(identityKey)
                && lastKnownGeneration.Count >= MaxTrackedGenerations
            )
                PruneLastKnownGenerations();
            lastKnownGeneration[identityKey] = Ref.Generation;
            state.Generation = Ref.Generation;
            state.Revision = Revision;
            state.SnapshotTick = Tick;
            state.Phase = Phase;
            state.Position = Position;
            state.Velocity = Velocity;
            state.Lifetime = Lifetime;
            state.Rotation = Rotation;
            state.Frame = Frame;
            state.Direction = Direction;
            state.Apply(projectile);
            return true;
        }
    }

    internal const int MaxLeaseDurationTicks = 180;
    private static uint revision,
        lease,
        nextGeneration,
        latestObservedGeneration,
        projectileRevision;
    private static byte phase;
    private static int remaining;
    private static readonly bool[] activeLeases = new bool[Main.maxPlayers];
    private static readonly bool[] expiredLeases = new bool[Main.maxPlayers];
    private static readonly List<Snapshot> outbound = new();
    private static readonly int MaxTrackedGenerations = Main.maxProjectiles * 2;
    private static readonly Dictionary<WeepProjectileRef, (Snapshot State, uint Queued)> pending =
        new();
    private static readonly Dictionary<
        (byte Owner, int Identity, int Type),
        uint
    > lastKnownGeneration = new();
    private static readonly HashSet<(byte Owner, int Identity, int Type)> activeKeysScratch = new();
    private static readonly List<(
        (byte Owner, int Identity, int Type) Key,
        uint Gen
    )> pruneScratch = new();
    private static readonly List<WeepProjectileRef> finished = new();

    internal static void CollectActiveKeys(HashSet<(byte Owner, int Identity, int Type)> activeKeys)
    {
        if (Main.projectile != null)
        {
            int limit = Math.Min(Main.projectile.Length, Main.maxProjectiles);
            for (int i = 0; i < limit; i++)
            {
                Projectile? p = Main.projectile[i];
                if (
                    p is { active: true }
                    && p.TryGetGlobalProjectile(out FleetingStepProjectile pState)
                    && pState.Generation != 0
                )
                    activeKeys.Add(((byte)p.owner, p.identity, p.type));
            }
        }
        foreach (WeepProjectileRef pendingRef in pending.Keys)
            activeKeys.Add((pendingRef.Owner, pendingRef.Identity, pendingRef.Type));
    }

    internal static void PruneLastKnownGenerations()
    {
        activeKeysScratch.Clear();
        CollectActiveKeys(activeKeysScratch);
        PruneLastKnownGenerationsCore(activeKeysScratch);
        activeKeysScratch.Clear();
    }

    internal static void PruneLastKnownGenerationsCore(
        HashSet<(byte Owner, int Identity, int Type)> activeKeys
    )
    {
        pruneScratch.Clear();
        foreach (var (key, gen) in lastKnownGeneration)
        {
            if (!activeKeys.Contains(key))
                pruneScratch.Add((key, gen));
        }

        uint anchor = latestObservedGeneration != 0 ? latestObservedGeneration : nextGeneration;
        int targetCount = Math.Max(0, MaxTrackedGenerations - 1);
        if (pruneScratch.Count > 0)
        {
            pruneScratch.Sort(
                (a, b) =>
                {
                    uint ageA = unchecked(anchor - a.Gen);
                    uint ageB = unchecked(anchor - b.Gen);
                    return ageB.CompareTo(ageA);
                }
            );
            int removeTarget = Math.Min(
                pruneScratch.Count,
                Math.Max(lastKnownGeneration.Count - targetCount, pruneScratch.Count / 4)
            );
            for (int i = 0; i < removeTarget; i++)
                lastKnownGeneration.Remove(pruneScratch[i].Key);
        }

        if (lastKnownGeneration.Count >= MaxTrackedGenerations)
        {
            (byte Owner, int Identity, int Type) oldestKey = default;
            uint oldestAge = 0;
            bool found = false;
            foreach (var (key, gen) in lastKnownGeneration)
            {
                uint age = unchecked(anchor - gen);
                if (!found || age > oldestAge)
                {
                    oldestKey = key;
                    oldestAge = age;
                    found = true;
                }
            }
            if (found)
                lastKnownGeneration.Remove(oldestKey);
        }

        pruneScratch.Clear();
    }

    internal static bool Frozen => FleetingStepState.Frozen;

    private static void SetPhase(byte value)
    {
        phase = value;
        FleetingStepState.Frozen = value == 1;
    }

    public override void Load()
    {
        NihilityTimeStopState.SetExternalProjectileControl(static projectile =>
            projectile.TryGetGlobalProjectile(out FleetingStepProjectile state) && state.Controlled
        );
        FleetingStepState.SetEnrollHandler(static projectile =>
        {
            if (projectile.TryGetGlobalProjectile(out FleetingStepProjectile state))
                Enroll(projectile, state);
        });
    }

    internal static void WindowExpired(int player)
    {
        if ((uint)player < expiredLeases.Length)
            expiredLeases[player] = true;
    }

    internal static void OnPlayerDisconnect(int player)
    {
        if ((uint)player >= activeLeases.Length)
            return;
        activeLeases[player] = false;
        expiredLeases[player] = false;
    }

    internal static void WindowStarted() => RefreshLease();

    public override void ClearWorld()
    {
        revision = lease = nextGeneration = latestObservedGeneration = projectileRevision = 0;
        SetPhase(0);
        remaining = 0;
        Array.Clear(activeLeases);
        Array.Clear(expiredLeases);
        outbound.Clear();
        pending.Clear();
        lastKnownGeneration.Clear();
        activeKeysScratch.Clear();
        pruneScratch.Clear();
        finished.Clear();
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void Unload()
    {
        NihilityTimeStopState.SetExternalProjectileControl(null);
        FleetingStepState.Unload();
        ClearWorld();
    }

    private static void ExtendOrStartLease(int maxRemaining)
    {
        bool started = !Frozen;
        if (started)
            lease++;
        SetPhase(1);
        int clamped = Math.Min(maxRemaining, MaxLeaseDurationTicks);
        bool extended = clamped > remaining;
        remaining = clamped;
        if (started || extended)
            SendLease();
    }

    private static void RefreshLease()
    {
        int maxRemaining = 0;
        bool allExpired = true;
        bool hadActiveLease = false;
        for (int i = 0; i < activeLeases.Length; i++)
        {
            if (!activeLeases[i])
                continue;
            hadActiveLease = true;
            allExpired &= expiredLeases[i];
        }
        Array.Clear(activeLeases);
        foreach (Player player in Main.ActivePlayers)
        {
            int slowTimer = FleetingStepState.QueryPlayerSlowTimer(player);
            if (!player.dead && !player.ghost && slowTimer > 0)
            {
                activeLeases[player.whoAmI] = true;
                maxRemaining = Math.Max(maxRemaining, slowTimer);
            }
        }

        Array.Clear(expiredLeases);
        if (maxRemaining > 0)
        {
            ExtendOrStartLease(maxRemaining);
            return;
        }

        if (!Frozen)
            return;

        SetPhase(hadActiveLease && allExpired ? (byte)2 : (byte)0);
        remaining = 0;
        SendLease();

        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            FleetingStepProjectile state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
            if (state.Phase != 1)
                continue;

            state.Phase = phase;
            if (phase == 2)
            {
                state.Lifetime = Math.Min(state.Lifetime, 60);
                state.Velocity = Vector2.Zero;
            }
            state.Apply(projectile);
            Queue(projectile, state);
        }
    }

    internal static void FinishDroppingPhaseIfIdle(bool anyActivePhase2)
    {
        if (phase != 2 || anyActivePhase2)
            return;

        SetPhase(0);
        remaining = 0;
        SendLease();
    }

    public override void PreUpdateProjectiles()
    {
        if (WeepNet.Authority && !NihilityTimeStopState.IsFrozen)
            RefreshLease();

        if (NihilityTimeStopState.IsFrozen)
            return;

        bool anyPhase2 = false;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            FleetingStepProjectile state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
            if (state.Phase != 2)
                continue;

            anyPhase2 = true;
            state.Velocity.Y = Math.Min(12f, state.Velocity.Y + 0.35f);
            Vector2 step = Collision.TileCollision(
                state.Position,
                state.Velocity,
                projectile.width,
                projectile.height,
                true,
                true
            );
            state.Position += step;
            if (--state.Lifetime <= 0 || step != state.Velocity)
            {
                if (WeepNet.Authority)
                {
                    state.Lifetime = 1;
                    state.Phase = 3;
                    Queue(projectile, state);
                    state.Apply(projectile);
                    continue;
                }
                state.Lifetime = 1;
            }
            state.Apply(projectile);
        }

        if (WeepNet.Authority)
            FinishDroppingPhaseIfIdle(anyPhase2);
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendBatch(outbound);
            outbound.Clear();
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (remaining > 0)
                remaining--;
            foreach (var (reference, entry) in pending)
            {
                if (
                    unchecked(WeepNet.Tick - entry.Queued) > 120
                    || (entry.State.Lease != 0 && WeepNet.Newer(lease, entry.State.Lease))
                )
                    finished.Add(reference);
                else if (
                    (entry.State.Lease == 0 || !WeepNet.Newer(entry.State.Lease, lease))
                    && entry.State.TryApply()
                )
                    finished.Add(reference);
            }

            foreach (WeepProjectileRef reference in finished)
                pending.Remove(reference);
            finished.Clear();
        }
    }

    internal static void Enroll(Projectile p, FleetingStepProjectile state)
    {
        if (++nextGeneration == 0)
            nextGeneration = 1;
        state.Generation = nextGeneration;
        state.Phase = 1;
        state.Position = p.position;
        state.Velocity = p.velocity;
        state.Lifetime = Math.Max(1, p.timeLeft);
        state.Rotation = p.rotation;
        state.Frame = (short)Math.Clamp(p.frame, 0, short.MaxValue);
        state.Direction = (sbyte)Math.Clamp(p.spriteDirection, -1, 1);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, number: p.whoAmI);
        Queue(p, state);
    }

    private static Snapshot Capture(Projectile p, FleetingStepProjectile state) =>
        new(
            new((byte)p.owner, p.identity, p.type, state.Generation),
            state.Phase,
            state.Position,
            state.Velocity,
            state.Lifetime,
            state.Rotation,
            state.Frame,
            state.Direction,
            0,
            0
        );

    private static void Queue(Projectile p, FleetingStepProjectile state)
    {
        if (Main.netMode == NetmodeID.Server)
            outbound.Add(Capture(p, state));
    }
}
