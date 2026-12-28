using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed class RainbladeFlowerAuraData
{
    internal enum AuraPass
    {
        BackGlow,
        Ink,
        FrontGlow,
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct InkDroplet(
        float AngleOffset,
        float Reach,
        float Radius,
        float SpeedBias
    );

    internal sealed class AuraStrand
    {
        internal float Angle,
            Reach,
            Root,
            Width,
            Curve;
        internal float StartDelay,
            EndTime;
        internal float ForkAngleOffset,
            ForkLength;
        internal int ForkSegment = -1;
        internal float[] Kinks = Array.Empty<float>();
        internal float[] Steps = Array.Empty<float>();
        internal float[] ForkKinks = Array.Empty<float>();
    }

    internal sealed class AuraRandom
    {
        private uint state;

        internal AuraRandom(int seed) => state = seed == 0 ? 0x9E3779B9u : unchecked((uint)seed);

        internal float Next()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }

        internal float Range(float min, float max) => MathHelper.Lerp(min, max, Next());

        internal int RandomInt(int min, int max) => min + (int)(Next() * (max - min + 1));

        internal float RandomSign() => Next() < 0.5f ? -1f : 1f;

        internal void Shuffle(int[] indices)
        {
            for (int i = indices.Length - 1; i > 0; i--)
            {
                int j = RandomInt(0, i);
                (indices[i], indices[j]) = (indices[j], indices[i]);
            }
        }
    }

    internal float FlowerTilt;
    internal int InkSplashVariant;
    internal bool InkSplashFlipY;
    internal float InkSplashAngleJitter;
    internal InkDroplet[] InkDroplets = Array.Empty<InkDroplet>();
    internal AuraStrand[] Tendrils = Array.Empty<AuraStrand>();
    internal AuraStrand[] Bolts = Array.Empty<AuraStrand>();
    internal float[] NeedleAngles = new float[RainbladeFlowerTuning.NeedleCount];
    internal float[] NeedleRadii = new float[RainbladeFlowerTuning.NeedleCount];
}
