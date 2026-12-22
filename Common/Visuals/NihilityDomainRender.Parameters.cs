using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class NihilityDomainRender
{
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
