using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class BloodBlossomNeedle
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || trailPoints.Count < 2)
            return false;

        float lifeFade = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        if (lifeFade <= 0.01f)
            return false;

        Effect? fx = ShaderLoader.BloodBlossomNeedleShader;
        if (
            fx is { IsDisposed: false }
            && WeepRenderScope.TryGetLoaded(ChrysosShaderLoader.NoiseSoft01, out Texture2D? noise)
        )
        {
            DrawShaderRibbon(fx, noise, lifeFade);
        }
        else
        {
            DrawFallbackNeedle(lifeFade);
        }

        return false;
    }

    private VertexPositionColorTexture[] ribbonScratch = Array.Empty<VertexPositionColorTexture>();

    private void DrawShaderRibbon(Effect fx, Texture2D noise, float lifeFade)
    {
        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uSeed"]?.SetValue(shaderSeed);
        fx.Parameters["uIntensity"]?.SetValue(1.15f);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);

        int vertCount = BuildRibbonVertices(lifeFade);
        int primCount = vertCount - 2;
        using var techniqueScope = new ChrysosEffectTechniqueScope(fx);

        if (fx.Techniques["Technique1"] is { } baseTech)
        {
            fx.CurrentTechnique = baseTech;
            scope.Device.BlendState = BlendState.AlphaBlend;
            foreach (EffectPass pass in baseTech.Passes)
            {
                pass.Apply();
                scope.Device.DrawUserPrimitives(
                    PrimitiveType.TriangleStrip,
                    ribbonScratch,
                    0,
                    primCount
                );
            }
        }

        if (fx.Techniques["EmissiveTech"] is { } emissiveTech)
        {
            fx.CurrentTechnique = emissiveTech;
            scope.Device.BlendState = ChrysosRenderState.PremultipliedAdditive;
            foreach (EffectPass pass in emissiveTech.Passes)
            {
                pass.Apply();
                scope.Device.DrawUserPrimitives(
                    PrimitiveType.TriangleStrip,
                    ribbonScratch,
                    0,
                    primCount
                );
            }
        }
    }

    private void DrawFallbackNeedle(float lifeFade)
    {
        if (TextureAssets.MagicPixel is not { IsLoaded: true, Value: { IsDisposed: false } pixel })
            return;
        Vector2 drawPos = Projectile.Center - Main.screenPosition;
        var needleSize = new Vector2(28f, 3f);
        Color col = new Color(255, 230, 240) * lifeFade;
        Color glow = new Color(238, 26, 56) * (0.9f * lifeFade);

        Main.spriteBatch.Draw(
            pixel,
            drawPos,
            new Rectangle(0, 0, 1, 1),
            glow,
            Projectile.rotation,
            new Vector2(0.5f, 0.5f),
            needleSize + new Vector2(6f, 3f),
            SpriteEffects.None,
            0f
        );
        Main.spriteBatch.Draw(
            pixel,
            drawPos,
            new Rectangle(0, 0, 1, 1),
            col,
            Projectile.rotation,
            new Vector2(0.5f, 0.5f),
            needleSize,
            SpriteEffects.None,
            0f
        );
    }

    private int BuildRibbonVertices(float lifeFade)
    {
        int count = trailPoints.Count;
        // Extend the needle tip slightly ahead of Projectile.Center along velocity/rotation
        Vector2 headDir = Projectile.rotation.ToRotationVector2();
        Vector2 tipPos = trailPoints[0] + headDir * 16f;

        int totalNodes = count + 1;
        int vertCount = totalNodes * 2;
        if (ribbonScratch.Length < vertCount)
            ribbonScratch = new VertexPositionColorTexture[vertCount];
        var vertColor = new Color(255, 255, 255, (int)(lifeFade * 255f));

        for (int i = 0; i < totalNodes; i++)
        {
            // Index 0 = tail, totalNodes - 1 = tip
            float u = i / (float)(totalNodes - 1);
            Vector2 pos = i == totalNodes - 1 ? tipPos : trailPoints[count - 1 - i];

            Vector2 tangent;
            if (i == totalNodes - 1)
            {
                tangent = headDir;
            }
            else if (i == 0)
            {
                Vector2 nextPos = i + 1 == totalNodes - 1 ? tipPos : trailPoints[count - 2];
                tangent = (nextPos - pos).SafeNormalize(headDir);
            }
            else
            {
                Vector2 prevPos = trailPoints[count - i];
                Vector2 nextPos = i + 1 == totalNodes - 1 ? tipPos : trailPoints[count - 2 - i];
                tangent = (nextPos - prevPos).SafeNormalize(headDir);
            }

            var normal = new Vector2(-tangent.Y, tangent.X);
            float halfWidth = MathHelper.Lerp(8f, 13f, MathF.Sin(u * MathHelper.Pi * 0.85f));

            ribbonScratch[i * 2] = new VertexPositionColorTexture(
                new Vector3(pos - normal * halfWidth, 0f),
                vertColor,
                new Vector2(u, 0f)
            );
            ribbonScratch[i * 2 + 1] = new VertexPositionColorTexture(
                new Vector3(pos + normal * halfWidth, 0f),
                vertColor,
                new Vector2(u, 1f)
            );
        }

        return vertCount;
    }
}
