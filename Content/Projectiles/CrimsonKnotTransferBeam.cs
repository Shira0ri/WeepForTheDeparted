using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public class CrimsonKnotTransferBeam : ModProjectile
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    public const int BeamDuration = 22;

    private Vector2 startPos;
    private bool initialized;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = BeamDuration;
    }

    public static void SpawnBeam(IEntitySource source, Vector2 fromPos, int targetWhoAmI)
    {
        if (Main.dedServ || Main.netMode == NetmodeID.Server)
            return;

        int idx = Projectile.NewProjectile(
            source,
            fromPos,
            Vector2.Zero,
            ModContent.ProjectileType<CrimsonKnotTransferBeam>(),
            0,
            0f,
            Main.myPlayer,
            targetWhoAmI
        );
        if (
            idx >= 0
            && idx < Main.maxProjectiles
            && Main.projectile[idx].ModProjectile is CrimsonKnotTransferBeam beam
        )
        {
            beam.startPos = fromPos;
            beam.initialized = true;
        }
    }

    public override void AI()
    {
        if (!initialized)
        {
            initialized = true;
            startPos = Projectile.Center;
        }

        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx < 0 || targetIdx >= Main.maxNPCs || !Main.npc[targetIdx].active)
        {
            Projectile.Kill();
            return;
        }

        NPC target = Main.npc[targetIdx];
        Vector2 targetPos = target.Center;

        // Particles traveling along the tether from source to target
        if (!Main.dedServ && Main.rand.NextBool(2))
        {
            float progress = Main.rand.NextFloat(0.1f, 0.95f);
            var particlePos = Vector2.Lerp(startPos, targetPos, progress);
            Vector2 vel =
                (targetPos - startPos).SafeNormalize(Vector2.UnitX) * Main.rand.NextFloat(3f, 7f);
            Color col = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                particlePos,
                vel,
                col,
                0.85f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx < 0 || targetIdx >= Main.maxNPCs || !Main.npc[targetIdx].active)
            return false;

        NPC target = Main.npc[targetIdx];
        Vector2 targetPos = target.Center;
        Vector2 diff = targetPos - startPos;
        float length = diff.Length();
        if (length < 2f)
            return false;

        float rotation = diff.ToRotation();
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return false;

        // Fade in fast, fade out towards end
        float lifeRatio = Projectile.timeLeft / (float)BeamDuration;
        float alpha = MathHelper.Clamp((float)Math.Sin(lifeRatio * MathHelper.Pi) * 1.25f, 0f, 1f);

        Vector2 screenStart = startPos - Main.screenPosition;
        var origin = new Vector2(0f, 0.5f);

        DrawBeam(pixel, screenStart, origin, length, rotation, alpha);
        return false;
    }

    private static void DrawBeam(
        Texture2D pixel,
        Vector2 screenStart,
        Vector2 origin,
        float length,
        float rotation,
        float alpha
    )
    {
        using (
            WeepSpriteBatchScope.Begin(
                Main.spriteBatch,
                SpriteSortMode.Deferred,
                BlendState.Additive,
                SamplerState.LinearClamp,
                transform: WeepRenderScope.WorldTransform
            )
        )
        {
            Color crimsonGlow = new Color(245, 25, 80) * (alpha * 0.70f);
            Main.spriteBatch.Draw(
                pixel,
                screenStart,
                new Rectangle(0, 0, 1, 1),
                crimsonGlow,
                rotation,
                origin,
                new Vector2(length, 10f),
                SpriteEffects.None,
                0f
            );

            Color violetLine = new Color(175, 45, 240) * (alpha * 0.85f);
            Main.spriteBatch.Draw(
                pixel,
                screenStart,
                new Rectangle(0, 0, 1, 1),
                violetLine,
                rotation,
                origin,
                new Vector2(length, 5f),
                SpriteEffects.None,
                0f
            );

            Color whiteCore = new Color(255, 240, 255) * alpha;
            Main.spriteBatch.Draw(
                pixel,
                screenStart,
                new Rectangle(0, 0, 1, 1),
                whiteCore,
                rotation,
                origin,
                new Vector2(length, 2f),
                SpriteEffects.None,
                0f
            );
        }
    }
}
