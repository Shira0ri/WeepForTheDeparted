using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public class NaughtDashTrail : WeepProjectile
{
    public const int TrailLifetime = WeepOctoboltTuning.DashTrailLifetime;

    public override string Texture => "ChrysosLib/Assets/Textures/NoiseSoft01";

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
                Projectile.owner,
                p,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.70f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!initialized)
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
        Vector2 perp = new(-dir.Y, dir.X);
        float angle = dir.ToRotation();
        float echoSign = chargeIndex == 1 ? -1f : 1f;

        var scope = OctoboltVfxRenderer.PassScope.Begin();
        scope.DomainRed = domainRed;
        if (!scope.IsValid)
            return false;

        try
        {
            DrawDash(
                ref scope,
                age,
                progress,
                opacity,
                flash,
                seed,
                len,
                dir,
                perp,
                angle,
                echoSign
            );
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
        float len,
        Vector2 dir,
        Vector2 perp,
        float angle,
        float echoSign
    )
    {
        // 1. Tilted 4-point tsuba cross-star glint at dash origin (F31-F33, no circular ring)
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
                angle + 0.18f * echoSign,
                starProg,
                1f,
                seed
            );
        }

        // 2. Primary cel-shaded razor dash needle + 1-2 angular speed-cut echoes (F34-F37)
        scope.DrawRazorBeam(
            startPos - dir * 16f,
            endPos + dir * 22f,
            WeepOctoboltTuning.DashBeamHalfWidth,
            progress,
            flash,
            opacity,
            seed
        );

        Vector2 mid = Vector2.Lerp(startPos, endPos, 0.42f) + perp * (echoSign * 14f);
        Vector2 echoEndA = mid + dir.RotatedBy(echoSign * 0.30f) * (len * 0.58f);
        scope.DrawRazorBeam(
            mid - dir * 18f,
            echoEndA,
            WeepOctoboltTuning.DashEchoHalfWidth,
            progress * 1.15f,
            flash * 0.85f,
            opacity * 0.86f,
            seed + 0.23f
        );

        if (chargeIndex != 0)
        {
            Vector2 echoStartB = Vector2.Lerp(startPos, endPos, 0.24f) - perp * (echoSign * 12f);
            Vector2 echoEndB = echoStartB + dir.RotatedBy(-echoSign * 0.24f) * (len * 0.50f);
            scope.DrawRazorBeam(
                echoStartB,
                echoEndB,
                WeepOctoboltTuning.DashEchoHalfWidth * 0.85f,
                progress * 1.25f,
                flash * 0.65f,
                opacity * 0.70f,
                seed + 0.51f
            );
        }

        DrawArrival(ref scope, age, angle, echoSign, flash, opacity, seed);
    }

    private void DrawArrival(
        ref OctoboltVfxRenderer.PassScope scope,
        int age,
        float angle,
        float echoSign,
        float flash,
        float opacity,
        float seed
    )
    {
        // 3. Crisp cel-shaded arrival blade crescent at destination (F38)
        if (age >= 2)
        {
            float arcProg = MathHelper.Clamp(
                (age - 2) / (float)Math.Max(1, TrailLifetime - 2),
                0f,
                1f
            );
            scope.DrawCrescentArc(
                endPos,
                WeepOctoboltTuning.DashArrivalCrescentRadius,
                angle,
                2.30f,
                0.28f,
                echoSign,
                arcProg,
                flash * 0.90f,
                opacity * 0.95f,
                seed + 0.11f,
                ellipseY: 1f
            );
        }
    }
}
