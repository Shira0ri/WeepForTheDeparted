using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>
/// Continuous-flow clone-collector leg projectile: carves an Ult-style straight cleave seam
/// held as a razor lattice until Cross-Rift snaps it, then glides the first clone
/// chromatically into the next clone's exact pose and facing.
/// </summary>
public partial class NaughtCycleSlash : WeepProjectile
{
    public const int DefaultLinger = 24;
    public const byte FlagStartWorldFixed = 1;
    public const byte FlagEndWorldFixed = 2;
    public const byte FlagHasWaypoint = 4;
    public const byte FlagHasSpinRing = 8;
    public const byte FlagIsFinalLunge = 16;
    public const byte FlagDealsDamage = 32;

    public static byte PackPose(byte poseVariant, int facing)
    {
        byte p = (byte)(poseVariant % WeepOctoboltTuning.ClonePoseCount);
        return (byte)(p | (facing >= 0 ? 8 : 0));
    }

    public static void UnpackPose(byte packed, out byte poseVariant, out int facing)
    {
        poseVariant = (byte)((packed & 7) % WeepOctoboltTuning.ClonePoseCount);
        facing = (packed & 8) != 0 ? 1 : -1;
    }

    internal static bool IsValidPackedPose(byte packed) =>
        (packed & 7) < WeepOctoboltTuning.ClonePoseCount && (packed & ~15) == 0;

    public override string Texture => "ChrysosLib/Assets/Textures/SlashBrush01";

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    public int TargetWhoAmI
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    public float Escalate => MathHelper.Clamp(MathF.Abs(Projectile.ai[2]) - 0.01f, 0f, 1f);
    private float SeamAngle => Projectile.ai[1];

    private bool StartWorldFixed => (legFlags & FlagStartWorldFixed) != 0;
    private bool EndWorldFixed => (legFlags & FlagEndWorldFixed) != 0;
    private bool HasWaypoint => (legFlags & FlagHasWaypoint) != 0;
    private bool IsFinalLunge => (legFlags & FlagIsFinalLunge) != 0;
    private bool DealsDamage => (legFlags & FlagDealsDamage) != 0;

    private WeepNpcRef targetRef;
    private Vector2 anchorWorld;
    private Vector2 startOffset;
    private Vector2 midOffset;
    private Vector2 endOffset;
    private int lingerDuration = DefaultLinger;
    private byte legFlags;
    private byte travelTicks = 15;
    private byte dstPosePacked = 8;
    private byte strikeTick = 1;
    private byte srcPosePacked = 8;
    private bool initialized;
    private bool domainRed;
    private int timer;
    private float seed;

    public static NaughtCycleSlash? Spawn(
        IEntitySource source,
        NPC target,
        Vector2 startWorld,
        Vector2 midOffset,
        Vector2 endWorld,
        byte legFlags,
        byte travelTicks,
        byte pauseTicks,
        byte strikeTick,
        byte poseVariant,
        float escalate,
        int lingerDuration,
        int damage,
        float knockBack,
        int owner,
        int critChance = 0,
        float? seamAngle = null
    )
    {
        if (target == null || !target.active)
            return null;

        float angle = seamAngle ?? (endWorld - startWorld).ToRotation();
        float packedAi2 = 0.01f + MathHelper.Clamp(escalate, 0f, 1f);
        int clampedLinger = Math.Clamp(lingerDuration, 12, 220);

        int idx = CasterProjectile.Spawn(
            source,
            target.Center,
            Vector2.Zero,
            ModContent.ProjectileType<NaughtCycleSlash>(),
            Math.Max(1, damage),
            knockBack,
            owner,
            target.whoAmI,
            MathHelper.WrapAngle(angle),
            packedAi2
        );

        if (
            idx >= 0
            && idx < Main.maxProjectiles
            && Main.projectile[idx].ModProjectile is NaughtCycleSlash slash
        )
        {
            Projectile proj = Main.projectile[idx];
            if (critChance > 0)
                proj.CritChance = critChance;

            slash.ConfigureSegment(
                target,
                startWorld,
                midOffset,
                endWorld,
                legFlags,
                travelTicks,
                pauseTicks,
                strikeTick,
                poseVariant,
                clampedLinger
            );
            if (Main.netMode == NetmodeID.Server)
                proj.netUpdate = true;
            return slash;
        }

        return null;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = DefaultLinger + 2;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => false;

    public override bool ShouldUpdatePosition() => false;

    private NPC? ResolveTarget()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return targetRef.Resolve();

        if (TargetWhoAmI >= 0 && TargetWhoAmI < Main.maxNPCs)
        {
            NPC npc = Main.npc[TargetWhoAmI];
            if (IsValidTarget(npc))
                return npc;
        }
        return null;
    }

