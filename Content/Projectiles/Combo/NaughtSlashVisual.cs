using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed class NaughtSlashVisual : WeepProjectile, INaughtMirrorRenderable
{
    public int FlipDirection
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    public int ParentSwingWhoAmI
    {
        get => (int)Projectile.ai[1];
        set => Projectile.ai[1] = value;
    }

    internal int MaxTime = 18;
    internal float SlashRadius = 130f;
    internal float SlashSpan = 2.8f;
    internal bool AnchorToOwner = true;
    internal bool VisualOnly;
    private bool domainRed;
    private bool redLightningSpawned;

    internal Vector3 ColHot = new(1.35f, 1.18f, 1.40f);
    internal Vector3 ColBright = new(0.92f, 0.22f, 1.25f);
    internal Vector3 ColDeep = new(0.44f, 0.04f, 0.72f);
    internal Vector3 ColDark = new(0.10f, 0.015f, 0.18f);

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    public override string Texture => "ChrysosLib/Assets/Textures/SlashBrush01";

    internal override bool ExemptFromTimeStop => true;

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.NaughtSlashVisual
        | WeepBalance.ProjectileKind.E6InheritedUltimateStrike;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ownerHitCheck = true;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.timeLeft = 18;
        SlashRadius = WeepBalance.Active.ComboBaseReachPx[0] * 1.10f * 0.85f;
    }

    public void InitArc(
        Vector2 center,
        float angle,
        float radius,
        float span,
        int direction,
        int duration,
        Vector3 hot,
        Vector3 bright,
        Vector3 deep,
        Vector3 dark,
        int parentWhoAmI
    )
    {
        Projectile.Center = center;
        domainRed = NaughtDomainAttackVisuals.Capture(CasterProjectile.Slot(Projectile), center);
        Projectile.rotation = angle;
        FlipDirection = direction;
        SlashRadius = radius;
        SlashSpan = span;
        Projectile.timeLeft = duration;
        MaxTime = duration;
        ColHot = hot;
        ColBright = bright;
        ColDeep = deep;
        ColDark = dark;
        ParentSwingWhoAmI = parentWhoAmI;
        Projectile.ai[2] = angle;
    }

    public static NaughtSlashVisual? SpawnSlashArc(
        IEntitySource source,
        Vector2 center,
        float angle,
        float radius,
        float span,
        int direction,
        int duration,
        Vector3 hot,
        Vector3 bright,
        Vector3 deep,
        Vector3 dark,
        int damage,
        float knockback,
        int parentWhoAmI,
        int owner
    )
    {
        int p = CasterProjectile.Spawn(
            source,
            center,
            Vector2.Zero,
            ModContent.ProjectileType<NaughtSlashVisual>(),
            damage,
            knockback,
            owner,
            direction,
            parentWhoAmI
        );
        if (
            p >= 0
            && p < Main.maxProjectiles
            && Main.projectile[p].ModProjectile is NaughtSlashVisual slash
        )
        {
            slash.InitArc(
                center,
                angle,
                radius,
                span,
                direction,
                duration,
                hot,
                bright,
                deep,
                dark,
                parentWhoAmI
            );
            return slash;
        }
        return null;
    }

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write((byte)((AnchorToOwner ? 1 : 0) | (VisualOnly ? 2 : 0) | (domainRed ? 4 : 0)));
        writer.Write((ushort)Math.Clamp(MaxTime, 1, ushort.MaxValue));
        writer.Write((ushort)Math.Clamp(Projectile.timeLeft, 0, ushort.MaxValue));
        writer.Write(SlashRadius);
        writer.Write(SlashSpan);
        WriteColor(writer, ColHot);
        WriteColor(writer, ColBright);
        WriteColor(writer, ColDeep);
        WriteColor(writer, ColDark);
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        byte flags = reader.ReadByte();
        ushort lifetime = reader.ReadUInt16();
        ushort timeLeft = reader.ReadUInt16();
        float radius = reader.ReadSingle();
        float span = reader.ReadSingle();
        bool hotValid = TryReadColor(reader, out Vector3 hot);
        bool brightValid = TryReadColor(reader, out Vector3 bright);
        bool deepValid = TryReadColor(reader, out Vector3 deep);
        bool darkValid = TryReadColor(reader, out Vector3 dark);
        bool colorsValid = hotValid && brightValid && deepValid && darkValid;
        if (
            !accepted
            || flags > 7
            || lifetime == 0
            || timeLeft == 0
            || !float.IsFinite(radius)
            || radius <= 0f
            || !float.IsFinite(span)
            || span <= 0f
            || !colorsValid
        )
            return;

        AnchorToOwner = (flags & 1) != 0;
        VisualOnly = (flags & 2) != 0;
        domainRed = (flags & 4) != 0;
        MaxTime = lifetime;
        Projectile.timeLeft = Math.Min(timeLeft, lifetime);
        SlashRadius = radius;
        SlashSpan = span;
        ColHot = hot;
        ColBright = bright;
        ColDeep = deep;
        ColDark = dark;
        Projectile.rotation = Projectile.ai[2];
    }

    private static void WriteColor(BinaryWriter writer, Vector3 color)
    {
        writer.Write(color.X);
        writer.Write(color.Y);
        writer.Write(color.Z);
    }

    private static bool TryReadColor(BinaryReader reader, out Vector3 color)
    {
        color = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return float.IsFinite(color.X)
            && float.IsFinite(color.Y)
            && float.IsFinite(color.Z)
            && color.X >= 0f
            && color.Y >= 0f
            && color.Z >= 0f;
    }

    internal void SetDomainRed(bool value) => domainRed = value;

    public override void AI()
    {
        if (AnchorToOwner && Owner != null && Owner.active)
            Projectile.Center = Owner.MountedCenter;

        if (!Main.dedServ && !Main.gamePaused && domainRed && VisualOnly && !redLightningSpawned)
        {
            redLightningSpawned = true;
            NaughtCloneVfx.SpawnStrikeMicroArc(
                CasterProjectile.Slot(Projectile),
                Projectile.Center,
                Projectile.rotation.ToRotationVector2(),
                domainRed: true
            );
        }
    }

    private NaughtSlashArcDef BuildArcDef()
    {
        int life = Math.Max(6, MaxTime);
        int sweepFrames = Math.Max(3, life / 4);
        int erodeStart = Math.Max(sweepFrames + 1, (int)(life * 0.35f));
        float half = SlashRadius / 0.90f;

        return new NaughtSlashArcDef
        {
            SweepFrames = sweepFrames,
            GatherFrames = 0,
            CreepAmt = 0f,
            BurstTaut = 0f,
            LandPop = 0.03f,
            Life = life,
            ErodeStart = erodeStart,
            ErodeFrames = Math.Max(4, life - erodeStart),
            ColorShiftDelay = erodeStart,
            ColorShiftFrames = Math.Max(4, life - erodeStart),
            DamageStart = 0,
            DamageEnd = sweepFrames + 2,
            Rot = Projectile.rotation,
            Span = SlashSpan,
            Thick = 0.32f,
            HalfX = half,
            HalfY = half,
            Flip = FlipDirection >= 0 ? 1f : -1f,
            DepthSign = 0f,
            OffsetAlongAim = 0f,
            Opacity = 0.96f,
            FrontGlow = 2.1f,
            TailErode = 0.45f,
            FlashPower = 0.65f,
            RazorTailWiden = 0.38f,
            FarDim = 0f,
            Seed = (Projectile.whoAmI * 0.173f) % 1f,
            BrushInk = 0.20f,
            DryBrush = 0.30f,
            SplitTail = 0.40f,
            ColCore = domainRed ? NaughtDomainAttackTuning.Hot : ColHot,
            ColMid = domainRed ? NaughtDomainAttackTuning.Bright : ColBright,
            ColDeep = domainRed ? NaughtDomainAttackTuning.Deep : ColDeep,
            ColEdge = domainRed ? NaughtDomainAttackTuning.Dark : ColDark,
        };
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (VisualOnly)
            return false;

        return base.CanHitNPC(target);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (VisualOnly)
            return false;

        NaughtSlashArcDef def = BuildArcDef();
        float lt = Math.Max(0, MaxTime - Projectile.timeLeft);
        Rectangle greedyBox = targetHitbox;
        greedyBox.Inflate(24, 24);
        return NaughtSlashArcGeometry.IntersectsArc(
            in def,
            Projectile.Center,
            Projectile.Center,
            lt,
            greedyBox,
            0.04f
        );
    }

    public override bool? CanCutTiles() => !VisualOnly && Owner != null;

    public override void CutTiles()
    {
        if (VisualOnly || Owner == null)
            return;

        NaughtSlashArcDef def = BuildArcDef();
        CutSlashArc(Owner, Projectile.trap, Projectile.Center, in def);
    }

    private static void CutSlashArc(
        Player owner,
        bool isTrap,
        Vector2 center,
        in NaughtSlashArcDef def
    )
    {
        DelegateMethods.tilecut_0 = Terraria.Enums.TileCuttingContext.AttackProjectile;
        DelegateMethods.tileCutIgnore = owner.GetTileCutIgnorance(false, isTrap);
        for (int k = 0; k < 12; k++)
        {
            Vector2 tip = NaughtSlashArcGeometry.StaticPointAt(in def, center, k / 11f);
            Utils.PlotTileLine(center, tip, 36f, DelegateMethods.CutTiles);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(target);
        modifiers.HitDirectionOverride = target.Center.X >= Projectile.Center.X ? 1 : -1;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f }, target.Center);
        for (int i = 0; i < 8; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(5f, 5f);
            Color col = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                target.Center,
                vel,
                col,
                0.9f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;

    bool INaughtMirrorRenderable.IsRenderActive => Projectile.active;
    int INaughtMirrorRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    Player? INaughtMirrorRenderable.RenderOwner => Owner;

    void INaughtMirrorRenderable.DrawArc(GraphicsDevice device, Effect fx) => DrawArc(device, fx);

    internal void DrawArc(GraphicsDevice device, Effect fx)
    {
        NaughtSlashArcDef def = BuildArcDef();
        float lt = Math.Max(0, MaxTime - Projectile.timeLeft);
        NaughtSlashArcRenderer.DrawTwoLayers(
            device,
            fx,
            in def,
            Projectile.Center,
            lt,
            depthPass: 0f
        );
    }
}
