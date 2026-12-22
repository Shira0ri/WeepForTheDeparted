using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>Client world render passes for the giant Black Hole domain background.</summary>
public static class NihilityDomainRender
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
            || Main.graphics?.GraphicsDevice is not { IsDisposed: false } gd
        )
            return;
        RenderTargetBinding[] previous = gd.GetRenderTargets();
        if (
            System.Array.Exists(previous, static binding =>
                binding.RenderTarget
                    is RenderTarget2D { RenderTargetUsage: RenderTargetUsage.DiscardContents }
                        or RenderTargetCube { RenderTargetUsage: RenderTargetUsage.DiscardContents }
            )
        )
            return;
        Viewport previousViewport = gd.Viewport;
        Rectangle previousScissor = gd.ScissorRectangle;
        preRendering = true;
        try
        {
            DrawBeforeTiles(Main.spriteBatch, gd);
            DrawNPCsOverTiles(Main.spriteBatch, gd);
        }
        finally
        {
            preRendering = false;
            ChrysosRenderState.RestoreRenderTargetsIfChanged(gd, previous);
            gd.Viewport = previousViewport;
            gd.ScissorRectangle = previousScissor;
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
        if (shader != null)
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

        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        try
        {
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
        finally
        {
            spriteBatch.End();
        }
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
        Texture2D canvas = ChrysosShaderLoader.DomainPlasmaPack?.Value
            ?? TextureAssets.MagicPixel.Value;
        if (preRendering)
        {
            PreRenderRay(sb, shader, canvas, screenSize, overTiles);
            return;
        }
        if (foregroundWaterAlpha > 0f && beforeValid)
        {
            shader.CurrentTechnique = shader.Techniques["ForegroundWaterTech"];
            if (TryDrawRaymarchedSky(sb, screenSize, overTiles: false, shader))
                return;
        }
        if (foregroundWaterAlpha > 0f || !TryDrawRaymarchedSky(sb, screenSize, overTiles))
        {
            shader.CurrentTechnique = shader.Techniques["Technique1"];
            DrawFullscreenPass(sb, shader, canvas, (int)screenSize.X, (int)screenSize.Y);
            return;
        }
        shader.CurrentTechnique = shader.Techniques["AccentsTech"];
        DrawFullscreenPass(sb, shader, canvas, (int)screenSize.X, (int)screenSize.Y);
    }

    private static (int Width, int Height) RaySize(Vector2 screenSize)
    {
        float scale = ChrysosBlackHoleLensingSystem.GetRaymarchScale();
        return (
            System.Math.Max(1, (int)(screenSize.X * scale)),
            System.Math.Max(1, (int)(screenSize.Y * scale))
        );
    }

    private static void PreRenderRay(
        SpriteBatch sb,
        Effect shader,
        Texture2D canvas,
        Vector2 screenSize,
        bool overTiles
    )
    {
        var (rayW, rayH) = RaySize(screenSize);
        RenderTarget2D? target = ChrysosRenderTargetPool
            .Request(
                overTiles ? OverOwner : BeforeOwner,
                rayW,
                rayH,
                usage: RenderTargetUsage.PreserveContents
            )
            .Target;
        if (target is null)
            return;
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        gd.SetRenderTarget(target);
        gd.Clear(Color.Transparent);
        shader.CurrentTechnique = shader.Techniques["RaymarchTech"];
        DrawFullscreenPass(sb, shader, canvas, rayW, rayH);
        if (overTiles)
        {
            overTarget = target;
            overValid = true;
        }
        else
        {
            beforeTarget = target;
            beforeValid = true;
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
        var (rayW, rayH) = RaySize(screenSize);
        if (
            !(overTiles ? overValid : beforeValid)
            || rayTarget is null
            || rayTarget.IsDisposed
            || rayTarget.Width != rayW
            || rayTarget.Height != rayH
        )
            return false;

        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            ChrysosBlackHoleLensingSystem.GetCompositeSampler(),
            DepthStencilState.None,
            RasterizerState.CullNone,
            shader,
            Matrix.Identity
        );
        try
        {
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
            sb.End();
            ClearBreakMask();
        }
        return true;
    }

    private static void DrawFullscreenPass(
        SpriteBatch sb,
        Effect shader,
        Texture2D canvas,
        int width,
        int height
    )
    {
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearWrap,
            DepthStencilState.None,
            RasterizerState.CullNone,
            shader,
            Matrix.Identity
        );
        try
        {
            BindBreakMask();
            sb.Draw(canvas, new Rectangle(0, 0, width, height), Color.White);
        }
        finally
        {
            sb.End();
            ClearBreakMask();
        }
    }

    private static void BindBreakMask()
    {
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        device.Textures[1] = ScreenBreakFinisherSystem.DomainBreakMask;
        device.SamplerStates[1] = SamplerState.LinearClamp;
        NaughtWaterReflectionSystem.BindWaterTextures();
    }

    private static void ClearBreakMask()
    {
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        NaughtWaterReflectionSystem.ClearWaterTextures();
        device.Textures[1] = null;
        device.SamplerStates[1] = SamplerState.LinearClamp;
    }

    private static void ConfigureBlackHoleParams(
        Effect shader,
        Vector2 screenSize,
        float opacity,
        float horizonY,
        float foregroundWaterAlpha,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        (Vector2 Center, float Radius)? audience
    )
    {
        NaughtWaterReflectionSystem.BindWakeState(shader);
        var (splitLine, splitParams) = ScreenBreakFinisherSystem.GetDomainSplit(screenSize);
        shader.Parameters["uSplitLine"]?.SetValue(splitLine);
        shader.Parameters["uSplitParams"]?.SetValue(splitParams);
        shader
            .Parameters["uBreakParams"]
            ?.SetValue(ScreenBreakFinisherSystem.GetDomainBreakWeights());
        shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
        shader.Parameters["uResolution"]?.SetValue(screenSize);
        shader
            .Parameters["uCenter"]
            ?.SetValue(new Vector2(NihilityDomainVisualTuning.BlackHoleCenter.X, horizonY));
        shader.Parameters["uHorizonY"]?.SetValue(horizonY);
        shader.Parameters["uHorizonShape"]?.SetValue(NihilityDomainVisualTuning.HorizonShape);
        shader.Parameters["uWaterSurface"]?.SetValue(NihilityDomainVisualTuning.WaterSurface);
        shader.Parameters["uWaterUndulation"]?.SetValue(NihilityDomainVisualTuning.WaterUndulation);
        shader.Parameters["uWaterRipple"]?.SetValue(NihilityDomainVisualTuning.WaterRipple);
        shader.Parameters["uForegroundWaterAlpha"]?.SetValue(foregroundWaterAlpha);
        shader.Parameters["uDiskShape"]?.SetValue(NihilityDomainVisualTuning.DiskShape);
        shader.Parameters["uCrimson"]?.SetValue(NihilityDomainVisualTuning.Crimson);
        shader.Parameters["uAccentShare"]?.SetValue(NihilityDomainVisualTuning.AccentShare);
        shader.Parameters["uDiskOcclusion"]?.SetValue(NihilityDomainVisualTuning.DiskOcclusion);
        shader.Parameters["uOpacity"]?.SetValue(opacity);
        shader
            .Parameters["uFallbackGrade"]
            ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
        shader.Parameters["uAudienceActive"]?.SetValue(audience.HasValue ? 1f : 0f);
        shader.Parameters["uAudienceCenter"]?.SetValue(audience?.Center ?? Vector2.Zero);
        shader.Parameters["uAudienceRadius"]?.SetValue(audience?.Radius ?? 0f);
        shader.Parameters["uRippleCenter"]?.SetValue(rippleCenter);
        shader.Parameters["uRippleRadius"]?.SetValue(rippleRadius);
        shader.Parameters["uRippleActive"]?.SetValue(rippleActive ? 1.0f : 0.0f);
        shader.Parameters["uPurpleResonance"]?.SetValue(0f);
        shader.Parameters["uResWaveActive"]?.SetValue(0f);
        UltWaterImpulse.BindToShader(shader, screenSize, Main.GameViewMatrix.TransformationMatrix);
    }
}
