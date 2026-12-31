using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed class NaughtDashTrail : WeepProjectile, IDomainWaterReflectable
{
    int IDomainWaterReflectable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);

    bool IDomainWaterReflectable.DrawWaterReflection(ref Color lightColor) =>
        PreDraw(ref lightColor);

    public const int TrailLifetime = WeepOctoboltTuning.DashTrailLifetime;

    public override string Texture => "ChrysosLib/Assets/Textures/NoiseSoft01";

    internal override bool ExemptFromTimeStop => true;

    private Vector2 startPos;
    private Vector2 endPos;
    private byte chargeIndex;
    private bool initialized;
    private bool domainRed;

    public override void SetDefaults()
    {
        Projectile.width = 2;
        Projectile.height = 2;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TrailLifetime;
    }

    public void InitTrail(Vector2 start, Vector2 end, byte charge = 0, bool red = false)
    {
        startPos = start;
        endPos = end;
        chargeIndex = (byte)(charge % 3);
        domainRed = red;
        Projectile.Center = (start + end) * 0.5f;
        initialized = true;
    }

    internal override void WriteState(BinaryWriter writer)
    {
        writer.WriteVector(startPos);
        writer.WriteVector(endPos);
        writer.Write(chargeIndex);
        writer.Write((byte)(domainRed ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        Vector2 start = reader.ReadFiniteVector(),
            end = reader.ReadFiniteVector();
        byte charge = reader.ReadByte();
        byte red = reader.ReadByte();
        if (accepted && charge <= 2 && red <= 1)
            InitTrail(start, end, charge, red != 0);
    }

    public override void AI()
    {
        if (!Main.dedServ && Main.rand.NextBool(3) && initialized)
        {
            float f = Main.rand.NextFloat();
            Vector2 p = Vector2.Lerp(startPos, endPos, f) + Main.rand.NextVector2Circular(6f, 6f);
            Vector2 vel =
                -Vector2.UnitY * Main.rand.NextFloat(0.4f, 1.3f)
                + Main.rand.NextVector2Circular(0.8f, 0.8f);
            Color col = Main.rand.NextBool()
                ? WeepOctoboltTuning.ElectricViolet
                : WeepOctoboltTuning.HotLavender;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                p,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.70f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !initialized)
            return false;

        Vector2 diff = endPos - startPos;
        float lenSq = diff.LengthSquared();
        if (lenSq < 64f)
            return false;

        int age = TrailLifetime - Projectile.timeLeft;
        float progress = MathHelper.Clamp(age / (float)TrailLifetime, 0f, 1f);
        float opacity = MathHelper.Clamp(Projectile.timeLeft / (float)TrailLifetime, 0f, 1f);
        float flash = MathHelper.Clamp(1f - progress * 2.8f, 0f, 1f);
        float seed = (Projectile.identity % 17) * 0.17f + chargeIndex * 0.31f;

        float len = MathF.Sqrt(lenSq);
        Vector2 dir = diff / len;
        float angle = dir.ToRotation();
        float echoSign = chargeIndex == 1 ? -1f : 1f;

        var scope = OctoboltVfxRenderer.PassScope.Begin();
        if (!scope.IsValid)
            return false;
        scope.DomainRed = domainRed;

        try
        {
            DrawDash(ref scope, age, progress, opacity, flash, seed, dir, angle, echoSign);
        }
        finally
        {
            scope.End();
        }

        return false;
    }

    private void DrawDash(
        ref OctoboltVfxRenderer.PassScope scope,
        int age,
        float progress,
        float opacity,
        float flash,
        float seed,
        Vector2 dir,
        float angle,
        float echoSign
    )
    {
        // 1. Sharp 4-point tsuba cross-star glint at dash origin
        if (age <= WeepOctoboltTuning.StarGlintDuration)
        {
            float starProg = MathHelper.Clamp(
                age / (float)WeepOctoboltTuning.StarGlintDuration,
                0f,
                1f
            );
            scope.DrawStarGlint(
                startPos,
                WeepOctoboltTuning.StarGlintHalfSize,
                angle + 0.12f * echoSign,
                starProg,
                1f,
                seed
            );
        }

        // 2. Single slightly thicker linear flash-blink streak (white-hot core -> violet-magenta edge)
        float unroll = MathHelper.Clamp(
            (age + 1f) / (float)WeepOctoboltTuning.DashDuration,
            0.14f,
            1f
        );
        var head = Vector2.Lerp(startPos, endPos, unroll);
        scope.DrawRazorBeam(
            startPos - dir * 14f,
            head + dir * 18f,
            WeepOctoboltTuning.DashBeamHalfWidth * (0.65f + 0.35f * opacity),
            progress,
            flash,
            opacity,
            seed
        );
    }
}
