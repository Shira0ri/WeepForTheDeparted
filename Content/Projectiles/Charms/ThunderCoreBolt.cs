using System;
using System.IO;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public sealed class ThunderCoreBolt : WeepProjectile, WeepBalance.IDomainEligibleProjectile
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.ThunderCoreBolt | WeepBalance.ProjectileKind.TrueUltimateStrike;

    public const int MaxLifetime = 28;
    public const float StrikeRadius = 110f;
    private const float BoltHalfWidth = 90f;
    private const float ScorchHalfWidth = 115f;
    private const float ScorchHalfHeight = 60f;

    public DomainEligibilityParams DomainEligibilityParams { get; set; }
    internal Vector2 TargetPos;
    internal Vector2 StrikeStart;
    private bool initialized;
    private bool struck;
    private bool clientFxPlayed;
    private float seed = -1f;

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
    }

    public override bool? CanDamage() => false;

    public override bool ShouldUpdatePosition() => false;

    private void Init(Vector2 targetPos)
    {
        TargetPos = targetPos;
        StrikeStart = targetPos - new Vector2(Main.rand.NextFloat(-52f, 52f), 720f);
        Projectile.Center = targetPos;
        seed = Main.rand.NextFloat();
        initialized = true;
        if (Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;
    }

    internal override void WriteState(BinaryWriter writer)
    {
        if (!initialized)
            Init(Projectile.Center);
        writer.WriteVector(TargetPos);
        writer.WriteVector(StrikeStart);
        writer.Write(seed);
        writer.Write((ushort)Math.Clamp(MaxLifetime - Projectile.timeLeft, 0, MaxLifetime));
        writer.Write((byte)(struck ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        Vector2 target = reader.ReadFiniteVector(),
            launch = reader.ReadFiniteVector();
        float visualSeed = reader.ReadSingle();
        ushort age = reader.ReadUInt16();
        byte spent = reader.ReadByte();
        if (!accepted || !float.IsFinite(visualSeed) || age > MaxLifetime || spent > 1)
            return;
        TargetPos = target;
        StrikeStart = launch;
        Projectile.Center = target;
        Projectile.timeLeft = Math.Max(1, MaxLifetime - age);
        seed = visualSeed;
        struck = spent == 1;
        initialized = true;
    }

    public override void AI()
    {
        if (!initialized)
            Init(Projectile.Center);

        if (seed < 0f)
        {
            seed = (Projectile.identity * 0.6180339887f) % 1f;
        }

        if (WeepNet.Authority && !struck)
        {
            struck = true;
            ExecuteStrike();
        }
        else if (!Main.dedServ && !clientFxPlayed && struck)
        {
            PlayClientStrikeFx(CasterProjectile.GetCaster(Projectile));
        }

        float age = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)MaxLifetime), 0f, 1f);
        float lightFade = 1f - age;
        if (!Main.dedServ)
            Lighting.AddLight(TargetPos, new Vector3(0.55f, 0.16f, 0.78f) * lightFade);
    }

    private void ExecuteStrike()
    {
        Player? owner = CasterProjectile.GetCaster(Projectile);
        NaughtPlayer? np =
            owner != null && owner.active ? owner.GetModPlayer<NaughtPlayer>() : null;

        if (np != null)
        {
            Projectile.CritChance = np.GetNaughtCritChance();
            WeepCueRouter.Emit(np, WeepCueId.ThunderCoreStrike, TargetPos);
        }
        else if (Main.netMode == NetmodeID.SinglePlayer)
        {
            WeepCueRouter.PlayCue(WeepCueId.ThunderCoreStrike, TargetPos);
        }

        if (!Main.dedServ && !clientFxPlayed)
            PlayClientStrikeFx(owner);

        if (WeepNet.Authority && np != null && owner != null && !owner.dead && !owner.ghost)
            StrikeTargets(np);
    }

    private void PlayClientStrikeFx(Player? owner)
    {
        clientFxPlayed = true;
        if (owner != null && owner.whoAmI == Main.myPlayer)
        {
            Main.instance.CameraModifiers.Add(
                new PunchCameraModifier(
                    TargetPos,
                    Vector2.UnitY,
                    3.5f,
                    6f,
                    8,
                    1200f,
                    "ThunderCoreBolt"
                )
            );
        }

        for (int i = 0; i < 12; i++)
        {
            float side = Main.rand.NextBool() ? 1f : -1f;
            var vel = new Vector2(
                side * Main.rand.NextFloat(2.5f, 7.5f),
                -Main.rand.NextFloat(0.6f, 3.0f)
            );
            Color col;
            if (i % 3 == 0)
                col = new Color(255, 215, 255);
            else if (i % 2 == 0)
                col = new Color(185, 45, 255);
            else
                col = new Color(255, 40, 75);
            WeepParticles.Spawn<VoidSparkPrt>(
                TargetPos + Main.rand.NextVector2Circular(12f, 6f),
                vel,
                col,
                Main.rand.NextFloat(0.75f, 1.05f)
            );
        }
    }

    private void StrikeTargets(NaughtPlayer caster)
    {
        using var debuffSource = AttributedNpcDebuffSystem.EnterSource(
            caster.Player,
            DebuffRewardSource.ThunderCore,
            (int)Projectile.ai[0]
        );
        var targets = new System.Collections.Generic.List<NPC>(16);
        ChrysosTargeting.CollectBlastTargets(
            TargetPos,
            StrikeRadius,
            targets,
            out _,
            requireDamageable: true
        );
        for (int i = 0; i < targets.Count; i++)
        {
            NPC npc = targets[i];
            if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                continue;

            int hitDir = npc.Center.X >= caster.Player.Center.X ? 1 : -1;
            int damage = caster.GetNaughtAbilityDamage(WeepBalance.Active.ThunderCoreBoltMult);
            int dealt = caster.StrikeNPC(
                npc,
                damage,
                hitDir,
                crit: true,
                knockBack: 6f,
                sourceProj: Projectile,
                isUltimate: true
            );
            if (dealt > 0 && npc.active)
                AttributedNpcDebuffSystem.Apply(caster.Player, npc, BuffID.Electrified, 180);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float age = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)MaxLifetime), 0f, 1f);
        if (DrawShaderLightning(age))
            return false;

        // Fallback if shader fails to load
        float alpha = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        Color core = new Color(255, 245, 255) * alpha;
        Color glow = new Color(185, 45, 255) * (0.9f * alpha);

        Vector2 p1 = StrikeStart - Main.screenPosition;
        Vector2 p2 = TargetPos - Main.screenPosition;
        Weep2DPrimitives.DrawGlowLine(Main.spriteBatch, p1, p2, core, glow, 3.5f, 16f);
        return false;
    }

    private bool DrawShaderLightning(float age)
    {
        Effect? fx = ShaderLoader.ThunderCoreShader;
        if (
            fx is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
        )
            return false;

        if (
            fx.Techniques["BoltTech"] is not { } boltTech
            || fx.Techniques["ScorchTech"] is not { } scorchTech
        )
            return false;

        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return false;

        using var techScope = new ChrysosEffectTechniqueScope(fx);

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uSeed"]?.SetValue(seed);
        fx.Parameters["uAge"]?.SetValue(age);
        fx.Parameters["uJitter"]?.SetValue(0.52f);
        fx.Parameters["uBranch"]?.SetValue(0.90f);
        fx.Parameters["uOpacity"]?.SetValue(1.0f);
        fx.Parameters["uColHot"]?.SetValue(new Vector3(1.85f, 1.45f, 1.75f));
        fx.Parameters["uColCrimson"]?.SetValue(new Vector3(1.45f, 0.10f, 0.28f));
        fx.Parameters["uColViolet"]?.SetValue(new Vector3(0.72f, 0.16f, 1.25f));
        fx.Parameters["uNoiseTex"]?.SetValue(noise);

        Vector2 axis = TargetPos - StrikeStart;
        Vector2 perp =
            axis.LengthSquared() > 1f
                ? Vector2.Normalize(new Vector2(-axis.Y, axis.X)) * BoltHalfWidth
                : new Vector2(BoltHalfWidth, 0f);

        fx.CurrentTechnique = boltTech;
        WeepRenderScope.DrawQuad(
            scope.Device,
            fx,
            StrikeStart - perp,
            StrikeStart + perp,
            TargetPos - perp,
            TargetPos + perp
        );

        fx.CurrentTechnique = scorchTech;
        WeepRenderScope.DrawCenteredQuad(
            scope.Device,
            fx,
            TargetPos,
            ScorchHalfWidth,
            ScorchHalfHeight
        );

        return true;
    }
}
