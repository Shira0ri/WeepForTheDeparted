using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// ScreenShaderData backing the Filters.Scene pass for the out-of-domain Beat 3 Sure-Hit
/// live sweeping red-preserving monochrome desaturation slice.
/// </summary>
public sealed class SureHitSectorShaderData : ScreenShaderData
{
    public SureHitSectorShaderData(Asset<Effect> shader, string passName)
        : base(shader, passName) { }

    public override void Apply()
    {
        Effect? effect = Shader;
        if (effect is not null)
        {
            BindMaskTextures(Main.instance.GraphicsDevice, effect);
            ApplySectorUniforms(effect);
            UseOpacity(SureHitSectorSystem.CurrentOpacity);
            UseGlobalOpacity(1f);
        }

        base.Apply();
    }

    private void BindMaskTextures(GraphicsDevice device, Effect effect)
    {
        Texture2D? rayLut = SureHitSectorSystem.PrepareRayLut(device);
        UseImage(rayLut!, 0, SamplerState.PointClamp);

        RenderTarget2D? bgSnapshot = SureHitSectorSystem.CurrentBgSnapshot;
        bool hasBg = bgSnapshot is not null;
        UseImage(bgSnapshot!, 1, SamplerState.PointClamp);

        Texture2D? occupancyTex = SureHitSectorSystem.PrepareOccupancyTexture(
            device,
            out Vector2 occOriginTile,
            out Vector2 occSizeTiles
        );
        bool hasOccupancy = occupancyTex is not null;
        UseImage(occupancyTex!, 2, SamplerState.PointClamp);

        effect.Parameters["uHasBgSnapshot"]?.SetValue(hasBg ? 1f : 0f);
        effect.Parameters["uHasOccupancy"]?.SetValue(hasOccupancy ? 1f : 0f);
        effect.Parameters["uOccupancyOriginTile"]?.SetValue(occOriginTile);
        effect.Parameters["uOccupancySizeTiles"]?.SetValue(occSizeTiles);
        effect.Parameters["uBgDiffMin"]?.SetValue(SureHitSectorTuning.BgDiffMin);
        effect.Parameters["uBgDiffMax"]?.SetValue(SureHitSectorTuning.BgDiffMax);
    }

    private static void ApplySectorUniforms(Effect effect)
    {
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Matrix viewMatrix = Main.GameViewMatrix.TransformationMatrix;
        Vector2 originWorld = SureHitSectorSystem.CurrentOrigin;
        var originPx = Vector2.Transform(originWorld - Main.screenPosition, viewMatrix);
        float centerAngle = SureHitSectorSystem.CurrentCenterAngle;
        float halfAngleRad = SureHitSectorSystem.CurrentHalfAngleRad;
        bool flippedY = Main.GameViewMatrix.Effects.HasFlag(SpriteEffects.FlipVertically);
        float featherWidth = MathF.Min(
            SureHitSectorTuning.EdgeFeatherWidth,
            SureHitSectorTuning.MaxFeatherRad / MathF.Max(halfAngleRad, 0.01f)
        );

        effect.Parameters["uScreenSize"]?.SetValue(screenSize);
        effect.Parameters["uOriginPx"]?.SetValue(originPx);
        effect.Parameters["uOriginWorldPx"]?.SetValue(originWorld);
        effect.Parameters["uZoom"]?.SetValue(Main.GameViewMatrix.Zoom);
        effect
            .Parameters["uAimDir"]
            ?.SetValue(new Vector2(MathF.Cos(centerAngle), MathF.Sin(centerAngle)));
        effect.Parameters["uFlipY"]?.SetValue(flippedY ? -1f : 1f);
        effect.Parameters["uHalfAngleRad"]?.SetValue(halfAngleRad);
        effect.Parameters["uMaxRangePx"]?.SetValue(WeepBalance.SureHitRangePx);
        effect.Parameters["uBleachStrength"]?.SetValue(SureHitSectorTuning.BleachStrength);
        effect.Parameters["uFeatherWidth"]?.SetValue(featherWidth);
        effect.Parameters["uInnerFadeFrac"]?.SetValue(SureHitSectorTuning.InnerFadeRadiusFrac);
        effect.Parameters["uOuterFadeStart"]?.SetValue(SureHitSectorTuning.OuterFadeStartFrac);
        effect
            .Parameters["uFallbackGrade"]
            ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
    }
}
