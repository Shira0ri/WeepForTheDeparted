using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

public sealed partial class CasterProjectile : GlobalProjectile
{
    private static uint nextGeneration;
    private int casterSlot = -1;
    private uint casterSession,
        generation,
        revision;
    private bool pendingSpawn;

    public override bool InstancePerEntity => true;

    internal static bool IsWeep(ModProjectile projectile) => projectile is IWeepCasterProjectile;

    public override bool AppliesToEntity(Projectile projectile, bool lateInstantiation)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        return lateInstantiation && projectile.ModProjectile is IWeepCasterProjectile;
    }

    internal static void ResetGenerations() => nextGeneration = 0;

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "StatusNPC")]
    private static extern void InvokeStatusNpc(Projectile projectile, int npcIndex);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "TryDoingOnHitEffects")]
    private static extern void InvokeTryDoingOnHitEffects(Projectile projectile, Entity target);

    public override void Load()
    {
        WeepProjectileGeneration.SetResolver(Generation);
        On_MessageBuffer.GetData += ScopeMessageBuffer;
    }

    internal static void ApplyNativeContactEffects(Projectile projectile, Player caster, NPC target)
    {
        int networkOwner = projectile.owner;
        projectile.owner = caster.whoAmI;
        try
        {
            InvokeStatusNpc(projectile, target.whoAmI);
            if (target.life > 5)
                InvokeTryDoingOnHitEffects(projectile, target);
        }
        finally
        {
            projectile.owner = networkOwner;
        }
    }

    public override void Unload()
    {
        WeepProjectileGeneration.SetResolver(null);
        On_MessageBuffer.GetData -= ScopeMessageBuffer;
    }

    private static void ScopeMessageBuffer(
        On_MessageBuffer.orig_GetData orig,
        MessageBuffer buffer,
        int start,
        int length,
        out int messageType
    )
    {
        if (
            Main.netMode == NetmodeID.Server
            && (uint)buffer.whoAmI < Main.maxPlayers
            && length >= 4
            && start >= 0
            && start <= buffer.readBuffer.Length - length
        )
        {
            ReadOnlySpan<byte> data = buffer.readBuffer.AsSpan(start, length);
            if (data[0] == MessageID.SyncProjectile && data.Length >= 22)
            {
                // SyncProjectile carries identity, position, velocity, owner, then projectile type.
                int type = BinaryPrimitives.ReadInt16LittleEndian(data[20..]);
                if (
                    type > 0
                    && type < ProjectileLoader.ProjectileCount
                    && IsWeep(ProjectileLoader.GetProjectile(type))
                )
                {
                    messageType = data[0];
                    return;
                }
            }

            if (data[0] == MessageID.KillProjectile && data[3] == Main.maxPlayers)
            {
                int identity = BinaryPrimitives.ReadInt16LittleEndian(data[1..]);
                foreach (Projectile projectile in Main.ActiveProjectiles)
                {
                    if (
                        projectile.owner != Main.maxPlayers
                        || (short)projectile.identity != identity
                        || !IsWeep(projectile.ModProjectile)
                    )
                        continue;
                    messageType = data[0];
                    return;
                }
            }
        }

        orig(buffer, start, length, out messageType);
    }

    internal static int Slot(Projectile projectile)
    {
        if (projectile.TryGetGlobalProjectile(out CasterProjectile state) && state.casterSlot >= 0)
            return state.casterSlot;

        return (uint)projectile.owner < Main.maxPlayers ? projectile.owner : -1;
    }

    internal static Player? GetCaster(Projectile projectile)
    {
        int slot = Slot(projectile);
        if ((uint)slot >= Main.maxPlayers)
            return null;

        Player player = Main.player[slot];
        if (
            Main.netMode != NetmodeID.SinglePlayer
            && projectile.TryGetGlobalProjectile(out CasterProjectile state)
            && player?.GetModPlayer<NaughtPlayer>() is { } naught
            && !naught.MatchesActiveSession(state.casterSession)
        )
            return null;

        return player;
    }

    internal static T? Find<T>(int caster)
        where T : ModProjectile
    {
        if (Main.projectile is null)
            return null;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (
                Main.projectile[i] is { active: true, ModProjectile: T controller } projectile
                && Slot(projectile) == caster
            )
                return controller;
        }
        return null;
    }

    internal static uint Generation(Projectile p) =>
        p.TryGetGlobalProjectile(out CasterProjectile state) ? state.generation : 0;

    internal static uint Session(Projectile p) =>
        p.TryGetGlobalProjectile(out CasterProjectile state) ? state.casterSession : 0;

    internal static void EnforceCap(int ownerWhoAmI, int projectileType, int maxActive)
    {
        if (projectileType <= 0 || maxActive <= 0)
            return;

        int activeCount = 0;
        Projectile? oldest = null;
        int minTimeLeft = int.MaxValue;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && Slot(p) == ownerWhoAmI && p.type == projectileType)
            {
                activeCount++;
                if (p.timeLeft < minTimeLeft)
                {
                    minTimeLeft = p.timeLeft;
                    oldest = p;
                }
            }
        }

        if (activeCount >= maxActive && oldest != null)
            oldest.Kill();
    }

    internal static void EnforceNeedleCap(int ownerWhoAmI) =>
        EnforceCap(
            ownerWhoAmI,
            WeepProjectileKinds.BloodBlossomNeedleType,
            WeepBalance.BladesongMaxActiveNeedlesPerPlayer
        );

    internal static int RootNpcIndex(NPC? npc)
    {
        if (npc == null)
            return -1;
        return (uint)npc.realLife < (uint)Main.maxNPCs ? npc.realLife : npc.whoAmI;
    }

    internal static int Spawn(
        IEntitySource source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback,
        int owner,
        float ai0 = 0,
        float ai1 = 0,
        float ai2 = 0
    )
    {
        if (!WeepNet.Authority || (uint)owner >= Main.maxPlayers)
            return Main.maxProjectiles;

        int index = Projectile.NewProjectile(
            source,
            position,
            velocity,
            type,
            damage,
            knockback,
            Main.netMode == NetmodeID.Server ? Main.maxPlayers : owner,
            ai0,
            ai1,
            ai2
        );
        if (
            index < Main.maxProjectiles
            && Main.projectile[index].TryGetGlobalProjectile(out CasterProjectile state)
        )
        {
            var player = Main.player[owner].GetModPlayer<NaughtPlayer>();
            player.EnsureSession();
            state.casterSlot = owner;
            state.casterSession = player.NetworkSession;
            if (++nextGeneration == 0)
                nextGeneration = 1;
            state.generation = nextGeneration;
            state.pendingSpawn = Main.netMode == NetmodeID.Server;
            Main.projectile[index].netUpdate = true;
        }
        return index;
    }

    internal static Projectile? Spawn<T>(
        IEntitySource source,
        Vector2 position,
        Vector2 velocity,
        int damage,
        float knockback,
        int owner,
        out T? modProj,
        int critChance = 0,
        float ai0 = 0,
        float ai1 = 0,
        float ai2 = 0
    )
        where T : ModProjectile
    {
        int index = Spawn(
            source,
            position,
            velocity,
            ModContent.ProjectileType<T>(),
            damage,
            knockback,
            owner,
            ai0,
            ai1,
            ai2
        );
        if (index < 0 || index >= Main.maxProjectiles)
        {
            modProj = null;
            return null;
        }

        Projectile proj = Main.projectile[index];
        if (critChance > 0)
            proj.CritChance = critChance;
        modProj = proj.ModProjectile as T;
        return proj;
    }

    internal static void FlushSpawns()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (
                !projectile.TryGetGlobalProjectile(out CasterProjectile state)
                || !state.pendingSpawn
            )
                continue;
            state.pendingSpawn = false;
            NetMessage.SendData(MessageID.SyncProjectile, number: projectile.whoAmI);
        }
    }

    internal static Projectile? SpawnDirect(
        IEntitySource source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback,
        int owner,
        float ai0 = 0,
        float ai1 = 0
    )
    {
        int index = Spawn(source, position, velocity, type, damage, knockback, owner, ai0, ai1);
        return index < Main.maxProjectiles ? Main.projectile[index] : null;
    }

    public override void SetDefaults(Projectile projectile)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        projectile.netImportant = true;
    }

    internal void WriteHeader(Projectile projectile, BinaryWriter writer)
    {
        writer.Write((byte)(casterSlot < 0 ? 255 : casterSlot));
        writer.Write(casterSession);
        writer.Write(generation);
        writer.Write(++revision);
        writer.Write(WeepNet.Tick);
        writer.Write(projectile.timeLeft);
        writer.Write(projectile.CritChance);
    }

    internal const int MaxSyncedLifetimeTicks = 36000;
    internal const int MaxSyncedCritChance = 1000;

    internal static bool AreHeaderBoundsValid(int lifetime, int crit) =>
        lifetime is >= 0 and <= MaxSyncedLifetimeTicks && crit is >= 0 and <= MaxSyncedCritChance;

    internal bool ReadHeader(Projectile projectile, BinaryReader reader)
    {
        byte slot = reader.ReadByte();
        uint session = reader.ReadUInt32(),
            spawn = reader.ReadUInt32(),
            rev = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        int lifetime = reader.ReadInt32(),
            crit = reader.ReadInt32();
        if (
            WeepNet.Authority
            || slot >= Main.maxPlayers
            || session == 0
            || spawn == 0
            || !AreHeaderBoundsValid(lifetime, crit)
            || (
                generation == spawn
                    ? !WeepNet.Newer(rev, revision)
                    : generation != 0 && !WeepNet.Newer(spawn, generation)
            )
        )
            return false;

        casterSlot = slot;
        casterSession = session;
        generation = spawn;
        revision = rev;
        projectile.timeLeft = Math.Max(1, lifetime);
        projectile.CritChance = crit;
        return true;
    }

    public override bool PreAI(Projectile projectile)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        if (Main.netMode == NetmodeID.SinglePlayer)
            return true;

        Player? player = GetCaster(projectile);
        if (player is { active: true, dead: false })
            return true;

        if (WeepNet.Authority)
        {
            if (projectile.ModProjectile is IWeepCasterProjectile weep)
                weep.OnCasterLost();
            projectile.Kill();
        }
        else if (projectile.timeLeft < 2)
            projectile.timeLeft = 2;
        return false;
    }
}
