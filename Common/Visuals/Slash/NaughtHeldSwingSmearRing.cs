using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Fixed-capacity ring buffer for NaughtHeldSwing motion-smear slices.
/// </summary>
internal sealed class NaughtHeldSwingSmearRing
{
    private const int RingCapacity = 8;
    private const int SmearTicks = 3;
    private const float MaxSliceSpan = 0.85f;
    private const float SliceStepRad = 0.025f;
    private const int MaxSlicesPerFrame = 36;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RecordInput(
        float PrevRotation,
        float CurrentRotation,
        float PrevDepth,
        float CurrentDepth,
        float DrawScale,
        bool FlipVertical,
        bool DomainRed,
        float Opacity
    );

    private struct SmearSlice
    {
        public float EndAngle;
        public float DeltaAngle;
        public float EndDepth;
        public float StartDepth;
        public float DrawScale;
        public bool FlipVertical;
        public int TicksLeft;
        public float Intensity;
        public bool DomainRed;
    }

    private readonly SmearSlice[] slices = new SmearSlice[RingCapacity];
    private int cursor;

    internal void Age()
    {
        for (int i = 0; i < slices.Length; i++)
        {
            if (slices[i].TicksLeft > 0)
                slices[i].TicksLeft--;
        }
    }

    internal bool HasLive()
    {
        for (int i = 0; i < slices.Length; i++)
        {
            if (slices[i].TicksLeft > 0)
                return true;
        }
        return false;
    }

    internal void Record(in RecordInput input)
    {
        if (Main.dedServ || input.Opacity <= 0.05f)
            return;

        float delta = MathHelper.WrapAngle(input.CurrentRotation - input.PrevRotation);
        float absDelta = MathF.Abs(delta);
        if (absDelta < 0.09f)
            return;

        float span = MathF.Min(absDelta, MaxSliceSpan);
        float tailRatio = 1f - span / absDelta;
        slices[cursor] = new SmearSlice
        {
            EndAngle = input.CurrentRotation,
            DeltaAngle = MathF.Sign(delta) * span,
            EndDepth = input.CurrentDepth,
            StartDepth = MathHelper.Lerp(input.PrevDepth, input.CurrentDepth, tailRatio),
            DrawScale = input.DrawScale,
            FlipVertical = input.FlipVertical,
            TicksLeft = SmearTicks,
            DomainRed = input.DomainRed,
            Intensity = MathHelper.Clamp((absDelta - 0.06f) / 0.42f, 0f, 1f) * input.Opacity,
        };
        cursor = (cursor + 1) % RingCapacity;
    }

    internal void Draw(
        SpriteBatch sb,
        Texture2D tex,
        Vector2 handWorld,
        bool nearSide,
        Func<float, float> frontLayerWeight,
        Func<float, float> farLayerShade
    )
    {
        Vector2 texDims = tex.Size();
        Vector2 screenPos = handWorld - Main.screenPosition;

        for (int i = 0; i < RingCapacity; i++)
        {
            SmearSlice slice = slices[(cursor + i) % RingCapacity];
            if (slice.TicksLeft <= 0)
                continue;

            float ageT = 1f - slice.TicksLeft / (float)SmearTicks;
            float ageFade = 1f - ageT;
            int steps = Math.Clamp(
                (int)MathF.Ceiling(MathF.Abs(slice.DeltaAngle) / SliceStepRad),
                2,
                MaxSlicesPerFrame
            );
            float trimTail = ageT * 0.65f;
            Color tint = NaughtDomainAttackVisuals.Tint(
                Color.Lerp(new Color(195, 50, 255, 0), new Color(240, 35, 110, 0), ageT),
                slice.DomainRed
            );

            for (int k = 0; k < steps; k++)
            {
                float u = k / (float)(steps - 1);
                if (u < trimTail)
                    continue;

                float depth = MathHelper.Lerp(slice.StartDepth, slice.EndDepth, u);
                float layerWeight = nearSide
                    ? frontLayerWeight(depth)
                    : 1f - frontLayerWeight(depth);
                float leadRamp = MathHelper.Lerp(
                    0.22f,
                    1f,
                    (u - trimTail) / MathF.Max(1f - trimTail, 0.01f)
                );
                float alpha = 0.16f * slice.Intensity * ageFade * leadRamp * layerWeight;
                if (alpha <= 0.004f)
                    continue;

                Color c = tint * alpha;
                if (!nearSide)
                    c *= farLayerShade(depth);

                float angle = slice.EndAngle - slice.DeltaAngle * (1f - u);
                NaughtHeldSwingVfx.ResolvePinnedBladeDrawTransform(
                    texDims,
                    angle,
                    slice.FlipVertical,
                    out Vector2 pivot,
                    out float drawRot,
                    out SpriteEffects fx
                );
                sb.Draw(tex, screenPos, null, c, drawRot, pivot, slice.DrawScale, fx, 0f);
            }
        }
    }
}
