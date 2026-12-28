using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class BloodBlossomNeedle : WeepProjectile
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    public const int MaxActivePerPlayer = 36;
    private const int MaxTrailPoints = 16;
    private const int DefaultLaunchUpdates = 36; // 18 real ticks (with extraUpdates = 1)
    private const float HomingRange = 1400f;
    private const float CruiseSpeed = 18f;

    private readonly List<Vector2> trailPoints = new List<Vector2>(MaxTrailPoints);
    private readonly Dictionary<WeepNpcRef, int> perNpcHits = new();
    private bool initialized;
    private int ageUpdates;
    private int launchBurstUpdates = DefaultLaunchUpdates;
    private float shaderSeed;
    private WeepNpcRef originRef,
        homingRef;
    private Vector2 launchDirection;

    /// <summary>
    /// Encoded in ai[0] as (rootNpcWhoAmI + 1) so default 0f safely means no origin (-1).
    /// </summary>
    private int OriginRootWhoAmI => (int)Projectile.ai[0] - 1;

    public static int GetRootNpcIndex(NPC npc)
    {
        if (npc == null)
            return -1;
        return (npc.realLife >= 0 && npc.realLife < Main.maxNPCs) ? npc.realLife : npc.whoAmI;
    }

    /// <summary>
    /// Enforces a per-player active needle cap by retiring the oldest needle when at limit.
    /// </summary>
    public static void EnforceCap(int ownerWhoAmI, int maxActive = MaxActivePerPlayer)
    {
        int activeCount = 0;
        Projectile? oldest = null;
        int minTimeLeft = int.MaxValue;
        int needleType = ModContent.ProjectileType<BloodBlossomNeedle>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && CasterProjectile.Slot(p) == ownerWhoAmI && p.type == needleType)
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
        {
            oldest.Kill();
        }
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 480;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1; // Infinitely pierces crowds (per-enemy cap enforced in CanHitNPC)
        Projectile.timeLeft = WeepBalance.Active.BladesongFlightUpdates;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = WeepBalance.Active.BladesongHitCooldownUpdates;
        Projectile.extraUpdates = 1;
    }

    public override bool? CanHitNPC(NPC target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (
            perNpcHits.TryGetValue(WeepNpcRef.Of(target.whoAmI), out int hits)
            && hits >= WeepBalance.Active.BladesongMaxHitsPerNpc
        )
            return false;

        // Prevent tagging the originating enemy on spawn before clearing the outward blossom arc
        if (
            ageUpdates < launchBurstUpdates
            && OriginRootWhoAmI >= 0
            && GetRootNpcIndex(target) == OriginRootWhoAmI
        )
            return false;

        return null;
    }

    internal override void WriteState(BinaryWriter writer)
    {
        originRef.Write(writer);
        homingRef.Write(writer);
        writer.Write((ushort)ageUpdates);
        writer.Write((ushort)launchBurstUpdates);
        writer.WriteVector(launchDirection);
        writer.Write(shaderSeed);
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        WeepNpcRef origin = WeepNpcRef.Read(reader),
            homing = WeepNpcRef.Read(reader);
        ushort age = reader.ReadUInt16(),
            launch = reader.ReadUInt16();
        Vector2 direction = reader.ReadFiniteVector();
        float seed = reader.ReadSingle();
        if (!accepted || launch is < 28 or > 44 || !float.IsFinite(seed))
            return;

        originRef = origin;
        homingRef = homing;
        ageUpdates = age;
        launchBurstUpdates = launch;
        launchDirection = direction;
        shaderSeed = seed;
        initialized = true;
    }

    public override void AI()
    {
        InitializeNeedle();

        ageUpdates++;

        if (ageUpdates < launchBurstUpdates)
        {
            // Initial outward blossom burst before homing engages
            float speed = Projectile.velocity.Length();
            if (speed > 8f)
            {
                Projectile.velocity *= 0.975f;
            }
            else if (speed < 0.1f)
            {
                Projectile.velocity = launchDirection * 10f;
            }
        }
        else
        {
            UpdateHoming();
        }

        Projectile.rotation =
            Projectile.velocity.LengthSquared() > 0.01f
                ? Projectile.velocity.ToRotation()
                : Projectile.rotation;

        // Record trail points (head at index 0)
        if (!Main.dedServ)
        {
            trailPoints.Insert(0, Projectile.Center);
            if (trailPoints.Count > MaxTrailPoints)
                trailPoints.RemoveAt(trailPoints.Count - 1);
        }

        // Crimson petal trail
        if (!Main.dedServ && Main.rand.NextBool(4))
        {
            WeepParticles.Spawn<CrimsonPetalPrt>(
                Projectile.Center,
                -Projectile.velocity * 0.18f,
                new Color(245, 30, 60),
                0.50f
            );
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.35f, 0.05f, 0.15f));
    }

    private NPC? FindHomingTarget()
    {
        int originRoot = OriginRootWhoAmI;
        float maxDistSq = HomingRange * HomingRange;

        NPC? bestOther = null;
        float bestOtherDistSq = maxDistSq;

        NPC? bestOrigin = null;
        float bestOriginDistSq = maxDistSq;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.lifeMax <= 5)
                continue;

            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            if (
                perNpcHits.TryGetValue(WeepNpcRef.Of(npc.whoAmI), out int hits)
                && hits >= WeepBalance.Active.BladesongMaxHitsPerNpc
            )
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq >= maxDistSq)
                continue;

            bool isOrigin = originRoot >= 0 && GetRootNpcIndex(npc) == originRoot;
            if (isOrigin)
            {
                if (dSq < bestOriginDistSq)
                {
                    bestOriginDistSq = dSq;
                    bestOrigin = npc;
                }
            }
            else
            {
                if (dSq < bestOtherDistSq)
                {
                    bestOtherDistSq = dSq;
                    bestOther = npc;
                }
            }
        }

        return bestOther ?? bestOrigin;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(target);
        perNpcHits.TryGetValue(WeepNpcRef.Of(target.whoAmI), out int hits);
        perNpcHits[WeepNpcRef.Of(target.whoAmI)] = hits + 1;

        if (Main.dedServ)
            return;

        for (int i = 0; i < 3; i++)
        {
            var d = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.LifeDrain,
                Main.rand.NextVector2Circular(2.2f, 2.2f),
                0,
                default,
                1.1f
            );
            d.noGravity = true;
        }
    }

    private void InitializeNeedle()
    {
        if (!initialized)
        {
            initialized = true;
            shaderSeed = Main.rand.NextFloat(10f);
            originRef = WeepNpcRef.Of(OriginRootWhoAmI);
            launchDirection = Projectile.velocity.SafeNormalize(
                Vector2.UnitX.RotatedBy(shaderSeed)
            );
            launchBurstUpdates =
                Projectile.ai[1] > 0f
                    ? Math.Clamp((int)Projectile.ai[1], 28, 44)
                    : DefaultLaunchUpdates;

            for (int i = 0; !Main.dedServ && i < MaxTrailPoints; i++)
            {
                trailPoints.Add(Projectile.Center);
            }

            if (
                WeepNet.Authority
                && CasterProjectile.GetCaster(Projectile) is { active: true } owner
                && owner.TryGetModPlayer<NaughtPlayer>(out var np)
            )
            {
                Projectile.damage = np.GetNaughtAbilityDamage(
                    WeepBalance.Active.BladesongNeedleMult
                );
                Projectile.CritChance = np.GetNaughtCritChance();
                Projectile.localNPCHitCooldown = np.ScaleAbilityTicks(
                    WeepBalance.Active.BladesongHitCooldownUpdates,
                    minTicks: 6
                );
            }
        }
    }

    private void UpdateHoming()
    {
        // Prioritize other valid enemies first; fall back to origin target only in 1v1 fights
        NPC? target = WeepNet.Authority ? FindHomingTarget() : homingRef.Resolve();
        if (Main.netMode == NetmodeID.Server)
        {
            var targetRef = WeepNpcRef.Of(target?.whoAmI ?? -1);
            if (targetRef != homingRef || ageUpdates % 12 == 0)
                Projectile.netUpdate = true;
            homingRef = targetRef;
        }
        if (target != null)
        {
            Vector2 toTarget = target.Center - Projectile.Center;
            float dist = toTarget.Length();
            float targetAngle = toTarget.ToRotation();
            float currentAngle =
                Projectile.velocity.LengthSquared() > 0.01f
                    ? Projectile.velocity.ToRotation()
                    : targetAngle;

            bool passedThroughClose =
                dist < 180f && Vector2.Dot(Projectile.velocity, toTarget) < 0f;
            float maxTurn = passedThroughClose
                ? 0.30f
                : MathHelper.Lerp(0.14f, 0.24f, 1f - MathHelper.Clamp(dist / 600f, 0f, 1f));

            float desiredSpeed = passedThroughClose ? 13.5f : CruiseSpeed;
            float currentSpeed = Projectile.velocity.Length();
            float newSpeed = MathHelper.Lerp(currentSpeed, desiredSpeed, 0.18f);

            float newAngle = currentAngle.AngleTowards(targetAngle, maxTurn);
            Projectile.velocity = newAngle.ToRotationVector2() * newSpeed;
        }
    }
}
