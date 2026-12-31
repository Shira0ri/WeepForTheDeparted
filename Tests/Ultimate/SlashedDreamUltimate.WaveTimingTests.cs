using System;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static void RunWaveDurationTests()
    {
        foreach (float speed in new[] { 1f, 2f, 2.5f, 10f })
        {
            var ult = new SlashedDreamUltimate();
            ult.timeline.SetCinematicSpeed(speed);
            int open = Math.Max(1, ult.UnsheathDuration - ult.UnsheathWaveTick);
            int close = Math.Max(1, ult.SheathSlideDuration);
            if (
                open > DomainWaveTuning.BaseUltWaveOpenDurationTicks
                || close > DomainWaveTuning.BaseUltWaveCloseDurationTicks
            )
                throw new InvalidOperationException("Cast wave duration is outside packet bounds.");
            if (Math.Abs(speed - 1f) < 0.001f && (open != 180 || close != 154))
                throw new InvalidOperationException("Normal cast wave timing changed.");
        }
    }
}
