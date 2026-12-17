using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// ScreenShaderData backing the Filters.Scene pass for the out-of-domain Beat 3 Sure-Hit
/// red-preserving monochrome desaturation slice.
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
            GraphicsDevice device = Main.instance.GraphicsDevice;
            Texture2D? rayLut = SureHitSectorSystem.PrepareRayLut(device);
            if (rayLut is not null)
                UseImage(rayLut, 0, SamplerState.PointClamp);

            Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
            Matrix viewMatrix = Main.GameViewMatrix.TransformationMatrix;
            var originPx = Vector2.Transform(
                SureHitSectorSystem.CurrentOrigin - Main.screenPosition,
                viewMatrix
            );
            float aimAngle = SureHitSectorSystem.CurrentAimAngle;
            bool flippedY = Main.GameViewMatrix.Effects.HasFlag(SpriteEffects.FlipVertically);

            effect.Parameters["uScreenSize"]?.SetValue(screenSize);
            effect.Parameters["uOriginPx"]?.SetValue(originPx);
            effect.Parameters["uZoom"]?.SetValue(Main.GameViewMatrix.Zoom);
            effect
                .Parameters["uAimDir"]
                ?.SetValue(new Vector2(MathF.Cos(aimAngle), MathF.Sin(aimAngle)));
            effect.Parameters["uFlipY"]?.SetValue(flippedY ? -1f : 1f);
            effect.Parameters["uHalfAngleRad"]?.SetValue(WeepBalance.SureHitConeHalfAngleRad);
            effect.Parameters["uMaxRangePx"]?.SetValue(WeepBalance.SureHitRangePx);
            effect.Parameters["uBleachStrength"]?.SetValue(SureHitSectorTuning.BleachStrength);
            effect.Parameters["uFeatherWidth"]?.SetValue(SureHitSectorTuning.EdgeFeatherWidth);
            effect.Parameters["uInnerFadeFrac"]?.SetValue(SureHitSectorTuning.InnerFadeRadiusFrac);
            effect.Parameters["uOuterFadeStart"]?.SetValue(SureHitSectorTuning.OuterFadeStartFrac);
            effect
                .Parameters["uFallbackGrade"]
                ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);

            UseOpacity(SureHitSectorSystem.CurrentOpacity);
            UseGlobalOpacity(1f);
        }

        base.Apply();
    }
}
