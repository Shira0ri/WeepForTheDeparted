using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    internal static bool HasAnyDrawable() =>
        !Main.gameMenu && !Main.dedServ && Flowers.Any(CanPresent);

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (Main.dedServ || Flowers.Count == 0)
            return;
        DrawAuraPass(batch, BlendState.Additive, AuraPass.BackGlow);
        DrawAuraPass(batch, BlendState.AlphaBlend, AuraPass.Ink);
        DrawPass(batch, BlendState.AlphaBlend, false, false);
        DrawPass(batch, BlendState.Additive, true, false);
        DrawAuraPass(batch, BlendState.Additive, AuraPass.FrontGlow);
        DrawPass(batch, BlendState.AlphaBlend, false, true);
    }

    private static void DrawPass(SpriteBatch batch, BlendState blend, bool glow, bool coreOnly)
    {
        batch.Begin(
            SpriteSortMode.Deferred,
            blend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            foreach (Flower flower in Flowers.Where(CanPresent))
                DrawFlower(batch, flower, glow, coreOnly);
        }
        finally
        {
            batch.End();
        }
    }

    private static bool CanPresent(Flower flower) => CanPresentOwner(flower.Owner);

    private static void DrawFlower(SpriteBatch batch, Flower flower, bool glow, bool coreOnly)
    {
        float reveal = MathHelper.Clamp(flower.Age / flower.RevealAt, 0f, 1f);
        float hold = MathHelper.Clamp(flower.Age / flower.BreakupAt, 0f, 1f);
        float release = MathHelper.Clamp(
            (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.PetalTailSeconds,
            0f,
            1f
        );
        Vector2 center = flower.Center - Main.screenPosition;
        if (!coreOnly)
            DrawPetals(
                batch,
                center,
                PetalRadius(flower.Diameter),
                reveal,
                hold,
                release,
                glow,
                flower.Aura.FlowerTilt
            );
        if (glow || coreOnly)
            DrawCore(batch, center, flower, glow);
    }

    private static void DrawPetals(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float reveal,
        float hold,
        float release,
        bool glow,
        float tilt
    )
    {
        Texture2D texture = ModContent
            .Request<Texture2D>(
                glow
                    ? "WeepForTheDeparted/Assets/Textures/RainbladePetalGlow"
                    : "WeepForTheDeparted/Assets/Textures/RainbladePetal"
            )
            .Value;
        foreach (int i in RainbladeFlowerTuning.PetalOrder)
        {
            Vector2 axis = (RainbladeFlowerTuning.PetalAngles[i] + tilt).ToRotationVector2();
            Vector2 origin = center + axis * ReleaseDistance(release);
            float curl = release * (i % 2 == 0 ? 1f : -1f) * RainbladeFlowerTuning.PetalReleaseCurl;
            float length =
                radius
                * HoldLengthScale(hold)
                * RainbladeFlowerTuning.PetalLengths[i]
                * (1f - RainbladeFlowerTuning.PetalLengthShrink * release);
            float width =
                radius
                * RainbladeFlowerTuning.PetalWidthScale
                * RainbladeFlowerTuning.PetalWidths[i]
                * (1f - RainbladeFlowerTuning.PetalWidthShrink * release);
            DrawPetal(
                batch,
                texture,
                origin,
                axis.ToRotation() + curl,
                length,
                width,
                reveal * ReleaseAlpha(release),
                i
            );
        }
    }

    private static void DrawPetal(
        SpriteBatch batch,
        Texture2D texture,
        Vector2 origin,
        float rotation,
        float length,
        float halfWidth,
        float alpha,
        int index
    )
    {
        int row = RainbladeFlowerTuning.PetalVariants[index];
        Rectangle source = new(
            0,
            row * (int)RainbladeFlowerTuning.PetalVariantHeight,
            texture.Width,
            (int)RainbladeFlowerTuning.PetalVariantHeight
        );
        Vector2 scale = new(
            length / RainbladeFlowerTuning.PetalTextureLength,
            halfWidth / RainbladeFlowerTuning.PetalTextureHalfWidth
        );
        batch.Draw(
            texture,
            origin,
            source,
            Color.White * alpha,
            rotation,
            new Vector2(
                RainbladeFlowerTuning.PetalTextureRootX,
                RainbladeFlowerTuning.PetalTextureRootY
            ),
            scale,
            RainbladeFlowerTuning.PetalFlip[index]
                ? SpriteEffects.FlipVertically
                : SpriteEffects.None,
            0f
        );
    }

    private static void DrawCore(SpriteBatch batch, Vector2 center, Flower flower, bool glow)
    {
        if (
            !flower.CoreActive
            || flower.Age >= flower.BreakupAt + RainbladeFlowerTuning.CoreTailSeconds
        )
            return;
        float release = MathHelper.Clamp(
            (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.CoreTailSeconds,
            0f,
            1f
        );
        float reveal = MathHelper.Clamp(
            flower.Age / RainbladeFlowerTuning.CoreRevealSeconds,
            0f,
            1f
        );
        float factor = CoreDiamondFactor(release);
        float opacity = glow ? CoreFadeFactor(release) : factor;
        float sizeFactor = glow ? 1f + release * RainbladeFlowerTuning.CoreGlowRise : factor;
        Texture2D texture = ModContent
            .Request<Texture2D>(
                glow
                    ? "WeepForTheDeparted/Assets/Textures/RainbladeCoreGlow"
                    : "WeepForTheDeparted/Assets/Textures/RainbladeCore"
            )
            .Value;
        float size =
            flower.Diameter
            * RainbladeFlowerTuning.CoreRadiusScale
            * RainbladeFlowerTuning.CoreTextureDiameterScale
            * sizeFactor;
        batch.Draw(
            texture,
            center,
            null,
            Color.White * (reveal * opacity),
            0f,
            new Vector2(RainbladeFlowerTuning.CoreTextureSize / 2f),
            size / RainbladeFlowerTuning.CoreTextureSize,
            SpriteEffects.None,
            0f
        );
    }
}
