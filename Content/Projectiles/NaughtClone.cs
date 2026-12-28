using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone : WeepProjectile, IDomainWaterReflectable
{
    int IDomainWaterReflectable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);

    bool IDomainWaterReflectable.DrawWaterReflection(ref Color lightColor) =>
        PreDraw(ref lightColor);

    public const int DefaultLifetime = 540; // 9 seconds @ 60 ticks/sec
    public const int MaxMarionetteClones = WeepBalance.MaxMarionetteClones;
    public const float MarionetteTetherRange = WeepBalance.MarionetteTetherRange;
    public const float MarionetteSlackRadius = WeepBalance.MarionetteSlackRadius;
    public const int MaxMarionetteTethersPerClone = WeepBalance.MaxMarionetteTethersPerClone;
    public const float CrucibleRadius = WeepBalance.CrucibleRadius; // 18 blocks
    public const int MaxCrucibleClones = WeepBalance.MaxCrucibleClones;

    public static int CountForOwner(int ownerSlot)
    {
        int count = 0;
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == cloneType && CasterProjectile.Slot(p) == ownerSlot)
                count++;
        }
        return count;
    }

    public static void ForEachOwnerClone(int ownerSlot, Action<NaughtClone> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && p.type == cloneType
                && CasterProjectile.Slot(p) == ownerSlot
                && p.ModProjectile is NaughtClone clone
            )
                action(clone);
        }
    }

    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    internal override bool ExemptFromTimeStop => true;

    internal override void OnCasterLost() => SuppressCycleOnKill = true;

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    internal int Age;
    internal uint SpawnSequence;
    internal bool IsMarionetteIndefinite;
    internal bool SuppressCycleOnKill;
    internal bool SyncDissipating;
    internal bool AwaitingChainEnd;
    internal bool IsBeingCollected;
    internal byte PoseVariant;
    internal bool DomainRed;
    internal int SnapshotDirection => snapshotDirection;

    private int collectionPulseTimer;
    private int collectPopTimer;
    private byte collectionPulseSeq;
    private int syncDissipateTimer;
    private const int SyncDissipateDuration = 18;
    private int syncCrossSlashTimer;
    private const int SyncCrossSlashDuration = 22;
    private Vector2 syncCrossSlashStart;
    private Vector2 syncCrossSlashEnd;
    private Vector2 syncCrossSlashTargetCenter;
    private bool syncEmitRuptureFlash;
    private float syncShaderSeed;

    // Extensible data dictionary for future charms to modify this clone's behavior
    internal readonly Dictionary<string, object> CharmData = new(StringComparer.Ordinal);

    // Shadow Marionette tethered enemy anchor IDs (deduplicated via ResolveKnotAnchor)
    internal readonly List<WeepNpcRef> MarionetteTetherNPCs = new();
    private readonly Dictionary<int, float> marionetteCandidateDistSq =
        new Dictionary<int, float>();
    private readonly List<(int AnchorId, float DistSq)> marionetteSortedCandidates =
        new List<(int, float)>();

    // Shadow Crucible per-clone furnace heat telemetry (updated by CrimsonKnotSystem)
    internal int CrucibleActiveOverlapMax;
    internal bool CrucibleHasBurningTarget;

    private bool poseCaptured;
    private Vector2 snapshotDrawOffset;
    private int snapshotDirection = 1;
    private float snapshotGravDir = 1f;
    private Rectangle snapshotBodyFrame;
    private Rectangle snapshotLegFrame;
    private float snapshotFullRotation;
    private Vector2 snapshotFullRotationOrigin;

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 52;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DefaultLifetime;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;

    public override bool ShouldUpdatePosition() => false;

    public void CapturePose(Player player, bool domainRed = false)
    {
        ArgumentNullException.ThrowIfNull(player);
        poseCaptured = true;
        DomainRed = domainRed;
        Projectile.netUpdate = true;
        snapshotDrawOffset = player.position - Projectile.position;
        snapshotDirection = player.direction >= 0 ? 1 : -1;
        snapshotGravDir = player.gravDir >= 0f ? 1f : -1f;
        snapshotBodyFrame = player.bodyFrame;
        snapshotLegFrame = player.legFrame;
        snapshotFullRotation = player.fullRotation;
        snapshotFullRotationOrigin = player.fullRotationOrigin;
    }

    internal uint CycleId;

    public void TriggerCollectorLaunch()
    {
        if (IsMarionetteIndefinite)
        {
            TriggerCollectionPulse();
            return;
        }

        if (IsBeingCollected)
            return;

        IsBeingCollected = true;
        SuppressCycleOnKill = true;
        AwaitingChainEnd = false;
        collectPopTimer = 0;
        Projectile.Kill();
    }

    public void TriggerCollectionConsume()
    {
        if (IsMarionetteIndefinite)
        {
            TriggerCollectionPulse();
            return;
        }

        if (IsBeingCollected)
            return;

        IsBeingCollected = true;
        SuppressCycleOnKill = true;
        AwaitingChainEnd = false;
        collectPopTimer = WeepOctoboltTuning.CloneCollectionPopTicks;
        Projectile.timeLeft = WeepOctoboltTuning.CloneCollectionPopTicks + 1;

        if (WeepNet.Authority)
        {
            collectionPulseSeq++;
            if (Main.netMode == NetmodeID.Server)
                Projectile.netUpdate = true;
        }

        TriggerCollectionPulseLocal();
    }

    public void TriggerCollectionPulse()
    {
        if (WeepNet.Authority)
        {
            collectionPulseSeq++;
            if (Main.netMode == NetmodeID.Server)
                Projectile.netUpdate = true;
        }
        TriggerCollectionPulseLocal();
    }

    private void TriggerCollectionPulseLocal()
    {
        if (Main.dedServ)
            return;

        collectionPulseTimer = WeepOctoboltTuning.CloneCollectionPulseTicks;
        int sparkCount = WeepOctoboltTuning.CloneShatterSparkCount;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang =
                (i / (float)sparkCount) * MathHelper.TwoPi + Main.rand.NextFloat(-0.22f, 0.22f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(4.5f, 8.8f);
            Color col =
                i % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                Projectile.Center,
                vel,
                NaughtDomainAttackVisuals.Tint(col, DomainRed),
                0.98f
            );
        }
    }
}
