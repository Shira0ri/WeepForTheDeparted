using System;
using System.Collections.Generic;
using System.IO;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>
/// EX (Horizon's Severance) projected crimson spatial crescent wave emitted on every combo beat.
/// Shares hit deduplication with its originating NaughtHeldSwing beat so targets hit by the
/// odachi blade or crescent arc cannot be double-hit by the wave on the same beat.
/// </summary>
public class NaughtExWave : WeepProjectile
{
    public const int MaxLifetime = 20;
    public const float InitialSpeed = 26f;
    public const float VelocityDrag = 0.95f;
    public const float WaveHalfWidth = 55f;
    public const float WaveThickness = 24f;

    /// <summary>
    /// Active balance-profile damage multiplier for EX Spatial Waves.
    /// </summary>
    public static float DamageMult => WeepBalance.Active.ExWaveDamageMult;

    public override string Texture => "ChrysosLib/Assets/Textures/SlashBrush01";

    public int ComboStep
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    public int SwingDir => Projectile.ai[1] < 0f ? -1 : 1;

    /// <summary>
    /// Shared per-beat hit set from the spawning NaughtHeldSwing (local owner only).
    /// </summary>
    internal HashSet<int>? SharedBeatHits { get; set; }
    internal bool DomainRed { get; set; }
    internal float WaveSizeScale { get; set; } = 1f;

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write(WaveSizeScale);
        writer.Write((byte)(DomainRed ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        float scale = reader.ReadSingle();
        byte red = reader.ReadByte();
        if (accepted && red <= 1)
            DomainRed = red != 0;
        if (accepted && float.IsFinite(scale) && scale > 0.1f && scale <= 20f)
            WaveSizeScale = scale;
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 360;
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
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = MaxLifetime;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
    }

    public override void AI()
    {
        Projectile.velocity *= VelocityDrag;
        if (Projectile.velocity.LengthSquared() > 0.01f)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
        }

        if (!Main.dedServ && Main.rand.NextBool(2))
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            var perp = new Vector2(-dir.Y, dir.X);
            float scaledHalfWidth = WaveHalfWidth * WaveSizeScale;
            Vector2 pos =
                Projectile.Center
                + perp * Main.rand.NextFloat(-scaledHalfWidth * 0.75f, scaledHalfWidth * 0.75f);
            Vector2 vel =
                dir * Main.rand.NextFloat(1.5f, 4.0f) + Main.rand.NextVector2Circular(1f, 1f);
            if (Main.rand.NextBool(3))
            {
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    Projectile.owner,
                    pos,
                    vel * 0.7f,
                    new Color(245, 35, 70, 220),
                    0.65f
                );
            }
            else
            {
                Color col = Main.rand.NextBool() ? new Color(238, 26, 56) : new Color(185, 45, 255);
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    Projectile.owner,
                    pos,
                    vel,
                    NaughtDomainAttackVisuals.Tint(col, DomainRed),
                    0.72f
                );
            }
        }

        float fade = MathHelper.Clamp(Projectile.timeLeft / 7f, 0f, 1f);
        if (!Main.dedServ)
            Lighting.AddLight(
                Projectile.Center,
                (DomainRed ? NaughtDomainAttackTuning.Deep : new Vector3(0.75f, 0.14f, 0.45f))
                    * fade
            );
    }

    private float GetTiltAngle()
    {
        return ComboStep switch
        {
            0 => 0.12f * SwingDir,
            1 => 0.35f * SwingDir,
            2 => -0.35f * SwingDir,
            _ => 0f,
        };
    }

    public override bool? CanHitNPC(NPC target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (SharedBeatHits != null && SharedBeatHits.Contains(target.whoAmI))
            return false;

        return base.CanHitNPC(target);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = Projectile.velocity.SafeNormalize(Projectile.rotation.ToRotationVector2());
        Vector2 perp = dir.RotatedBy(MathHelper.PiOver2 + GetTiltAngle());
        float scaledHalfWidth = WaveHalfWidth * WaveSizeScale;
        float scaledThickness = WaveThickness * WaveSizeScale;
        Vector2 start = Projectile.Center - perp * scaledHalfWidth;
        Vector2 end = Projectile.Center + perp * scaledHalfWidth;
        float collisionPoint = 0f;

        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            scaledThickness,
            ref collisionPoint
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.HitDirectionOverride = Projectile.velocity.X >= 0f ? 1 : -1;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(target);
        SharedBeatHits?.Add(target.whoAmI);

        if (!Main.dedServ)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(4.5f, 4.5f);
                Color col = i % 2 == 0 ? new Color(245, 35, 70) : new Color(185, 45, 255);
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    Projectile.owner,
                    target.Center,
                    vel,
                    NaughtDomainAttackVisuals.Tint(col, DomainRed),
                    0.85f
                );
            }
        }
    }

    private static readonly ChrysosVertex2D[] waveQuadScratch = new ChrysosVertex2D[4];

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Effect? fx = ChrysosShaderLoader.SlashShader?.Value;
        Texture2D? brush = ChrysosShaderLoader.SlashBrush01?.Value;
        Texture2D? noise = ChrysosShaderLoader.RiftNoise?.Value;
        if (fx == null || brush == null || noise == null)
            return false;

        float lifeNorm = 1f - MathHelper.Clamp(Projectile.timeLeft / (float)MaxLifetime, 0f, 1f);
        float fade = MathHelper.Clamp(Projectile.timeLeft / 7f, 0f, 1f);
        float opacity = fade * 0.92f;
        if (opacity <= 0.01f)
            return false;

        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return false;

        GraphicsDevice device = scope.Device;
        device.Textures[0] = brush;
        device.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
        device.Textures[1] = noise;
        device.SamplerStates[1] = SamplerState.LinearWrap;

        fx.Parameters["uWorldViewProjection"]?.SetValue(scope.ViewProjection);
        SetWaveShaderParameters(fx, lifeNorm, opacity);
        BuildWaveQuad();

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, waveQuadScratch, 0, 2);
        }

        return false;
    }

    private void SetWaveShaderParameters(Effect fx, float lifeNorm, float opacity)
    {
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uFarSel"]?.SetValue(0f);
        fx.Parameters["uFarDim"]?.SetValue(0f);
        fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
        fx.Parameters["uRazorTailWiden"]?.SetValue(0.28f);
        fx.Parameters["uGlint"]?.SetValue(0f);
        fx.Parameters["uColorShift"]?.SetValue(0.25f);
        fx.Parameters["uFlowPhase"]?.SetValue(0.45f);
        fx.Parameters["uFrontGlow"]?.SetValue(1.8f);
        fx.Parameters["uSeed"]?.SetValue((Projectile.identity * 0.618f) % 1f);

        Vector3 hot = new(1.0f, 0.94f, 0.96f);
        fx.Parameters["uColHot"]?.SetValue(DomainRed ? NaughtDomainAttackTuning.Hot : hot);
        fx.Parameters["uColBright"]
            ?.SetValue(
                DomainRed
                    ? NaughtDomainAttackTuning.Bright
                    : new Vector3(0.98f, 0.14f, 0.34f) * NihilityDomainSystem.FallbackRed
            );
        fx.Parameters["uColDeep"]
            ?.SetValue(
                DomainRed
                    ? NaughtDomainAttackTuning.Deep
                    : new Vector3(0.55f, 0.04f, 0.45f) * NihilityDomainSystem.FallbackRed
            );
        fx.Parameters["uColDark"]
            ?.SetValue(
                DomainRed
                    ? NaughtDomainAttackTuning.Dark
                    : new Vector3(0.12f, 0.01f, 0.14f) * NihilityDomainSystem.FallbackRed
            );
        fx.Parameters["uColBurn"]
            ?.SetValue(
                DomainRed ? NaughtDomainAttackTuning.Bright : new Vector3(1.15f, 0.24f, 0.46f)
            );
        fx.Parameters["uColGlint"]?.SetValue(DomainRed ? NaughtDomainAttackTuning.Hot : hot);

        fx.Parameters["uMode"]?.SetValue(0f);
        fx.Parameters["uSweep"]?.SetValue(1f);
        fx.Parameters["uErode"]?.SetValue(lifeNorm * 0.38f);
        fx.Parameters["uTailErode"]?.SetValue(lifeNorm * 0.55f);
        fx.Parameters["uFlash"]?.SetValue((1f - lifeNorm) * 0.65f);
        fx.Parameters["uOpacity"]?.SetValue(opacity);
        fx.Parameters["uArcSpan"]?.SetValue(MathHelper.ToRadians(135f));
        fx.Parameters["uThick"]?.SetValue(0.24f);
        fx.Parameters["uFlip"]?.SetValue((float)SwingDir);
    }

    private void BuildWaveQuad()
    {
        float rot = Projectile.rotation + GetTiltAngle();
        Vector2 dir = rot.ToRotationVector2();
        var normal = new Vector2(-dir.Y, dir.X);

        float hx = 56f * WaveSizeScale;
        float hy = 72f * WaveSizeScale;
        Vector2 drawCenter = Projectile.Center - dir * (18f * WaveSizeScale);

        waveQuadScratch[0] = new ChrysosVertex2D(
            drawCenter - dir * hx - normal * hy,
            Color.White,
            new Vector3(0f, 0f, 1f)
        );
        waveQuadScratch[1] = new ChrysosVertex2D(
            drawCenter + dir * hx - normal * hy,
            Color.White,
            new Vector3(1f, 0f, 1f)
        );
        waveQuadScratch[2] = new ChrysosVertex2D(
            drawCenter - dir * hx + normal * hy,
            Color.White,
            new Vector3(0f, 1f, 1f)
        );
        waveQuadScratch[3] = new ChrysosVertex2D(
            drawCenter + dir * hx + normal * hy,
            Color.White,
            new Vector3(1f, 1f, 1f)
        );
    }
}
