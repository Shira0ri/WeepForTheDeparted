using System;
using System.IO;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Networking;

internal static class UltimateNet
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct State(
        byte Slot,
        uint Session,
        uint Cast,
        uint Revision,
        uint Tick,
        byte Owner,
        int Identity,
        int Type,
        uint Generation,
        byte Phase,
        byte Stage,
        sbyte Facing,
        Vector2 FreezePosition,
        Vector2 Origin,
        ushort Timer,
        ushort SwingTimer,
        ushort SwingDuration,
        ushort SheathTimer,
        ushort SlashingRemaining,
        ushort Hitstop,
        byte SwingType,
        byte Flags,
        Vector2 StageXY,
        float StageZ,
        float StageLean,
        Vector2 SheathXY,
        float SheathZ,
        float SheathLean,
        float CinematicSpeed,
        Vector2 ResurgeAnchor
    );

    internal const ushort MaxSlashingRemaining = 540;

    private static readonly State[] states = new State[Main.maxPlayers];
    private static readonly uint[] receiptTicks = new uint[Main.maxPlayers];

    internal static void Clear()
    {
        Array.Clear(states);
        Array.Clear(receiptTicks);
    }

    internal static bool HasActiveForOwner(int owner) =>
        CasterProjectile.Find<SlashedDreamUltimate>(owner) != null;

    internal static bool IsSilencingMusic(int casterSlot) =>
        CasterProjectile.Find<SlashedDreamUltimate>(casterSlot) is { Timer: >= 60 };

    internal static void PublishAll()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is SlashedDreamUltimate ultimate)
                ultimate.Publish();
        }
    }

    internal static uint EstimateAge(uint birth, int caster, uint fallbackAge = 0)
    {
        if ((uint)caster >= (uint)states.Length)
            return Math.Min(fallbackAge, 600u);
        State state = states[caster];
        if (state.Cast == 0)
            return Math.Min(fallbackAge, 600u);
        int age = unchecked((int)(state.Tick + (WeepNet.Tick - receiptTicks[caster]) - birth));
        return (uint)Math.Clamp(age, 0, 600);
    }

    internal static void Receive(BinaryReader r)
    {
        State state = ReadState(r);
        if (!WeepNet.Complete(r) || !IsValidState(state))
            return;

        State previous = states[state.Slot];
        if (!IsNewerState(in previous, in state))
            return;

        states[state.Slot] = state;
        receiptTicks[state.Slot] = WeepNet.Tick;
        if (state.Phase == 0 || (state.Flags & 2) != 0)
            DismemberNet.EndCast(state.Slot, state.Cast);
    }

    private static bool IsNewerState(in State previous, in State incoming)
    {
        if (previous.Cast == 0)
            return true;
        if (previous.Session != incoming.Session)
            return WeepNet.Newer(incoming.Session, previous.Session);
        if (previous.Cast != incoming.Cast)
            return WeepNet.Newer(incoming.Cast, previous.Cast);
        return WeepNet.Newer(incoming.Revision, previous.Revision);
    }

    private static State ReadState(BinaryReader r) =>
        new(
            r.ReadByte(),
            r.ReadUInt32(),
            r.ReadUInt32(),
            r.ReadUInt32(),
            r.ReadUInt32(),
            r.ReadByte(),
            r.ReadInt32(),
            r.ReadInt32(),
            r.ReadUInt32(),
            r.ReadByte(),
            r.ReadByte(),
            r.ReadSByte(),
            r.ReadFiniteVector(),
            r.ReadFiniteVector(),
            r.ReadUInt16(),
            r.ReadUInt16(),
            r.ReadUInt16(),
            r.ReadUInt16(),
            r.ReadUInt16(),
            r.ReadUInt16(),
            r.ReadByte(),
            r.ReadByte(),
            r.ReadFiniteVector(),
            r.ReadSingle(),
            r.ReadSingle(),
            r.ReadFiniteVector(),
            r.ReadSingle(),
            r.ReadSingle(),
            r.ReadSingle(),
            r.ReadFiniteVector()
        );

    internal static bool IsValidState(State state) =>
        state.Slot < Main.maxPlayers
        && state.Session != 0
        && state.Cast != 0
        && state.Phase <= 4
        && state.Stage <= 4
        && state.Facing is -1 or 1
        && state.SwingType <= 3
        && state.Flags <= 15
        && state.Timer <= 1200
        && state.SwingTimer <= 120
        && state.SwingDuration <= 120
        && state.SheathTimer <= 250
        && state.SlashingRemaining <= MaxSlashingRemaining
        && state.Hitstop <= 30
        && float.IsFinite(state.StageZ)
        && float.IsFinite(state.StageLean)
        && float.IsFinite(state.SheathZ)
        && float.IsFinite(state.SheathLean)
        && float.IsFinite(state.CinematicSpeed)
        && state.CinematicSpeed >= ChrysosAnimSpeed.MinCinematicSpeed
        && state.CinematicSpeed <= ChrysosAnimSpeed.MaxCinematicSpeed
        && (
            state.Phase == 0
                ? state.Identity == -1
                    && state.Owner == 0
                    && state.Type == 0
                    && state.Generation == 0
                : state.Owner == Main.maxPlayers
                    && state.Identity >= 0
                    && state.Type
                        == Terraria.ModLoader.ModContent.ProjectileType<SlashedDreamUltimate>()
                    && state.Generation != 0
        );

    internal static bool TryGet(
        SlashedDreamUltimate ultimate,
        uint replicaRevision,
        out State state,
        out int elapsed
    )
    {
        int slot = CasterProjectile.Slot(ultimate.Projectile);
        elapsed = 0;
        state = (uint)slot < Main.maxPlayers ? states[slot] : default;
        if (
            state.Cast == 0
            || state.Cast != ultimate.CastId
            || !WeepNet.Newer(state.Revision, replicaRevision)
            || ultimate.Owner?.GetModPlayer<NaughtPlayer>() is not { } caster
            || !caster.MatchesActiveSession(state.Session)
        )
            return false;

        if (
            state.Phase != 0
            && (
                state.Identity != ultimate.Projectile.identity
                || state.Generation != CasterProjectile.Generation(ultimate.Projectile)
            )
        )
            return false;
        elapsed = (int)Math.Min(120, unchecked(WeepNet.Tick - receiptTicks[slot]));
        return true;
    }
}
