using System;
using System.Collections.Generic;
using System.IO;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : WeepProjectile, WeepBalance.ISureHitProjectile
{
    internal sealed class ActiveSlash
    {
        public NaughtSlashArcDef Def;
        public float BirthAge;
        public int Beat;
        public bool DomainRed;
        public float Aim;
        public int Facing;
        public float ReachPx;
        public float GatherFromRot;
        public float GatherFromDepth;
        public bool HasGatherFrom;
        public bool SoundPlayed;
        public bool DomainSureHitTriggered;
        public bool FinisherReleased;
        public bool SureHitSweepFinished;
        public bool SureHitJuiceTriggered;
        public bool RailExecutionJuiceTriggered;
        public float LastSureHitCheckAge = float.NegativeInfinity;
        public readonly HashSet<int> ArcHitTargets = new();
        public readonly HashSet<int> SureHitTargets = new();
    }

    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/NaughtBlade";

    internal override bool ExemptFromTimeStop => true;

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.NaughtHeldSwing
        | WeepBalance.ProjectileKind.E6InheritedUltimateStrike;

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    public int ComboStep
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    public bool IsFinisher => ComboStep == 3;

    internal readonly List<ActiveSlash> ActiveSlashes = new(6);
    internal float ComboAge;

    private readonly NaughtHeldSwingBladePresenter bladePresenter = new();

    private float beatElapsed;
    private float speedMult = 1f;
    private int lockedDirection = 1;
    private float beatAimAngle;
    private float currentReachPx;
    private ushort beatSerial;
    private ushort lastReceivedBeatSerial;
    private bool receivedBeat;
    private bool beatInitialized;
    private bool beatDomainRed;
    private bool flashStepCancelled;

    private float BeatDuration => IsFinisher ? 20f : 14f;

    private float BladeReach
    {
        get
        {
            var reaches = WeepBalance.Active.ComboBaseReachPx;
            int step = Math.Clamp(ComboStep, 0, reaches.Length - 1);
            return reaches[step];
        }
    }

    private static Vector2 CenterOf(Player owner, ActiveSlash slash) =>
        owner.MountedCenter + slash.Aim.ToRotationVector2() * slash.Def.OffsetAlongAim;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 2;
        Projectile.ownerHitCheck = false;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
    }

    public virtual void OnBeatStart(int beat, ref float speed, ref float reach) { }

    public virtual void OnBeatSlash(int beat, float progress, Vector2 bladeTip) { }

    public virtual void OnBeatHit(int beat, NPC target, NPC.HitInfo hit, int damageDone) { }

    public virtual void OnFinisherRelease(int beat, Vector2 aimDir, int beatDamage) { }

    public virtual void OnComboInterrupt(Vector2 cancelPosition) { }

    internal bool TryGetArmPose(
        out float frontRotation,
        out Player.CompositeArmStretchAmount frontStretch,
        out float backRotation,
        out Player.CompositeArmStretchAmount backStretch
    ) =>
        bladePresenter.TryGetArmPose(
            out frontRotation,
            out frontStretch,
            out backRotation,
            out backStretch
        );

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write((byte)ComboStep);
        writer.Write(beatSerial);
        writer.Write((sbyte)lockedDirection);
        writer.Write(beatElapsed);
        writer.Write(speedMult);
        writer.Write(beatAimAngle);
        writer.Write(currentReachPx);
        writer.Write((byte)(beatDomainRed ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        byte beat = reader.ReadByte();
        ushort serial = reader.ReadUInt16();
        sbyte facing = reader.ReadSByte();
        float elapsed = reader.ReadSingle();
        float speed = reader.ReadSingle();
        float aim = reader.ReadSingle();
        float reachPx = reader.ReadSingle();
        byte red = reader.ReadByte();

        if (
            !accepted
            || beat > 3
            || red > 1
            || facing is not (-1 or 1)
            || !float.IsFinite(elapsed)
            || elapsed < 0f
            || !float.IsFinite(speed)
            || speed <= 0f
            || !float.IsFinite(aim)
            || !float.IsFinite(reachPx)
            || reachPx <= 0f
        )
            return;

        ComboStep = beat;
        lockedDirection = facing;
        speedMult = speed;
        beatAimAngle = aim;
        currentReachPx = reachPx;
        beatDomainRed = red != 0;

        if (Owner != null)
            Projectile.scale = reachPx / MathF.Max(1f, BladeReach);

        if (!receivedBeat || serial != lastReceivedBeatSerial)
        {
            lastReceivedBeatSerial = serial;
            beatElapsed = elapsed;
            ActiveSlash slash = BuildActiveSlash(beat, aim, facing, reachPx, ComboAge - elapsed);
            slash.SoundPlayed = elapsed >= slash.Def.GatherFrames;
            slash.DomainSureHitTriggered = elapsed >= slash.Def.SweepFrames;
            slash.FinisherReleased = elapsed >= slash.Def.GatherFrames;
            slash.SureHitSweepFinished = elapsed >= slash.Def.SweepFrames;
            slash.SureHitJuiceTriggered = elapsed >= slash.Def.SweepFrames;
            PushActiveSlash(slash);
        }
        else
        {
            beatElapsed = elapsed;
        }

        receivedBeat = true;
    }

    public override void AI()
    {
        if (
            Owner == null
            || !Owner.active
            || Owner.dead
            || Owner.CCed
            || Owner.noItems
            || !WeepProjectileKinds.IsNaughtItemType(Owner.HeldItem?.type ?? 0)
        )
        {
            Projectile.Kill();
            return;
        }

        if (TryCancelIntoFlashStep())
            return;

        if (!WeepNet.Authority && !receivedBeat)
            return;

        if (WeepNet.Authority && !beatInitialized)
        {
            beatInitialized = true;
            InitComboBeat();
        }

        ComboAge += speedMult;
        if (WeepNet.Authority || beatElapsed < BeatDuration)
            beatElapsed = MathF.Min(
                beatElapsed + speedMult,
                WeepNet.Authority ? float.MaxValue : BeatDuration
            );

        bool localHitStopped =
            !Main.dedServ && Owner.whoAmI == Main.myPlayer && ChrysosJuice.IsHitStopped;

        UpdateActiveSlashEvents();
        if (!localHitStopped)
        {
            UpdateAuthoritativePose();
            if (!Main.dedServ)
            {
                UpdateBladePose();
                bladePresenter.UpdateClientPlayerPose(Owner);
            }
        }

        if (WeepNet.Authority && beatElapsed >= BeatDuration)
        {
            if (Owner.GetModPlayer<NaughtPlayer>().SwingHeld && !Owner.noItems && !Owner.CCed)
            {
                ComboStep = (ComboStep + 1) % 4;
                InitComboBeat();
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    internal void UpdateAuthoritativePose()
    {
        if (Owner == null)
            return;

        int facing = ActiveSlashes.Count > 0 ? ActiveSlashes[^1].Facing : lockedDirection;
        Owner.heldProj = Projectile.whoAmI;
        Owner.direction = facing;
        Owner.itemTime = Owner.itemAnimation = 2;
        Projectile.Center = Owner.MountedCenter;
        Projectile.timeLeft = 10;
    }

    private void UpdateBladePose()
    {
        if (Owner == null)
            return;

        if (ActiveSlashes.Count == 0)
        {
            bladePresenter.ClearBladePose();
            return;
        }

        ActiveSlash a = ActiveSlashes[^1];
        var poseInput = new NaughtHeldSwingBladePresenter.SlashPoseInput(
            a.BirthAge,
            a.Beat,
            a.DomainRed,
            a.Aim,
            a.Facing,
            a.ReachPx,
            a.GatherFromRot,
            a.GatherFromDepth,
            a.HasGatherFrom
        );
        bladePresenter.UpdateBladePose(
            Owner,
            CasterProjectile.Slot(Projectile),
            Projectile.Center,
            in a.Def,
            in poseInput,
            ComboAge,
            speedMult
        );
    }

    private bool TryCancelIntoFlashStep()
    {
        if (Owner == null)
            return false;

        if (
            !Main.dedServ
            && Main.netMode == NetmodeID.SinglePlayer
            && Owner.whoAmI == Main.myPlayer
            && Main.mouseRight
            && Main.mouseRightRelease
        )
        {
            var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
            if (naughtPlayer.CanCastFlashStep())
            {
                OnComboInterrupt(Owner.MountedCenter);
                flashStepCancelled = true;
                Projectile.Kill();
                CasterProjectile.Spawn(
                    Projectile.GetSource_FromThis(),
                    Owner.MountedCenter,
                    (Main.MouseWorld - Owner.MountedCenter).SafeNormalize(
                        Vector2.UnitX * Owner.direction
                    ),
                    WeepProjectileKinds.NaughtDashType,
                    0,
                    0f,
                    Owner.whoAmI
                );
                return true;
            }
        }

        return false;
    }

    public override void OnKill(int timeLeft)
    {
        try
        {
            if (Main.dedServ || Owner == null)
                return;

            int maxRemain = flashStepCancelled ? 6 : -1;
            for (int i = 0; i < ActiveSlashes.Count; i++)
            {
                ActiveSlash a = ActiveSlashes[i];
                NaughtHeldSwingVfx.AddLingeringSlash(
                    in a.Def,
                    CenterOf(Owner, a),
                    ComboAge - a.BirthAge,
                    speedMult,
                    CasterProjectile.Slot(Projectile),
                    maxRemain
                );
            }
        }
        finally
        {
            ActiveSlashes.Clear();
        }
    }
}
