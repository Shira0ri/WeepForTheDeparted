using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class BloodLotusShockwave : WeepProjectile, IDistortionEmitter
{
    bool IDistortionEmitter.TryGetDistortionRing(out Vector2 worldCenter, out float radius)
    {
        worldCenter = Projectile.Center;
        radius = Projectile.width * WeepDistortionTuning.Half;
        return true;
    }

    public override string Texture => "WeepForTheDeparted/Content/Visuals/BloodLotusBloom";

    internal override bool ExemptFromTimeStop => true;

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.BloodLotusShockwave;

    private const int MaxLifetime = 35;
    private const float MinRadius = 10f;

    // Shared per-player / per-NPC hit timestamp (+1 so 0 strictly means "never hit")
    // preventing simultaneous Blood Lotus shockwaves from stacking damage on the same target.
    private static readonly uint[] lastGlobalHitTick = new uint[Main.maxPlayers * Main.maxNPCs];
    private static readonly WeepNpcRef[] lastGlobalHitTarget = new WeepNpcRef[
        Main.maxPlayers * Main.maxNPCs
    ];
    private static uint cooldownWorldGeneration;

    private static void EnsureCooldownWorldGeneration()
    {
        if (cooldownWorldGeneration != WeepBalance.WorldGeneration)
            ResetGlobalHitCooldowns();
    }

    public static void ResetGlobalHitCooldowns()
    {
        Array.Clear(lastGlobalHitTick, 0, lastGlobalHitTick.Length);
        Array.Clear(lastGlobalHitTarget, 0, lastGlobalHitTarget.Length);
        cooldownWorldGeneration = WeepBalance.WorldGeneration;
    }

    private float maxRadius = 184f;
    private float quadHalfRadius = 184f * 1.15f;
    private float currentRadius = MinRadius;
    private Vector2 anchorCenter;
    private bool initialized;
    private float baseRotation;
    private bool replicaRotation;

    internal float BaseRotation => baseRotation;

    private int KnotStacks => Math.Clamp((int)Projectile.ai[0], 1, 9);

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = MaxLifetime;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = WeepBalance.Active.BloodLotusGlobalHitCooldownTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => true;

    public override bool? CanHitNPC(NPC target)
    {
        EnsureCooldownWorldGeneration();
        if (target == null || !target.active || target.whoAmI < 0 || target.whoAmI >= Main.maxNPCs)
            return false;

        int ownerIdx = CasterProjectile.Slot(Projectile);
        if (ownerIdx < 0 || ownerIdx >= Main.maxPlayers)
            return null;

        uint tickStamp = Main.GameUpdateCount + 1u;
        int hitIndex = ownerIdx * Main.maxNPCs + target.whoAmI;
        uint lastTick =
            lastGlobalHitTarget[hitIndex] == WeepNpcRef.Of(target.whoAmI)
                ? lastGlobalHitTick[hitIndex]
                : 0;
        int cooldown = WeepBalance.Active.BloodLotusGlobalHitCooldownTicks;
        Player owner = Main.player[ownerIdx];
        if (owner != null && owner.active && owner.TryGetModPlayer<NaughtPlayer>(out var np))
            cooldown = np.ScaleAbilityTicks(cooldown, minTicks: 4);
        if (lastTick != 0 && tickStamp - lastTick < (uint)cooldown)
            return false;

        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 center = initialized ? anchorCenter : Projectile.Center;
        var closestPoint = Vector2.Clamp(
            center,
            targetHitbox.TopLeft(),
            targetHitbox.BottomRight()
        );
        return Vector2.DistanceSquared(center, closestPoint) <= currentRadius * currentRadius;
    }

    internal void InitializeRuntimeState(bool resolveCaster)
    {
        initialized = true;
        anchorCenter = Projectile.Center;
        Projectile.velocity = Vector2.Zero;
        if (!replicaRotation)
            baseRotation = Main.rand.NextFloat(MathHelper.TwoPi);
        maxRadius = WeepBalance.Active.BloodLotusMaxRadiusPx;
        quadHalfRadius = maxRadius * 1.15f;
        if (
            resolveCaster
            && CasterProjectile.GetCaster(Projectile) is { active: true } owner
            && owner.TryGetModPlayer<NaughtPlayer>(out var np)
        )
        {
            Projectile.localNPCHitCooldown = np.ScaleAbilityTicks(
                WeepBalance.Active.BloodLotusGlobalHitCooldownTicks,
                minTicks: 4
            );
        }

        if (!Main.dedServ)
        {
            SpawnInitialBloomBurst();
        }
    }

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write((ushort)Math.Clamp(MaxLifetime - Projectile.timeLeft, 0, MaxLifetime));
        writer.Write(baseRotation);
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        ushort age = reader.ReadUInt16();
        float rotation = reader.ReadSingle();
        if (accepted && age <= MaxLifetime && float.IsFinite(rotation))
        {
            Projectile.timeLeft = Math.Max(1, MaxLifetime - age);
            if (!replicaRotation)
                baseRotation = rotation;
            replicaRotation = true;
        }
    }

    public override void AI()
    {
        if (!initialized)
            InitializeRuntimeState(resolveCaster: true);

        float progress = 1f - (Projectile.timeLeft / (float)MaxLifetime);
        currentRadius = MathHelper.Lerp(MinRadius, maxRadius, MathF.Sqrt(progress));

        // Resize hitbox while keeping the center strictly locked to the dying enemy's center
        int diameter = Math.Max(20, (int)MathF.Round(currentRadius * 2f));
        Projectile.width = diameter;
        Projectile.height = diameter;
        Projectile.Center = anchorCenter;

        // Emit subtle lotus petals along the expanding wavefront during the main expansion
        if (!Main.dedServ && progress < 0.65f && Main.rand.NextBool(2))
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 pos = anchorCenter + dir * currentRadius;
            Vector2 vel = dir * Main.rand.NextFloat(2.0f, 4.2f);
            Color col = Main.rand.NextBool()
                ? new Color(238, 26, 56, 230)
                : new Color(185, 45, 255, 220);
            WeepParticles.Spawn<CrimsonPetalPrt>(pos, vel, col, Main.rand.NextFloat(0.75f, 0.95f));
        }

        float lightFade = 1f - progress;
        if (!Main.dedServ)
            Lighting.AddLight(anchorCenter, new Vector3(0.55f, 0.08f, 0.25f) * lightFade);
    }

    private void SpawnInitialBloomBurst()
    {
        // Core spider-lily flash & radial dimensional burst
        WeepParticles
            .Spawn<CrimsonBloomPrt>(anchorCenter, Vector2.Zero, Color.White, 0.72f)
            ?.Configure(24, new Color(255, 45, 85));
        WeepParticles
            .Spawn<DimensionalExplosionPrt>(anchorCenter, Vector2.Zero, Color.White, 1.25f)
            ?.Configure(20, new Color(245, 35, 75));

        int stacks = KnotStacks;
        int petalCount = 10 + stacks;
        for (int i = 0; i < petalCount; i++)
        {
            float ang =
                MathHelper.TwoPi * (i / (float)petalCount) + Main.rand.NextFloat(-0.18f, 0.18f);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 vel = dir * Main.rand.NextFloat(4.5f, 8.5f);
            Color col = i % 3 == 0 ? new Color(185, 45, 255, 225) : new Color(242, 28, 60, 235);
            WeepParticles.Spawn<CrimsonPetalPrt>(
                anchorCenter + dir * 12f,
                vel,
                col,
                Main.rand.NextFloat(0.8f, 1.05f)
            );
        }

        int sparkCount = 12 + stacks;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang =
                MathHelper.TwoPi * (i / (float)sparkCount) + Main.rand.NextFloat(-0.2f, 0.2f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(5.5f, 11.5f);
            Color col = i % 2 == 0 ? new Color(255, 40, 75) : new Color(185, 45, 255);
            WeepParticles.Spawn<VoidSparkPrt>(
                anchorCenter,
                vel,
                col,
                Main.rand.NextFloat(0.85f, 1.15f)
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        EnsureCooldownWorldGeneration();
        int ownerIdx = CasterProjectile.Slot(Projectile);
        if (
            ownerIdx >= 0
            && ownerIdx < Main.maxPlayers
            && target != null
            && target.whoAmI >= 0
            && target.whoAmI < Main.maxNPCs
        )
        {
            int hitIndex = ownerIdx * Main.maxNPCs + target.whoAmI;
            lastGlobalHitTick[hitIndex] = Main.GameUpdateCount + 1u;
            lastGlobalHitTarget[hitIndex] = WeepNpcRef.Of(target.whoAmI);
        }

        if (target == null || Main.dedServ)
            return;

        for (int i = 0; i < 4; i++)
        {
            var d = Dust.NewDustPerfect(
                target.Center,
                DustID.LifeDrain,
                Main.rand.NextVector2Circular(4f, 4f),
                0,
                default,
                1.3f
            );
            d.noGravity = true;
        }
    }
}
