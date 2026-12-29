using System;
using System.IO;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public sealed partial class VoidFissure
    : WeepProjectile,
        IVolumetricMistEmitter,
        WeepBalance.IDomainEligibleProjectile
{
    bool IVolumetricMistEmitter.TryGetVolumetricMistRegion(
        out Vector2 worldCenter,
        out float worldRadius
    )
    {
        worldCenter = Projectile.Center;
        worldRadius = PullRadius;
        return true;
    }

    public const int PortalLifetime = 540; // 9.0 seconds @ 60 ticks/sec
    public const float PullRadius = 220f;
    public const float CoreHoldRadius = 26f;
    private const float QuadToRadiusRatio = 155f / 115f;
    public const int HitCooldownTicks = 24; // 2.5 hits/sec (22 hits over 9s)
    public const float SlowRatio = 0.35f;
    public const float FallbackBossSearchRange = 1800f;

    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.VoidFissure | WeepBalance.ProjectileKind.TrueUltimateStrike;

    private static readonly uint[] lastPullTick = new uint[Main.maxPlayers * Main.maxNPCs];
    private static readonly uint[] lastSlowTick = new uint[Main.maxPlayers * Main.maxNPCs];
    private static readonly uint[] lastDamageTick = new uint[Main.maxPlayers * Main.maxNPCs];
    private static readonly uint[] npcGenerations = new uint[Main.maxPlayers * Main.maxNPCs];
    private static uint cooldownWorldGeneration;

    public DomainEligibilityParams DomainEligibilityParams { get; set; }
    private Vector2 anchorCenter;
    private Vector2 drift;
    private float portalSeed;
    private float portalRotation;
    private int age;
    private bool initialized;

    private bool IsFallbackPortal => Projectile.ai[0] >= 0.5f;

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    public override void Unload() => ClearCooldowns();

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = PortalLifetime;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = HitCooldownTicks;
    }

    public override bool? CanDamage() => false;

    public override bool ShouldUpdatePosition() => false;

    public void Init(
        Vector2 portalCenter,
        float seed = 0f,
        float rotation = 0f,
        bool isFallbackPortal = false
    )
    {
        anchorCenter = portalCenter;
        Projectile.Center = portalCenter;
        portalSeed = seed > 0f ? seed : Main.rand.NextFloat(0.25f, 12f);
        portalRotation = rotation;
        if (isFallbackPortal)
        {
            Projectile.ai[0] = 1f;
        }
        initialized = true;
    }

    private static void EnsureCooldownWorldGeneration()
    {
        if (cooldownWorldGeneration != WeepBalance.WorldGeneration)
            ClearCooldowns();
    }

    internal static void ClearCooldowns()
    {
        Array.Clear(lastPullTick);
        Array.Clear(lastSlowTick);
        Array.Clear(lastDamageTick);
        Array.Clear(npcGenerations);
        cooldownWorldGeneration = WeepBalance.WorldGeneration;
    }

    internal override void WriteState(BinaryWriter writer)
    {
        writer.WriteVector(anchorCenter);
        writer.WriteVector(drift);
        writer.Write(portalSeed);
        writer.Write(portalRotation);
        writer.Write((ushort)age);
        writer.Write((byte)(IsFallbackPortal ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        Vector2 anchor = reader.ReadFiniteVector(),
            velocity = reader.ReadFiniteVector();
        float seed = reader.ReadSingle(),
            rotation = reader.ReadSingle();
        ushort elapsed = reader.ReadUInt16();
        byte flags = reader.ReadByte();
        if (
            !accepted
            || !float.IsFinite(seed)
            || !float.IsFinite(rotation)
            || elapsed > PortalLifetime
            || flags > 1
        )
            return;

        anchorCenter = anchor;
        Projectile.Center = anchor;
        drift = velocity;
        portalSeed = seed;
        portalRotation = rotation;
        age = elapsed;
        Projectile.ai[0] = flags;
        Projectile.timeLeft = Math.Max(1, PortalLifetime - elapsed);
        initialized = true;
    }

    public override void AI()
    {
        if (!initialized)
        {
            Init(Projectile.Center);
        }
        else
        {
            float driftSpeed = WeepBalance.Active.VoidHorizonFallbackDriftSpeed;
            drift = WeepNet.Authority || NihilityTimeStopSystem.IsFrozen ? Vector2.Zero : drift;
            if (
                WeepNet.Authority
                && IsFallbackPortal
                && driftSpeed > 0f
                && !NihilityTimeStopSystem.IsFrozen
            )
            {
                NPC? nearestBoss = FindNearestBoss(anchorCenter, FallbackBossSearchRange);
                if (nearestBoss != null)
                {
                    Vector2 toBoss = nearestBoss.Center - anchorCenter;
                    float dist = toBoss.Length();
                    if (dist > 1f)
                    {
                        float step = Math.Min(driftSpeed, dist);
                        drift = (toBoss / dist) * step;
                    }
                }
            }
            anchorCenter += drift;
            Projectile.Center = anchorCenter;
        }

        age++;

        NaughtPlayer? naughtPlayer =
            Owner != null && Owner.active ? Owner.GetModPlayer<NaughtPlayer>() : null;
        bool canStrike = WeepNet.Authority;
        if (Main.netMode == NetmodeID.Server && age % 10 == 0 && IsFallbackPortal)
            Projectile.netUpdate = true;

        float damageRadius = WeepBalance.Active.VoidHorizonRadiusPx;
        ProcessTargets(canStrike, naughtPlayer, damageRadius);

        // Ambient inward-spiraling void sparks
        if (!Main.dedServ && Main.rand.NextBool(3))
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            float spawnDist = Main.rand.NextFloat(damageRadius * 0.55f, PullRadius * 0.85f);
            Vector2 offset = angle.ToRotationVector2() * spawnDist;
            Vector2 inwardVel =
                (-offset).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(1.8f, 3.6f)
                + new Vector2(-offset.Y, offset.X).SafeNormalize(Vector2.Zero) * 1.1f;
            Color col = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(238, 26, 56);
            WeepParticles.Spawn<VoidSparkPrt>(anchorCenter + offset, inwardVel, col, 0.65f);
        }

        if (!Main.dedServ)
            UpdatePortalVisuals(damageRadius);
    }

    private void UpdatePortalVisuals(float damageRadius)
    {
        Lighting.AddLight(anchorCenter, new Vector3(0.38f, 0.06f, 0.30f));
        float openIn = age <= 1 ? 0.24f : MathHelper.Clamp(age / 18f, 0f, 1f);
        openIn = openIn * openIn * (3f - 2f * openIn);
        float closeOut = MathHelper.Clamp(Projectile.timeLeft / 22f, 0f, 1f);
        float scale = openIn * closeOut;
        if (scale <= 0.05f)
            return;
        ChrysosBlackHoleLensing.QueueSingularity(
            new ChrysosBlackHoleLensingParams(
                anchorCenter,
                damageRadius * 0.26f * scale,
                1.05f * scale,
                0.34f,
                new Vector3(0.68f, 0.14f, 1.15f) * 0.45f * scale
            )
        );
    }

    private static void SyncNpcGeneration(int slotIndex, uint generation)
    {
        if (npcGenerations[slotIndex] != generation)
        {
            npcGenerations[slotIndex] = generation;
            lastPullTick[slotIndex] = lastSlowTick[slotIndex] = lastDamageTick[slotIndex] = 0;
        }
    }

    private static bool TryConsumeDamageCooldownSlot(int slotIndex, uint tickStamp)
    {
        if (
            lastDamageTick[slotIndex] != 0
            && tickStamp - lastDamageTick[slotIndex] < HitCooldownTicks
        )
            return false;

        lastDamageTick[slotIndex] = tickStamp;
        return true;
    }

    internal static bool TryConsumeDamageCooldown(
        int ownerSlot,
        int npcIndex,
        uint generation,
        uint tickStamp
    )
    {
        EnsureCooldownWorldGeneration();
        if ((uint)ownerSlot >= Main.maxPlayers || (uint)npcIndex >= Main.maxNPCs)
            return false;

        int slotIndex = ownerSlot * Main.maxNPCs + npcIndex;
        SyncNpcGeneration(slotIndex, generation);
        return TryConsumeDamageCooldownSlot(slotIndex, tickStamp);
    }

    private void ProcessTargets(bool canStrike, NaughtPlayer? naughtPlayer, float damageRadius)
    {
        if (!canStrike)
            return;

        EnsureCooldownWorldGeneration();
        int ownerSlot = CasterProjectile.Slot(Projectile);
        if ((uint)ownerSlot >= Main.maxPlayers)
            return;

        float pullRadiusSq = PullRadius * PullRadius;
        float dmgRadiusSq = damageRadius * damageRadius;
        uint currentTick = Main.GameUpdateCount;
        uint tickStamp = currentTick + 1u;
        int slotBase = ownerSlot * Main.maxNPCs;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly)
                continue;

            int slotIndex = slotBase + i;
            uint generation = npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
            SyncNpcGeneration(slotIndex, generation);

            bool isDummy = npc.type == NPCID.TargetDummy;
            if (npc.dontTakeDamage && !isDummy)
                continue;

            Vector2 closestPoint = npc.Hitbox.ClosestPointInRect(anchorCenter);
            float closestDistSq = Vector2.DistanceSquared(anchorCenter, closestPoint);
            float centerDistSq = Vector2.DistanceSquared(anchorCenter, npc.Center);

            // 1. Vortex Crowd Control & Movement Slow (strictly non-boss, non-town, non-immortal, worm-safe)
            if (centerDistSq <= pullRadiusSq && IsValidCrowdControlTarget(npc))
            {
                // Prevent multiple overlapping portals from multiplying pull velocity
                if (lastPullTick[slotIndex] != tickStamp)
                {
                    lastPullTick[slotIndex] = tickStamp;
                    ApplyVortexPull(npc, (float)Math.Sqrt(centerDistSq));
                    if (Main.netMode == NetmodeID.Server && currentTick % 10 == 0)
                        npc.netUpdate = true;
                }

                if (closestDistSq <= dmgRadiusSq && lastSlowTick[slotIndex] != tickStamp)
                {
                    lastSlowTick[slotIndex] = tickStamp;
                    ApplyMovementSlow(npc);
                }
            }

            // 2. Continuous True Melee Damage (per-player / per-NPC cooldown prevents runaway overlap DPS)
            if (closestDistSq <= dmgRadiusSq && TryConsumeDamageCooldownSlot(slotIndex, tickStamp))
            {
                StrikePortalTarget(npc, naughtPlayer, closestPoint);
            }
        }
    }
}
