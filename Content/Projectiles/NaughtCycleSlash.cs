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

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>
/// Chained clone-collector leg projectile: animates the moving Collector Clone
/// from clone to clone and across the target, unrolls taut razor cut lines,
/// triggers target strikes on crossing, and holds until the Cross-Rift finale pops.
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

    public override string Texture => "ChrysosLib/Assets/Textures/SlashBrush01";

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    public int TargetWhoAmI
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    public float Escalate => MathHelper.Clamp(MathF.Abs(Projectile.ai[2]) - 0.01f, 0f, 1f);

    private bool StartWorldFixed => (legFlags & FlagStartWorldFixed) != 0;
    private bool EndWorldFixed => (legFlags & FlagEndWorldFixed) != 0;
    private bool HasWaypoint => (legFlags & FlagHasWaypoint) != 0;
    private bool HasSpinRing => (legFlags & FlagHasSpinRing) != 0;
    private bool IsFinalLunge => (legFlags & FlagIsFinalLunge) != 0;
    private bool DealsDamage => (legFlags & FlagDealsDamage) != 0;

    private WeepNpcRef targetRef;
    private Vector2 anchorWorld;
    private Vector2 startOffset;
    private Vector2 midOffset;
    private Vector2 endOffset;
    private int lingerDuration = DefaultLinger;
    private byte legFlags;
    private byte travelTicks = 14;
    private byte pauseTicks = 4;
    private byte strikeTick = 7;
    private byte poseVariant = 2;
    private bool initialized;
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
        int critChance = 0
    )
    {
        if (target == null || !target.active)
            return null;

        float angle = (endWorld - startWorld).ToRotation();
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

    private void ConfigureSegment(
        NPC target,
        Vector2 startWorld,
        Vector2 waypointOffset,
        Vector2 endWorld,
        byte flags,
        byte travel,
        byte pause,
        byte strike,
        byte pose,
        int linger
    )
    {
        initialized = true;
        targetRef = WeepNpcRef.Of(target.whoAmI);
        anchorWorld = target.Center;
        legFlags = (byte)(flags & 63);
        travelTicks = (byte)Math.Clamp((int)travel, 1, 60);
        pauseTicks = (byte)Math.Clamp((int)pause, 0, 30);
        strikeTick = (byte)Math.Clamp((int)strike, 1, travelTicks);
        poseVariant = (byte)(pose % 3);
        startOffset = StartWorldFixed ? startWorld : startWorld - anchorWorld;
        midOffset = HasWaypoint ? waypointOffset : Vector2.Zero;
        endOffset = EndWorldFixed ? endWorld : endWorld - anchorWorld;
        lingerDuration = linger;
        seed = (Projectile.identity * 0.6180339887f) % 1f;
        if (seed < 0f)
            seed += 1f;
        Projectile.timeLeft = lingerDuration + 2;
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
        {
            NPC? fallback = ResolveTarget();
            Vector2 fallbackCenter = fallback?.Center ?? Projectile.Center;
            anchorWorld = fallbackCenter;
            legFlags = FlagDealsDamage;
            startOffset = new Vector2(-180f, -60f);
            midOffset = Vector2.Zero;
            endOffset = new Vector2(180f, 60f);
            seed = (Projectile.identity * 0.6180339887f) % 1f;
            if (seed < 0f)
                seed += 1f;
            initialized = true;
        }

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

        if (!Main.dedServ && timer <= travelTicks)
            SpawnRunnerSparks();

        if (!Main.dedServ)
        {
            float lightFade =
                1f - MathHelper.Clamp(timer / (float)Math.Max(1, lingerDuration), 0f, 1f);
            Lighting.AddLight(anchorWorld, new Vector3(0.65f, 0.22f, 1.15f) * lightFade * 0.55f);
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
