using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>
/// Boss-scale Octobolt Black-Hole Cross-Rift finale projectile:
/// World-anchored primary/splash strike with a snapshotted crimson domain finish
/// or the normal shattered purple rift.
/// </summary>
public partial class OctoboltCrossRift : WeepProjectile
{
    private static readonly HashSet<int> splashAnchorsScratch = new(16);

    public override string Texture => "ChrysosLib/Assets/Textures/NoiseSoft01";

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    private WeepNpcRef targetRef;
    private byte tier = 1;
    private float riftRadius = 135f;
    private int splashDamage;
    private float tiltAngle;
    private float seed;
    private int timer;
    private bool initialized;
    private float domainBlend;
    private bool domainBlendInitialized;
    private bool clientDetonated;
    private bool domainVisualReady;
    private bool domainRed;

    internal float VisualHalfSize =>
        WeepOctoboltTuning.RiftVisualHalfSizes[Math.Clamp(tier - 1, 0, 2)];
    internal float PortalBackgroundFactor => domainRed ? 0f : 1f - domainBlend;
    internal bool IsAnyVisualVisible =>
        initialized && domainVisualReady && timer > 0 && timer < VisualLifetime;
    internal int VisualLifetime =>
        domainRed ? NaughtDomainAttackTuning.FinaleVisualTicks : WeepOctoboltTuning.RiftLifetime;
    internal bool IsPortalVisible =>
        initialized
        && domainVisualReady
        && !domainRed
        && timer >= WeepOctoboltTuning.RiftPortalStartTick
        && timer < WeepOctoboltTuning.RiftLifetime;
    internal float RiftRadius => riftRadius;
    internal uint PortalHitKey => 0x8000_0000u | (uint)Projectile.identity;
    internal bool IsSlashableOpenPortal => Projectile.active && IsPortalVisible;

    public static OctoboltCrossRift? Spawn(
        IEntitySource source,
        NPC? target,
        Vector2 fallbackCenter,
        byte tier,
        float riftRadius,
        int primaryDamage,
        int splashDamage,
        float knockBack,
        int owner,
        int critChance = 0
    )
    {
        Vector2 pos = target != null && target.active ? target.Center : fallbackCenter;
        int idx = CasterProjectile.Spawn(
            source,
            pos,
            Vector2.Zero,
            ModContent.ProjectileType<OctoboltCrossRift>(),
            Math.Max(1, primaryDamage),
            knockBack,
            owner
        );

        if (
            idx >= 0
            && idx < Main.maxProjectiles
            && Main.projectile[idx].ModProjectile is OctoboltCrossRift rift
        )
        {
            Projectile proj = Main.projectile[idx];
            if (critChance > 0)
                proj.CritChance = critChance;

            rift.Configure(target, tier, riftRadius, splashDamage);
            if (Main.netMode == NetmodeID.Server)
                proj.netUpdate = true;
            return rift;
        }

        return null;
    }

    private void Configure(NPC? target, byte riftTier, float radius, int splash)
    {
        initialized = true;
        targetRef =
            target != null ? WeepNpcRef.Of(target.whoAmI) : new WeepNpcRef(ushort.MaxValue, 0);
        tier = (byte)Math.Clamp((int)riftTier, 1, 3);
        riftRadius = Math.Clamp(radius, 80f, 600f);
        splashDamage = Math.Max(0, splash);
        seed = (Projectile.identity * 0.6180339887f) % 1f;
        if (seed < 0f)
            seed += 1f;
        tiltAngle = (seed - 0.5f) * 0.24f;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = WeepOctoboltTuning.RiftLifetime + 2;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => false;

    public override bool ShouldUpdatePosition() => false;

    internal override void WriteState(BinaryWriter writer)
    {
        targetRef.Write(writer);
        writer.Write(tier);
        writer.Write(riftRadius);
        writer.Write(splashDamage);
        writer.Write(tiltAngle);
        writer.Write(seed);
        writer.Write((ushort)timer);
        writer.Write((byte)((domainVisualReady ? 1 : 0) | (domainRed ? 2 : 0)));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        var tRef = WeepNpcRef.Read(reader);
        byte t = reader.ReadByte();
        float rad = reader.ReadSingle();
        int splash = reader.ReadInt32();
        float tilt = reader.ReadSingle();
        float s = reader.ReadSingle();
        ushort elapsed = reader.ReadUInt16();
        byte visual = reader.ReadByte();

        if (
            !accepted
            || t is < 1 or > 3
            || !float.IsFinite(rad)
            || rad <= 0f
            || rad > 800f
            || splash < 0
            || !float.IsFinite(tilt)
            || !float.IsFinite(s)
            || elapsed > WeepOctoboltTuning.RiftLifetime
            || visual is not (0 or 1 or 3)
        )
            return;

        targetRef = tRef;
        tier = t;
        riftRadius = rad;
        splashDamage = splash;
        tiltAngle = tilt;
        seed = s;
        timer = elapsed;
        domainVisualReady = (visual & 1) != 0;
        domainRed = (visual & 2) != 0;
        initialized = true;
        Projectile.timeLeft = Math.Max(1, WeepOctoboltTuning.RiftLifetime - elapsed + 2);
    }

    public override void AI()
    {
        if (Owner == null || !Owner.active)
        {
            Projectile.Kill();
            return;
        }

        if (!initialized)
        {
            if (!WeepNet.Authority)
                return;
            Configure(
                null,
                1,
                WeepBalance.Active.OctoboltRiftRadiiPx[0],
                Math.Max(1, Projectile.damage / 2)
            );
        }

        if (!WeepNet.Authority && !domainVisualReady)
            return;

        // World-anchored at detonation point: never glue Projectile.Center to a moving NPC.
        timer++;
        if (WeepNet.Authority && timer == 1)
        {
            domainRed = NaughtDomainAttackVisuals.Capture(Projectile.owner, Projectile.Center);
            domainVisualReady = true;
            Projectile.netUpdate = true;
        }

        if (timer == 1)
            Detonate(targetRef.Resolve());
        else if (!Main.dedServ && !clientDetonated && timer <= WeepOctoboltTuning.RiftImpactTicks)
            TriggerClientDetonationFx();

        if (WeepNet.Authority && ShouldTickLingeringDamage())
            TickLingeringDamage();

        if (!Main.dedServ)
        {
            if (domainRed)
                UpdateDomainFinaleLight();
            else
            {
                UpdatePartialDomainBlend();
                UpdateAmbientLightAndEmbers();
            }
        }

        if (timer >= WeepOctoboltTuning.RiftLifetime)
            Projectile.Kill();
    }

    private void UpdatePartialDomainBlend()
    {
        bool inDomain =
            NihilityDomainSystem.IsPartialDomain
            && NihilityDomainSystem.DomainIntensity > 0.02f
            && NihilityDomainSystem.IsPositionInsideDomain(Projectile.Center);
        float targetBlend = inDomain
            ? MathHelper.Clamp(NihilityDomainSystem.DomainIntensity, 0f, 1f)
            : 0f;

        if (!domainBlendInitialized)
        {
            domainBlend = targetBlend;
            domainBlendInitialized = true;
            return;
        }

        domainBlend = MathHelper.Lerp(
            domainBlend,
            targetBlend,
            WeepOctoboltTuning.RiftDomainFadeRate
        );
        if (MathF.Abs(domainBlend - targetBlend) < 0.005f)
            domainBlend = targetBlend;
    }
}
