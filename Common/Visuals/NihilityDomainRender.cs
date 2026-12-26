using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>Client world render passes for the giant Black Hole domain background.</summary>
public static partial class NihilityDomainRender
{
    private const string BeforeOwner = "Weep.BlackHoleSky.Ray.BeforeTiles";
    private const string OverOwner = "Weep.BlackHoleSky.Ray.OverTiles";
    private static RenderTarget2D? beforeTarget;
    private static RenderTarget2D? overTarget;
    private static bool beforeValid;
    private static bool overValid;
    private static bool preRendering;

    internal static void PreDraw(GameTime time)
    {
        PostDraw(time);
        if (
            Main.dedServ
            || Main.gameMenu
            || Main.spriteBatch is not { IsDisposed: false } sb
            || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
            || gd.IsDisposed
        )
            return;
        RenderTargetBinding[] previous = gd.GetRenderTargets();
        if (ChrysosRenderState.HasDiscardTarget(previous))
            return;
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            gd,
            restoreScissorRectangle: true,
            restoreRenderTargets: true
        );
        preRendering = true;
        try
        {
            DrawBeforeTiles(sb, gd);
            DrawNPCsOverTiles(sb, gd);
        }
        finally
        {
            preRendering = false;
            if (!gd.IsDisposed)
                ChrysosRenderState.JanitorAfterPrimitives(gd);
        }
    }

    internal static void PostDraw(GameTime time) => beforeValid = overValid = false;

    internal static void ReleaseTargets()
    {
        beforeValid = overValid = false;
        beforeTarget = overTarget = null;
        ChrysosRenderTargetPool.Release(BeforeOwner);
        ChrysosRenderTargetPool.Release(OverOwner);
    }

    internal static void DrawBeforeTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice) =>
        DrawDomainRevealLayer(
            spriteBatch,
            foregroundWaterAlpha: 0f,
            drawSkyStars: true,
            drawReflectedStars: false
        );

    internal static void DrawForegroundWater(SpriteBatch spriteBatch)
    {
        if (NihilityDomainSystem.WorldDarkenAmount >= 0.995f)
            return;
        DrawDomainRevealLayer(
            spriteBatch,
            foregroundWaterAlpha: NihilityDomainVisualTuning.ForegroundWaterOpacity,
            drawSkyStars: false,
            drawReflectedStars: true
        );
    }

    private static void DrawDomainRevealLayer(
        SpriteBatch spriteBatch,
        float foregroundWaterAlpha,
        bool drawSkyStars,
        bool drawReflectedStars
    )
    {
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        if (
            Main.dedServ
            || (
                !held
                && (
                    !NihilityDomainSystem.IsDomainActive
                    || NihilityDomainSystem.DomainIntensity
                        <= NihilityDomainVisualTuning.VisibilityThreshold
                )
            )
        )
            return;
        var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
        if (screenSize.X <= 0f || screenSize.Y <= 0f)
            return;
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        bool revealActive = held
            ? ScreenBreakFinisherSystem.HeldPartialDomain
            : NihilityDomainSystem.DomainRevealActive
                || NihilityDomainSystem.DomainClosingActive
                || NihilityDomainSystem.IsPartialDomain;
        var (revealUV, revealRadiusNorm) = NihilityDomainSystem.ProjectMask(
            held
                ? ScreenBreakFinisherSystem.HeldDomainOrigin
                : NihilityDomainSystem.DomainRevealOrigin,
            held
                ? ScreenBreakFinisherSystem.HeldDomainRadius
                : NihilityDomainSystem.DomainRevealRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        DrawDomainVoidLayer(
            spriteBatch,
            screenSize,
            matrix,
            held ? 1f : NihilityDomainSystem.DomainIntensity,
            revealUV,
            revealRadiusNorm,
            revealActive,
            foregroundWaterAlpha,
            drawSkyStars,
            drawReflectedStars,
            overTiles: false
        );
    }

    internal static void DrawNPCsOverTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        if (Main.dedServ || (!held && NihilityDomainSystem.WorldDarkenAmount <= 0.005f))
            return;
        var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
        if (screenSize.X <= 0f || screenSize.Y <= 0f)
            return;
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        bool ultWaveActive = held
            ? ScreenBreakFinisherSystem.HeldPartialDomain
            : NihilityDomainSystem.IsPartialDomain
                || (
                    NihilityDomainSystem.UltWaveActive
                    && NihilityDomainSystem.UltWaveProgress < 0.98f
                )
                || NihilityDomainSystem.UltWaveClosingActive;
        var (ultUV, ultRadiusNorm) = NihilityDomainSystem.ProjectMask(
            held ? ScreenBreakFinisherSystem.HeldWaveOrigin : NihilityDomainSystem.UltWaveOrigin,
            held ? ScreenBreakFinisherSystem.HeldWaveRadius : NihilityDomainSystem.UltWaveRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        DrawDomainVoidLayer(
            spriteBatch,
            screenSize,
            matrix,
            held ? 1f : NihilityDomainSystem.WorldDarkenAmount,
            ultUV,
            ultRadiusNorm,
            ultWaveActive,
            foregroundWaterAlpha: 0f,
            drawSkyStars: true,
            drawReflectedStars: true,
            overTiles: true
        );
        if (!preRendering)
            NaughtWaterReflectionSystem.CompositeAfterTerrain();
    }

    private static void DrawDomainVoidLayer(
        SpriteBatch spriteBatch,
        Vector2 screenSize,
        Matrix matrix,
        float opacity,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        float foregroundWaterAlpha,
        bool drawSkyStars,
        bool drawReflectedStars,
        bool overTiles
    )
    {
        var audience = AudienceMask(Main.screenPosition, screenSize, matrix);
        float horizonY = NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            screenSize,
            matrix
        );

        Effect? shader = ShaderLoader.BlackHoleSkyShader;
        if (shader is { IsDisposed: false })
            DrawBlackHolePipeline(
                spriteBatch,
                shader,
                screenSize,
                opacity,
                horizonY,
                foregroundWaterAlpha,
                rippleCenter,
                rippleRadius,
                rippleActive,
                audience,
                overTiles
            );

        if (preRendering || (!drawSkyStars && !drawReflectedStars))
            return;
        if (spriteBatch is not { IsDisposed: false })
            return;

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.LinearClamp,
            transform: Matrix.Identity
        );
        if (!scope.IsValid)
            return;
        DomainStarSystem.Draw(
            spriteBatch,
            screenSize,
            opacity,
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience,
            horizonY,
            drawSkyStars,
            drawReflectedStars
        );
    }

    private static (Vector2 Center, float Radius)? AudienceMask(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    )
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return null;
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        Vector2 origin = held
            ? ScreenBreakFinisherSystem.HeldDomainOrigin
            : NihilityDomainSystem.DomainRevealOrigin;
        float radius = held
            ? ScreenBreakFinisherSystem.HeldAudienceRadius
            : NihilityDomainSystem.ActiveAudienceMaxRadius;
        return NihilityDomainSystem.ProjectMask(origin, radius, screenPosition, screenSize, matrix);
    }

    private static void DrawBlackHolePipeline(
        SpriteBatch sb,
        Effect shader,
        Vector2 screenSize,
        float opacity,
        float horizonY,
        float foregroundWaterAlpha,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        (Vector2 Center, float Radius)? audience,
        bool overTiles
    )
    {
        using var techniqueScope = new ChrysosEffectTechniqueScope(shader);
        ConfigureBlackHoleParams(
            shader,
            screenSize,
            opacity,
            horizonY,
            foregroundWaterAlpha,
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience
        );
        Texture2D? canvas = ChrysosShaderLoader.NoiseSoft01?.Value
            ?? TextureAssets.MagicPixel?.Value;
        if (canvas is not { IsDisposed: false })
            return;
        if (preRendering)
        {
            PreRenderRay(sb, shader, canvas, screenSize, overTiles);
            return;
        }
        if (foregroundWaterAlpha > 0f && beforeValid)
        {
            EffectTechnique? waterTech = shader.Techniques["ForegroundWaterTech"];
            if (waterTech is not null)
            {
                shader.CurrentTechnique = waterTech;
                if (TryDrawRaymarchedSky(sb, screenSize, overTiles: false, shader))
                    return;
            }
        }
        if (foregroundWaterAlpha > 0f || !TryDrawRaymarchedSky(sb, screenSize, overTiles))
        {
            EffectTechnique? mainTech = shader.Techniques["Technique1"];
            if (mainTech is null)
                return;
            shader.CurrentTechnique = mainTech;
            DrawFullscreenPass(sb, shader, canvas, (int)screenSize.X, (int)screenSize.Y);
        }
    }

    internal static Point ComputeRaymarchTargetSize(
        int screenWidth,
        int screenHeight,
        DomainVfxQuality quality
    )
    {
        float scale = quality switch
        {
            DomainVfxQuality.Full => 1f,
            DomainVfxQuality.Reduced => 0.75f,
            _ => 0.5f,
        };
        int width = Math.Max(1, (int)MathF.Round(screenWidth * scale));
        int height = Math.Max(1, (int)MathF.Round(screenHeight * scale));
        return new Point(width, height);
    }

    private static Point RaySize(Vector2 screenSize)
    {
        DomainVfxQuality quality = WeepClientConfig.Instance?.DomainVfxQuality
            ?? DomainVfxQuality.Full;
        return ComputeRaymarchTargetSize((int)screenSize.X, (int)screenSize.Y, quality);
    }

    private static void PreRenderRay(
        SpriteBatch sb,
        Effect shader,
        Texture2D canvas,
        Vector2 screenSize,
        bool overTiles
    )
    {
        Point raySize = RaySize(screenSize);
        RenderTarget2D? target = ChrysosRenderTargetPool
            .Request(
                overTiles ? OverOwner : BeforeOwner,
                raySize.X,
                raySize.Y,
                usage: RenderTargetUsage.PreserveContents
            )
            .Target;
        if (
            target is not { IsDisposed: false }
            || sb is not { IsDisposed: false }
            || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
            || gd.IsDisposed
        )
            return;
        gd.SetRenderTarget(target);
        gd.Clear(Color.Transparent);
        EffectTechnique? mainTech = shader.Techniques["Technique1"];
        if (mainTech is null)
            return;
        shader.CurrentTechnique = mainTech;
        bool drew = DrawFullscreenPass(sb, shader, canvas, raySize.X, raySize.Y);
        if (overTiles)
        {
            overTarget = target;
            overValid = drew;
        }
        else
        {
            beforeTarget = target;
            beforeValid = drew;
        }
    }

    private static bool TryDrawRaymarchedSky(
        SpriteBatch sb,
        Vector2 screenSize,
        bool overTiles,
        Effect? shader = null
    )
    {
        RenderTarget2D? rayTarget = overTiles ? overTarget : beforeTarget;
        Point raySize = RaySize(screenSize);
        if (
            !(overTiles ? overValid : beforeValid)
            || rayTarget is null
            || rayTarget.IsDisposed
            || rayTarget.IsContentLost
            || rayTarget.Width != raySize.X
            || rayTarget.Height != raySize.Y
        )
            return false;

        if (
            sb is not { IsDisposed: false }
            || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
            || gd.IsDisposed
        )
            return false;

        var auxiliaryState = ChrysosGraphicsDeviceScope.CaptureTextureSlots(gd);
        try
        {
            using var scope = WeepSpriteBatchScope.Begin(
                sb,
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                ChrysosRenderState.GetCompositeSampler(),
                shader,
                Matrix.Identity
            );
            if (!scope.IsValid)
                return false;

            if (shader != null)
                BindBreakMask();
            sb.Draw(
                rayTarget,
                new Rectangle(0, 0, (int)screenSize.X, (int)screenSize.Y),
                Color.White
            );
        }
        finally
        {
            if (!gd.IsDisposed)
                auxiliaryState.Restore(gd, 1, 2, 3);
        }
        return true;
    }

    private static bool DrawFullscreenPass(
        SpriteBatch sb,
        Effect shader,
        Texture2D canvas,
        int width,
        int height
    )
    {
        if (
            sb is not { IsDisposed: false }
            || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
            || gd.IsDisposed
        )
            return false;

        var auxiliaryState = ChrysosGraphicsDeviceScope.CaptureTextureSlots(gd);
        try
        {
            using var scope = WeepSpriteBatchScope.Begin(
                sb,
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearWrap,
                shader,
                Matrix.Identity
            );
            if (!scope.IsValid)
                return false;

            BindBreakMask();
            sb.Draw(canvas, new Rectangle(0, 0, width, height), Color.White);
            return true;
        }
        finally
        {
            if (!gd.IsDisposed)
                auxiliaryState.Restore(gd, 1, 2, 3);
        }
    }

    private static void BindBreakMask()
    {
        if (
            !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? device)
            || device.IsDisposed
        )
            return;
        Texture2D? breakMask = ScreenBreakFinisherSystem.DomainBreakMask;
        device.Textures[1] = breakMask is { IsDisposed: false } ? breakMask : null;
        device.SamplerStates[1] = SamplerState.LinearClamp;
        NaughtWaterReflectionSystem.BindWaterTextures();
    }
}
