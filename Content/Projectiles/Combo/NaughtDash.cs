using System;
using System.Collections.Generic;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtDash : WeepProjectile
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    internal override bool ExemptFromTimeStop => true;

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.NaughtDash;

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    internal const int DashDuration = WeepOctoboltTuning.DashDuration;
    private Vector2 startPos;
    private Vector2 targetPos;
    private Vector2 dashDir;
    private bool initialized;
    private bool wakeEmitted;
    private bool domainRed;
    private bool fleetingStepTriggeredThisDash;
    private int dashChargeIndex;
    private uint dashCycleId;
    private readonly HashSet<int> hitNPCs = new();
    private readonly HashSet<int> recordedDashAnchors = new();

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = DashDuration;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
    }

    public override bool? CanDamage() => false;

    internal override void WriteState(BinaryWriter writer)
    {
        writer.WriteVector(startPos);
        writer.WriteVector(targetPos);
        writer.Write((byte)Math.Clamp(DashDuration - Projectile.timeLeft, 0, DashDuration));
        writer.Write((byte)((fleetingStepTriggeredThisDash ? 1 : 0) | (domainRed ? 2 : 0)));
        writer.Write((byte)Math.Clamp(dashChargeIndex, 0, 10));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        Vector2 start = reader.ReadFiniteVector(),
            end = reader.ReadFiniteVector();
        byte elapsed = reader.ReadByte(),
            flags = reader.ReadByte(),
            chargeIdx = reader.ReadByte();
        if (!accepted || !ApplyReceivedState(start, end, elapsed, flags, chargeIdx))
            return;
        if (Owner is { } owner && owner.whoAmI == Main.myPlayer)
            owner.GetModPlayer<NaughtPlayer>().ConfirmDashController();
    }

    internal bool ApplyReceivedState(
        Vector2 start,
        Vector2 end,
        byte elapsed,
        byte flags,
        byte chargeIdx
    )
    {
        if (elapsed > DashDuration || flags > 3 || chargeIdx > 10)
            return false;

        startPos = start;
        targetPos = end;
        dashDir = (end - start).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX));
        fleetingStepTriggeredThisDash = (flags & 1) != 0;
        domainRed = (flags & 2) != 0;
        dashChargeIndex = chargeIdx;
        Projectile.timeLeft = Math.Max(1, DashDuration - elapsed);
        initialized = true;
        return true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void OnKill(int timeLeft)
    {
        if (
            initialized
            && timeLeft <= 0
            && Main.netMode != NetmodeID.SinglePlayer
            && Owner is { active: true, dead: false } player
        )
        {
            player.position = targetPos;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
        }
    }

    internal static (Vector2 Direction, Vector2 End) FindPath(Player player, Vector2 aim)
    {
        Vector2 offset = aim - player.MountedCenter;
        Vector2 direction = offset.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 start = player.position;
        Vector2 end = start;
        var profile = WeepBalance.Active;
        float reach = MathHelper.Clamp(
            offset.Length(),
            profile.DashMinDistPx,
            profile.DashMaxDistPx
        );
        for (float distance = 16f; distance <= reach; distance += 12f)
        {
            Vector2 sample = start + direction * distance;
            Vector2 step = direction * 0.1f;
            if (
                Collision.TileCollision(sample, step, player.width, player.height, true, true)
                != step
            )
                return (direction, start + direction * Math.Max(0f, distance - 12f));
            end = sample;
        }
        return (direction, end);
    }

    public override void AI()
    {
        if (Owner == null || !Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!initialized)
        {
            if (!WeepNet.Authority)
                return;
            InitializeDash();
        }

        EmitWake(Owner);

        // Evasion & invulnerability during flash step (capped linger so total i-frames match active balance profile)
        Owner.immune = true;
        Owner.immuneTime = Math.Max(Owner.immuneTime, WeepBalance.Active.DashLingerIFrames);
        Owner.immuneNoBlink = true;

        // Pure linear flash-blink interpolation; player vanishes mid-dash
        float progress = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)DashDuration), 0f, 1f);
        Owner.direction = dashDir.X < 0f ? -1 : 1;
        Owner.position = Vector2.Lerp(startPos, targetPos, progress);
        Owner.velocity = dashDir * 3f;

        // Catch moving bosses or worm segments that enter the player's path mid-dash
        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (!Main.dedServ && progress > 0.12f && progress < 0.88f)
            naughtPlayer.DashBlinkHideTicks = 2;
        PerformDashThroughSlashes(naughtPlayer, checkSweptPath: false);
        if (!fleetingStepTriggeredThisDash)
        {
            TryTriggerFleetingStep(naughtPlayer, checkSweptPath: false);
        }

        // Ambient Octobolt violet void sparks along dash path
        if (!Main.dedServ && Main.rand.NextBool(2))
        {
            Vector2 sparkVel =
                -dashDir * Main.rand.NextFloat(2f, 5f) + Main.rand.NextVector2Circular(2f, 2f);
            Color sCol = Main.rand.NextBool()
                ? WeepOctoboltTuning.ElectricViolet
                : WeepOctoboltTuning.HotLavender;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                Owner.MountedCenter,
                sparkVel,
                NaughtDomainAttackVisuals.Tint(sCol, domainRed),
                0.85f
            );
        }

        Projectile.Center = Owner.MountedCenter;
    }

    private void EmitWake(Player owner)
    {
        if (Main.dedServ || wakeEmitted)
            return;
        wakeEmitted = true;
        DomainWater.EnqueueSlashWake(
            owner.MountedCenter,
            dashDir,
            DomainWaterWakeTuning.SlashStrength,
            Vector2.Distance(startPos, targetPos)
        );
    }

    public override bool PreDraw(ref Color lightColor) => false;
}
