using System;
using System.Linq;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    internal static bool HasAnyDrawable() =>
        IsEnabled() && !Main.gameMenu && !Main.dedServ && Flowers.Any(CanPresent);

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (!IsEnabled() || Main.dedServ || Flowers.Count == 0)
            return;
        DrawAuraPass(batch, BlendState.Additive, AuraPass.BackGlow);
        DrawAuraPass(batch, BlendState.AlphaBlend, AuraPass.Ink);
        DrawPetalPass(batch, device, BlendState.AlphaBlend, false);
        DrawPetalPass(batch, device, BlendState.Additive, true);
        DrawPass(batch, BlendState.Additive, true, true);
        DrawAuraPass(batch, BlendState.Additive, AuraPass.FrontGlow);
        DrawPass(batch, BlendState.AlphaBlend, false, true);
    }

    private static void DrawPetalPass(
        SpriteBatch batch,
        GraphicsDevice device,
        BlendState blend,
        bool glow
    )
    {
        Effect? effect = ShaderLoader.RainbladePetalShader;
        Texture2D? noise = ChrysosShaderLoader.RiftNoise?.Value;
        if (noise == null)
            effect = null;
        batch.Begin(
            SpriteSortMode.Immediate,
            blend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            effect,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            foreach (Flower flower in Flowers.Where(CanPresent))
            {
                float reveal = MathHelper.Clamp(flower.Age / flower.RevealAt, 0f, 1f);
                float release = MathHelper.Clamp(
                    (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.PetalTailSeconds,
                    0f,
                    1f
                );
                if (effect != null && noise != null)
                {
                    ShaderLoader.ConfigureRainbladePetal(
                        effect,
                        1f - reveal,
                        release,
                        Main.GlobalTimeWrappedHourly,
                        glow
                    );
                    device.Textures[1] = noise;
                    device.SamplerStates[1] = SamplerState.LinearWrap;
                    effect.CurrentTechnique.Passes[0].Apply();
                }
                DrawFlower(batch, flower, glow, false);
            }
        }
        finally
        {
            batch.End();
            device.Textures[1] = null;
            device.SamplerStates[1] = SamplerState.LinearClamp;
        }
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
        if (coreOnly)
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
            Vector2 origin = center + axis * radius * ReleaseDistance(release);
            float length =
                radius * BloomScale(reveal, hold) * RainbladeFlowerTuning.PetalLengths[i];
            float width =
                radius
                * RainbladeFlowerTuning.PetalWidthScale
                * RainbladeFlowerTuning.PetalWidths[i]
                * BloomScale(reveal, hold);
            DrawPetal(
                batch,
                texture,
                origin,
                axis.ToRotation() - RainbladeFlowerTuning.SettleRadians * hold,
                length,
                width,
                1f,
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

    private static Vector2 TendrilPoint(
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        int index
    )
    {
        float s = (float)index / RainbladeFlowerTuning.TendrilSegments;
        float distance = MathHelper.Lerp(
            TendrilRoot(u),
            strand.Reach
                * (
                    RainbladeFlowerTuning.TendrilExpand
                    + RainbladeFlowerTuning.TendrilExpandRise * u
                ),
            s
        );
        float side =
            (
                strand.Kinks[index]
                + MathF.Sin(
                    u * RainbladeFlowerTuning.TendrilTremorSpeed
                        + index * RainbladeFlowerTuning.TendrilTremorStep
                ) * RainbladeFlowerTuning.TendrilTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        Vector2 axis = strand.Angle.ToRotationVector2();
        return center + (axis * distance + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    private static Vector2 TendrilForkPoint(
        Vector2 root,
        float radius,
        float u,
        AuraStrand strand,
        int index
    )
    {
        float s = (float)index / RainbladeFlowerTuning.TendrilForkSegments;
        Vector2 axis = (strand.Angle + strand.ForkAngleOffset).ToRotationVector2();
        float side =
            (
                strand.ForkKinks[index]
                + MathF.Sin(
                    u * RainbladeFlowerTuning.TendrilTremorSpeed
                        + index * RainbladeFlowerTuning.TendrilTremorStep
                ) * RainbladeFlowerTuning.TendrilTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        return root + (axis * strand.ForkLength * s + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    private static bool TendrilSegmentVisible(float u, AuraStrand strand, int index)
    {
        float s = (float)index / RainbladeFlowerTuning.TendrilSegments;
        float erosion = MathHelper.Clamp(
            (u - RainbladeFlowerTuning.TendrilErosionStart)
                / (
                    RainbladeFlowerTuning.TendrilErosionEnd
                    - RainbladeFlowerTuning.TendrilErosionStart
                ),
            0f,
            1f
        );
        return erosion <= strand.Erosion[index] + RainbladeFlowerTuning.ErosionPositionBias * s;
    }

    private static void DrawTendril(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        AuraPass pass
    )
    {
        DrawTendrilLayer(batch, center, radius, u, strand, pass, false);
        if (pass == AuraPass.Ink)
            DrawTendrilLayer(batch, center, radius, u, strand, pass, true);
    }

    private static void DrawTendrilLayer(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        AuraPass pass,
        bool core
    )
    {
        for (int i = 0; i < RainbladeFlowerTuning.TendrilSegments; i++)
        {
            if (!TendrilSegmentVisible(u, strand, i))
                continue;
            float s = (float)i / RainbladeFlowerTuning.TendrilSegments;
            float width = radius * strand.Width * (1f - RainbladeFlowerTuning.TendrilTipTaper * s);
            DrawTendrilLine(
                batch,
                TendrilPoint(center, radius, u, strand, i),
                TendrilPoint(center, radius, u, strand, i + 1),
                width,
                u,
                pass,
                core
            );
            if (i == strand.ForkSegment)
                DrawTendrilFork(batch, center, radius, u, strand, width, pass, core);
        }
    }

    private static void DrawTendrilFork(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        float width,
        AuraPass pass,
        bool core
    )
    {
        Vector2 root = TendrilPoint(center, radius, u, strand, strand.ForkSegment);
        for (int i = 0; i < RainbladeFlowerTuning.TendrilForkSegments; i++)
        {
            float s = (float)i / RainbladeFlowerTuning.TendrilForkSegments;
            DrawTendrilLine(
                batch,
                TendrilForkPoint(root, radius, u, strand, i),
                TendrilForkPoint(root, radius, u, strand, i + 1),
                width
                    * RainbladeFlowerTuning.ForkWidth
                    * (1f - RainbladeFlowerTuning.TendrilTipTaper * s),
                u,
                pass,
                core
            );
        }
    }

    private static void DrawTendrilLine(
        SpriteBatch batch,
        Vector2 start,
        Vector2 end,
        float width,
        float u,
        AuraPass pass,
        bool core
    )
    {
        float fade = 1f - Smooth(RainbladeFlowerTuning.TendrilFadeStart, 1f, u);
        Color color = RainbladeFlowerTuning.AuraRim;
        float scale = RainbladeFlowerTuning.RimWidth;
        if (pass == AuraPass.BackGlow)
        {
            color = RainbladeFlowerTuning.AuraBloom * RainbladeFlowerTuning.BloomOpacity;
            scale = RainbladeFlowerTuning.BloomWidth;
        }
        else if (core)
        {
            color =
                RainbladeFlowerTuning.AuraInk
                * (
                    RainbladeFlowerTuning.InkOpacity
                    * (1f - Smooth(RainbladeFlowerTuning.InkFadeStart, 1f, u))
                );
            scale = RainbladeFlowerTuning.InkWidth;
        }
        Weep2DPrimitives.DrawLine(batch, start, end, color * fade, width * scale);
    }
}
