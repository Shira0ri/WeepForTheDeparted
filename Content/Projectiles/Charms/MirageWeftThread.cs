using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class MirageWeftThread : WeepProjectile
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    internal override bool ExemptFromTimeStop => true;

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.MirageWeftThread;

    internal override DebuffRewardSource DebuffRewardSource => DebuffRewardSource.MirageWeft;

    private const float ThreadHitWidth = 16f;
    private const float HitboxPadding = 16f;
    private const int StripSamples = 18;

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    [StructLayout(LayoutKind.Auto)]
    private readonly struct ThreadSegment
    {
        public readonly Vector2 Start;
        public readonly Vector2 End;
        public readonly float Alpha;

        public ThreadSegment(Vector2 start, Vector2 end, float alpha)
        {
            Start = start;
            End = end;
            Alpha = alpha;
        }
    }

    private readonly List<NaughtClone> activeClones = new List<NaughtClone>(16);
    private readonly List<ThreadSegment> segments = new List<ThreadSegment>(16);
    private const int MaxChainLength = 6;
    internal readonly List<WeepProjectileRef> chain = new(MaxChainLength);
    private readonly List<WeepProjectileRef> pendingChain = new(MaxChainLength);
    private Rectangle segmentBounds;

    // Reusable strip buffers to avoid per-frame allocations
    private readonly VertexStrip outerStrip = new VertexStrip();
    private readonly VertexStrip coreStrip = new VertexStrip();
    private readonly Vector2[] samplePositions = new Vector2[StripSamples];
    private readonly float[] sampleRotations = new float[StripSamples];
    private float activeDrawAlpha = 1f;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 2;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.noEnchantments = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = WeepBalance.Active.MirageWeftHitCooldownTicks;
        Projectile.netImportant = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (NihilityTimeStopSystem.IsFrozen || segments.Count == 0)
            return false;

        return null;
    }

    public override void AI()
    {
        if (Owner == null || !Owner.active || Owner.dead || Owner.ghost)
        {
            Projectile.Kill();
            return;
        }

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer == null || (WeepNet.Authority && !naughtPlayer.HasMirageWeft))
        {
            Projectile.Kill();
            return;
        }

        RebuildChainSegments();
        if (segments.Count == 0)
        {
            if (WeepNet.Authority)
                Projectile.Kill();
            else
                Projectile.timeLeft = 2;
            return;
        }

        var profile = WeepBalance.Active;
        Projectile.timeLeft = 2;
        Projectile.damage = naughtPlayer.GetNaughtAbilityDamage(profile.MirageWeftDamageMult);
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        Projectile.knockBack = 0f;
        Projectile.localNPCHitCooldown = naughtPlayer.ScaleAbilityTicks(
            profile.MirageWeftHitCooldownTicks,
            minTicks: 6
        );

        UpdateSegmentBoundingBox();
    }

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write((byte)chain.Count);
        foreach (WeepProjectileRef clone in chain)
            clone.Write(writer);
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        int count = reader.ReadByte();
        if (count > MaxChainLength)
            throw new InvalidDataException($"Oversized MirageWeftThread chain count ({count}).");

        pendingChain.Clear();
        for (int i = 0; i < count; i++)
        {
            var clone = WeepProjectileRef.Read(reader);
            if (accepted)
                pendingChain.Add(clone);
        }

        if (accepted)
        {
            chain.Clear();
            chain.AddRange(pendingChain);
        }
    }

    private void RebuildChainSegments()
    {
        if (Owner == null)
            return;

        activeClones.Clear();
        segments.Clear();

        int cloneType = ModContent.ProjectileType<NaughtClone>();
        if (WeepNet.Authority)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
                if (
                    p.type == cloneType
                    && CasterProjectile.Slot(p) == CasterProjectile.Slot(Projectile)
                    && p.ModProjectile is NaughtClone clone
                )
                    activeClones.Add(clone);
        }
        else
        {
            foreach (WeepProjectileRef reference in chain)
                if (reference.Find<NaughtClone>() is { } clone)
                    activeClones.Add(clone);
        }

        if (activeClones.Count == 0)
            return;

        activeClones.Sort(
            static (a, b) =>
            {
                int seqCmp = a.SpawnSequence.CompareTo(b.SpawnSequence);
                if (seqCmp != 0)
                    return seqCmp;

                int ageCmp = b.Age.CompareTo(a.Age);
                if (ageCmp != 0)
                    return ageCmp;

                return a.Projectile.whoAmI.CompareTo(b.Projectile.whoAmI);
            }
        );

        SyncChainIfServer();

        for (int i = 0; i < activeClones.Count - 1; i++)
        {
            NaughtClone from = activeClones[i];
            NaughtClone to = activeClones[i + 1];
            float alpha = MathF.Min(GetCloneAlpha(from), GetCloneAlpha(to));
            segments.Add(new ThreadSegment(from.Projectile.Center, to.Projectile.Center, alpha));
        }

        NaughtClone latest = activeClones[activeClones.Count - 1];
        segments.Add(
            new ThreadSegment(latest.Projectile.Center, Owner.MountedCenter, GetCloneAlpha(latest))
        );
    }

    private void SyncChainIfServer()
    {
        if (Main.netMode == NetmodeID.Server)
            SyncChainFromClones(activeClones);
    }

    internal void SyncChainFromClones(
        List<NaughtClone> clones,
        Func<Projectile, WeepProjectileRef>? refSelector = null
    )
    {
        Func<Projectile, WeepProjectileRef> selector = refSelector ?? WeepProjectileRef.Of;
        int startIndex = Math.Max(0, clones.Count - MaxChainLength);
        int targetCount = clones.Count - startIndex;
        bool dirty = chain.Count != targetCount;
        for (int i = 0; !dirty && i < targetCount; i++)
            dirty = chain[i] != selector(clones[startIndex + i].Projectile);
        if (dirty)
        {
            chain.Clear();
            for (int i = startIndex; i < clones.Count; i++)
                chain.Add(selector(clones[i].Projectile));
            Projectile.netUpdate = true;
        }
    }

    private static float GetCloneAlpha(NaughtClone clone)
    {
        float fadeIn = MathHelper.Clamp(clone.Age / 10f, 0f, 1f);
        float fadeOut = MathHelper.Clamp(clone.Projectile.timeLeft / 25f, 0f, 1f);
        return fadeIn * fadeOut;
    }

    private void UpdateSegmentBoundingBox()
    {
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        for (int i = 0; i < segments.Count; i++)
        {
            Vector2 a = segments[i].Start;
            Vector2 b = segments[i].End;

            if (a.X < minX)
                minX = a.X;
            if (b.X < minX)
                minX = b.X;
            if (a.Y < minY)
                minY = a.Y;
            if (b.Y < minY)
                minY = b.Y;

            if (a.X > maxX)
                maxX = a.X;
            if (b.X > maxX)
                maxX = b.X;
            if (a.Y > maxY)
                maxY = a.Y;
            if (b.Y > maxY)
                maxY = b.Y;
        }

        int x = (int)MathF.Floor(minX - HitboxPadding);
        int y = (int)MathF.Floor(minY - HitboxPadding);
        int width = Math.Max(16, (int)MathF.Ceiling(maxX + HitboxPadding) - x);
        int height = Math.Max(16, (int)MathF.Ceiling(maxY + HitboxPadding) - y);

        segmentBounds = new Rectangle(x, y, width, height);
        Projectile.position = new Vector2(x, y);
        Projectile.width = width;
        Projectile.height = height;
    }

    public override void ModifyDamageHitbox(ref Rectangle hitbox)
    {
        if (segments.Count > 0)
        {
            hitbox = segmentBounds;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (segments.Count == 0 || !projHitbox.Intersects(targetHitbox))
            return false;

        for (int i = 0; i < segments.Count; i++)
        {
            float collisionPoint = 0f;
            if (
                Collision.CheckAABBvLineCollision(
                    targetHitbox.TopLeft(),
                    targetHitbox.Size(),
                    segments[i].Start,
                    segments[i].End,
                    ThreadHitWidth,
                    ref collisionPoint
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Owner != null && Owner.active)
        {
            modifiers.HitDirectionOverride = target.Center.X >= Owner.MountedCenter.X ? 1 : -1;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Main.dedServ)
            return;

        for (int s = 0; s < 5; s++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.8f, 3.8f);
            Color col = s % 2 == 0 ? new Color(238, 26, 56) : new Color(185, 45, 255);
            WeepParticles.Spawn<VoidSparkPrt>(target.Center, vel, col, 0.8f);
        }
    }
}
