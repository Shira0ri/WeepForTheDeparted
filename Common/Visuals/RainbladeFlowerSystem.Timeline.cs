using System;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class RainbladeFlowerSystem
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
        float TendrilPhase,
        float DissolvePhase,
        float LockPhase,
        float Plasma,
        float ScrollTime,
        float InkSplashScaleX,
        float InkSplashScaleY,
        float InkSplashOffset,
        float InkSplashAlpha,
        float InkDropletPhase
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

        float fadeIn = Ramp(tick, 0f, RainbladeFlowerTuning.PetalFadeInTicks);
        float fadeOut = 1f - Ramp(tick, RainbladeFlowerTuning.PetalAlphaFadeStartTick, total);
        float petalAlpha = fadeIn * fadeOut;

        float erodeFront;
        if (tick <= petalFadeStart)
            erodeFront = RainbladeFlowerTuning.ErodeOpenStart;
        else if (tick <= halfGone)
            erodeFront = MathHelper.Lerp(
                RainbladeFlowerTuning.ErodeOpenStart,
                RainbladeFlowerTuning.ErodeHalfGoneFront,
                Ramp(tick, petalFadeStart, halfGone)
            );
        else
            erodeFront = MathHelper.Lerp(
                RainbladeFlowerTuning.ErodeHalfGoneFront,
                RainbladeFlowerTuning.ErodeEndFront,
                Ramp(tick, halfGone, total)
            );

        float burnFade = Ramp(
            tick,
            petalFadeStart,
            petalFadeStart + RainbladeFlowerTuning.PetalBurnRampTicks
        );
        float curlDeg =
            RainbladeFlowerTuning.PetalCurlEarlyDegrees * EaseOutCubic(Ramp(tick, 0f, petalGrowEnd))
            + RainbladeFlowerTuning.PetalCurlLateDegrees * Ramp(tick, petalGrowEnd, total);

        (float dSx, float dSy, float dAlpha, float popFlash) = EvaluateDiamond(tick);
        (float inkSx, float inkSy, float inkOffset, float inkAlpha, float inkDropletPhase) =
            EvaluateInkSplash(tick);

        float haloIn = Ramp(tick, 0f, RainbladeFlowerTuning.HaloFadeInTicks);
        float haloOut = 1f - Ramp(tick, petalFadeStart, diamondEnd);
        float haloAlpha = haloIn * haloOut * RainbladeFlowerTuning.HaloPeakAlpha;
        float lightningProgress = Ramp(tick, 0f, RainbladeFlowerTuning.LightningEndTick);
        float tendrilProgress = Ramp(tick, 0f, RainbladeFlowerTuning.TendrilEndTick);
        float dissolveProgress = Ramp(tick, petalFadeStart, total);
        float lockPhase = Ramp(tick, 0f, petalGrowEnd);
        float plasma = 1f - Ramp(tick, 0f, RainbladeFlowerTuning.DiamondPopPeakTick);
        float scrollTime = tick / RainbladeFlowerTuning.TicksPerSecond;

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
            tendrilProgress,
            dissolveProgress,
            lockPhase,
            plasma,
            scrollTime,
            inkSx,
            inkSy,
            inkOffset,
            inkAlpha,
            inkDropletPhase
        );
    }

    private static (
        float ScaleX,
        float ScaleY,
        float Offset,
        float Alpha,
        float DropletPhase
    ) EvaluateInkSplash(float tick)
    {
        float burst = Ramp(tick, 0f, RainbladeFlowerTuning.InkSplashBurstEndTick);
        float drift = EaseOutCubic(
            Ramp(
                tick,
                RainbladeFlowerTuning.InkSplashBurstEndTick,
                RainbladeFlowerTuning.InkSplashFadeEndTick
            )
        );
        float scaleX =
            MathHelper.Lerp(RainbladeFlowerTuning.InkSplashStartScaleX, 1f, EaseOutQuart(burst))
            + RainbladeFlowerTuning.InkSplashDriftScaleX * drift;
        float scaleY = MathHelper.Lerp(
            RainbladeFlowerTuning.InkSplashStartScaleY,
            1f,
            EaseOutCubic(burst)
        );
        float offset =
            RainbladeFlowerTuning.InkSplashForwardOffset
            * (0.45f * EaseOutQuart(burst) + 0.55f * drift);
        float alphaIn = Ramp(tick, 0f, RainbladeFlowerTuning.InkSplashFadeInTicks);
        float alphaOut =
            1f
            - Smooth(
                RainbladeFlowerTuning.InkSplashFadeStartTick,
                RainbladeFlowerTuning.InkSplashFadeEndTick,
                tick
            );
        float alpha = alphaIn * alphaOut * RainbladeFlowerTuning.InkSplashPeakAlpha;
        float dropletPhase = Ramp(tick, 0f, RainbladeFlowerTuning.InkDropletBurstEndTick);
        return (scaleX, scaleY, offset, alpha, dropletPhase);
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
            float alpha = Ramp(tick, 0f, RainbladeFlowerTuning.DiamondAlphaFadeInTicks);
            float flash =
                (
                    RainbladeFlowerTuning.DiamondFlashPeakStart
                    + (1f - RainbladeFlowerTuning.DiamondFlashPeakStart)
                        * (1f - bt * RainbladeFlowerTuning.DiamondFlashPeakDrop)
                ) * alpha;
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
            float st = Ramp(tick, needleAt, diamondEnd);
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

    private static float EaseInQuad(float t) => t * t;

    private static float EaseOutCubic(float t) => 1f - MathF.Pow(1f - t, 3f);

    private static float EaseOutQuart(float t) => 1f - MathF.Pow(1f - t, 4f);
}
