using System;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    internal readonly record struct FlowerState(
        bool Active,
        float PetalScale,
        float PetalAlpha,
        float ErodeFront,
        float BurnFade,
        float CurlRadians,
        float DiamondScaleX,
        float DiamondScaleY,
        float DiamondAlpha,
        float PopFlash,
        float HaloAlpha,
        float LightningPhase,
        float TendrilPhase
    );

    internal static float NormalizedTick(float age, float totalDuration)
    {
        if (!float.IsFinite(age) || !float.IsFinite(totalDuration) || totalDuration <= 0f)
            return RainbladeFlowerTuning.TotalTicks + 1f;
        return age / totalDuration * RainbladeFlowerTuning.TotalTicks;
    }

    internal static FlowerState EvaluateTimelineAtAge(float age, float totalDuration) =>
        EvaluateTimeline(NormalizedTick(age, totalDuration));

    internal static FlowerState EvaluateTimeline(float tick)
    {
        if (!float.IsFinite(tick) || tick < 0f || tick > RainbladeFlowerTuning.TotalTicks)
            return default;

        float petalGrowEnd = RainbladeFlowerTuning.PetalGrowEndTick;
        float petalFadeStart = RainbladeFlowerTuning.PetalFadeStartTick;
        float halfGone = RainbladeFlowerTuning.PetalHalfGoneTick;
        float diamondEnd = RainbladeFlowerTuning.DiamondEndTick;
        float total = RainbladeFlowerTuning.TotalTicks;

        float petalScale;
        if (tick <= petalGrowEnd)
        {
            float gt = tick / petalGrowEnd;
            petalScale =
                RainbladeFlowerTuning.PetalStartScale
                + (1f - RainbladeFlowerTuning.PetalStartScale) * EaseOutQuart(gt);
        }
        else
        {
            float dt = (tick - petalGrowEnd) / (total - petalGrowEnd);
            petalScale = 1f + RainbladeFlowerTuning.PetalDriftScale * dt;
        }

        float fadeIn = MathHelper.Clamp(tick / RainbladeFlowerTuning.PetalFadeInTicks, 0f, 1f);
        float fadeOutSpan = total - RainbladeFlowerTuning.PetalAlphaFadeStartTick;
        float fadeOut =
            1f
            - MathHelper.Clamp(
                (tick - RainbladeFlowerTuning.PetalAlphaFadeStartTick) / fadeOutSpan,
                0f,
                1f
            );
        float petalAlpha = fadeIn * fadeOut;

        float erodeFront;
        if (tick <= petalFadeStart)
            erodeFront = RainbladeFlowerTuning.ErodeIdleFront;
        else if (tick <= halfGone)
            erodeFront = MathHelper.Lerp(
                RainbladeFlowerTuning.ErodeOpenStart,
                RainbladeFlowerTuning.ErodeHalfGoneFront,
                (tick - petalFadeStart) / (halfGone - petalFadeStart)
            );
        else
            erodeFront = MathHelper.Lerp(
                RainbladeFlowerTuning.ErodeHalfGoneFront,
                RainbladeFlowerTuning.ErodeEndFront,
                (tick - halfGone) / (total - halfGone)
            );

        float burnFade = MathHelper.Clamp(
            (tick - petalFadeStart) / RainbladeFlowerTuning.PetalBurnRampTicks,
            0f,
            1f
        );
        float curlDeg =
            RainbladeFlowerTuning.PetalCurlEarlyDegrees
                * EaseOutCubic(MathHelper.Clamp(tick / petalGrowEnd, 0f, 1f))
            + RainbladeFlowerTuning.PetalCurlLateDegrees
                * MathHelper.Clamp((tick - petalGrowEnd) / (total - petalGrowEnd), 0f, 1f);

        (float dSx, float dSy, float dAlpha, float popFlash) = EvaluateDiamond(tick);

        float haloIn = MathHelper.Clamp(tick / RainbladeFlowerTuning.HaloFadeInTicks, 0f, 1f);
        float haloOut =
            1f - MathHelper.Clamp((tick - petalFadeStart) / (diamondEnd - petalFadeStart), 0f, 1f);
        float haloAlpha = haloIn * haloOut * RainbladeFlowerTuning.HaloPeakAlpha;
        float lightningProgress = MathHelper.Clamp(
            tick / RainbladeFlowerTuning.LightningEndTick,
            0f,
            1f
        );
        float tendrilProgress = MathHelper.Clamp(
            (tick - petalFadeStart) / (total - petalFadeStart),
            0f,
            1f
        );

        return new FlowerState(
            true,
            petalScale,
            petalAlpha,
            erodeFront,
            burnFade,
            MathHelper.ToRadians(curlDeg),
            dSx,
            dSy,
            dAlpha,
            popFlash,
            haloAlpha,
            lightningProgress,
            tendrilProgress
        );
    }

    private static (float ScaleX, float ScaleY, float Alpha, float PopFlash) EvaluateDiamond(
        float tick
    )
    {
        float popPeak = RainbladeFlowerTuning.DiamondPopPeakTick;
        float growEnd = RainbladeFlowerTuning.PetalGrowEndTick;
        float pinchStart = RainbladeFlowerTuning.DiamondPinchStartTick;
        float needleAt = RainbladeFlowerTuning.DiamondNeedleAtTick;
        float diamondEnd = RainbladeFlowerTuning.DiamondEndTick;
        float peakScale = RainbladeFlowerTuning.DiamondPopPeakScale;

        if (tick < popPeak)
        {
            float bt = tick / popPeak;
            float grow = 1f - MathF.Pow(1f - bt, RainbladeFlowerTuning.DiamondPopGrowPower);
            float scale =
                RainbladeFlowerTuning.DiamondStartScale
                + (peakScale - RainbladeFlowerTuning.DiamondStartScale) * grow;
            float alpha = MathHelper.Clamp(
                tick / RainbladeFlowerTuning.DiamondAlphaFadeInTicks,
                0f,
                1f
            );
            float flash =
                RainbladeFlowerTuning.DiamondFlashPeakStart
                + (1f - RainbladeFlowerTuning.DiamondFlashPeakStart)
                    * (1f - bt * RainbladeFlowerTuning.DiamondFlashPeakDrop);
            return (scale, scale, alpha, flash);
        }

        if (tick < growEnd)
        {
            float st = (tick - popPeak) / (growEnd - popPeak);
            float recoil = 1f - MathF.Pow(1f - st, RainbladeFlowerTuning.DiamondRecoilPower);
            float scale = peakScale - (peakScale - 1f) * recoil;
            float flash = MathF.Max(
                0f,
                RainbladeFlowerTuning.DiamondFlashRecoilStart
                    * MathF.Pow(1f - st, RainbladeFlowerTuning.DiamondFlashRecoilPower)
            );
            return (scale, scale, 1f, flash);
        }

        if (tick < pinchStart)
            return (1f, 1f, 1f, 0f);

        if (tick < needleAt)
        {
            float pt = (tick - pinchStart) / (needleAt - pinchStart);
            float smooth = pt * pt * (3f - 2f * pt);
            float taut =
                RainbladeFlowerTuning.DiamondPinchSmoothWeight * smooth
                + (1f - RainbladeFlowerTuning.DiamondPinchSmoothWeight)
                    * MathF.Pow(pt, RainbladeFlowerTuning.DiamondPinchPower);
            float minX = RainbladeFlowerTuning.DiamondPinchMinX;
            float scaleX = MathF.Max(minX, 1f - taut + minX * taut);
            float scaleY =
                1f
                + RainbladeFlowerTuning.DiamondPinchStretchY
                    * MathF.Pow(pt, RainbladeFlowerTuning.DiamondPinchStretchPower);
            return (scaleX, scaleY, 1f, 0f);
        }

        if (tick < diamondEnd)
        {
            float st = MathHelper.Clamp((tick - needleAt) / (diamondEnd - needleAt), 0f, 1f);
            float snap = st * st;
            float peakNeedleY = 1f + RainbladeFlowerTuning.DiamondPinchStretchY;
            float scaleX = MathF.Max(
                RainbladeFlowerTuning.DiamondSnapMinX,
                RainbladeFlowerTuning.DiamondPinchMinX * (1f - snap)
            );
            float scaleY = MathF.Max(
                RainbladeFlowerTuning.DiamondSnapMinY,
                peakNeedleY * (1f - RainbladeFlowerTuning.DiamondSnapShrinkY * snap)
            );
            return (scaleX, scaleY, 1f - snap, 0f);
        }

        return (0f, 0f, 0f, 0f);
    }

    private static float EaseOutCubic(float t) => 1f - MathF.Pow(1f - t, 3f);

    private static float EaseOutQuart(float t) => 1f - MathF.Pow(1f - t, 4f);
}