    private static bool IsValidTarget(NPC npc)
    {
        if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.life <= 0)
            return false;

        return npc.type == NPCID.TargetDummy || !npc.dontTakeDamage;
    }

    public override void AI()
    {
        if (Owner == null || !Owner.active)
        {
            Projectile.Kill();
            return;
        }

        if (WeepNet.Authority && !initialized)
            InitializeFallbackSegment();

        if (!initialized)
            return;

        NPC? target = ResolveTarget();
        if (target != null && target.active)
        {
            anchorWorld = target.Center;
            Projectile.Center = anchorWorld;
        }

        timer++;

        if (timer == 1)
            PlayLaunchWhooshAudio();

        if (DealsDamage && timer == strikeTick)
            ExecuteStrikeAndAudio(ref target);

        if (!Main.dedServ && !IsFinalLunge && timer <= travelTicks)
            SpawnRunnerSparks();

        if (!Main.dedServ)
        {
            float lightFade =
                1f - MathHelper.Clamp(timer / (float)Math.Max(1, lingerDuration), 0f, 1f);
            Lighting.AddLight(
                anchorWorld,
                (domainRed ? NaughtDomainAttackTuning.Deep : new Vector3(0.65f, 0.22f, 1.15f))
                    * lightFade
                    * 0.55f
            );
        }

        if (timer >= lingerDuration)
            Projectile.Kill();
    }

    private void PlayLaunchWhooshAudio()
    {
        if (Owner == null)
            return;

        float escalate = Escalate;
        byte cueVariant = DealsDamage ? (byte)Math.Clamp(escalate * 10f, 0, 255) : (byte)16;
        WeepCueRouter.Emit(
            Owner.GetModPlayer<NaughtPlayer>(),
            WeepCueId.CycleSlashWhoosh,
            Projectile.Center,
            variant: cueVariant,
            escalation: escalate
        );
    }

    private void ExecuteStrikeAndAudio(ref NPC? target)
    {
        if (Owner == null)
            return;

        if (!Main.dedServ)
            SpawnStrikeSparks();

        if (!WeepNet.Authority)
            return;

        if (target == null)
        {
            target = NaughtPlayer.FindHighestHpEnemy(
                Owner.MountedCenter,
                1800f,
                ignoreMaxedKnots: false,
                ignoreInvulnerable: true
            );
            if (target != null)
            {
                TargetWhoAmI = target.whoAmI;
                targetRef = WeepNpcRef.Of(target.whoAmI);
                anchorWorld = target.Center;
                Projectile.Center = anchorWorld;
                Projectile.netUpdate = Main.netMode == NetmodeID.Server;
            }
        }

        if (target == null)
            return;

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer == null)
            return;

        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        GetSegmentWorldPoints(out Vector2 sW, out _, out Vector2 eW);
        int hitDir = (eW.X - sW.X) >= 0f ? 1 : -1;

        int damageDone = naughtPlayer.StrikeNPC(
            target,
            Projectile.damage,
            hitDir,
            crit: null,
            knockBack: Projectile.knockBack,
            sourceProj: Projectile,
            isUltimate: false
        );

        if (damageDone > 0)
            WeepCueRouter.Emit(
                naughtPlayer,
                WeepCueId.CycleSlashHit,
                target.Center,
                escalation: Escalate
            );
    }
}
