using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class RainbladeFlowerSystem
{
    private enum AuraPass
    {
        BackGlow,
        Ink,
        FrontGlow,
    }

    internal static float Ramp(float value, float start, float end) =>
        MathHelper.Clamp((value - start) / (end - start), 0f, 1f);

    private static float Smooth(float start, float end, float value) =>
        MathHelper.SmoothStep(0f, 1f, Ramp(value, start, end));

    internal static float TendrilRoot(float progress) => RainbladeFlowerTuning.TendrilRoot;

    internal static float LightningOpacity(float lightningProgress) =>
        lightningProgress >= 1f
            ? 0f
            : 1f - Smooth(RainbladeFlowerTuning.LightningFadeOutStart, 1f, lightningProgress);

    internal static float StrandLocalProgress(float phase, float startDelay, float endTime) =>
        !float.IsFinite(phase) || endTime <= startDelay ? 1f : Ramp(phase, startDelay, endTime);

    internal static (float Tail, float Head) ComputeLightningSpan(
        float progress,
        float growEnd,
        float retractStart
    )
    {
        if (!float.IsFinite(progress) || progress <= 0f || progress >= 1f)
            return (1f, 0f);
        float head = EaseOutQuart(Ramp(progress, 0f, growEnd));
        float tail = EaseInQuad(Ramp(progress, retractStart, 1f));
        return tail >= head ? (1f, 0f) : (tail, head);
    }

    internal static (float Tail, float Head) ComputeForkSpan(
        float trunkTail,
        float trunkHead,
        float forkPos,
        float growSpan,
        float retractSpan
    )
    {
        if (trunkHead <= forkPos || trunkTail >= 1f)
            return (1f, 0f);
        float growEnd = MathF.Max(forkPos + 1e-4f, MathF.Min(1f, forkPos + growSpan));
        float retractEnd = MathF.Max(forkPos + 1e-4f, MathF.Min(1f, forkPos + retractSpan));
        float head = EaseOutCubic(Ramp(trunkHead, forkPos, growEnd));
        float tail = trunkTail <= forkPos ? 0f : Ramp(trunkTail, forkPos, retractEnd);
        return tail >= head ? (1f, 0f) : (tail, head);
    }

    private static void CreateBoltsAndNeedles(AuraRandom random, AuraData aura)
    {
        int count = RandomInt(
            random,
            RainbladeFlowerTuning.BoltMinCount,
            RainbladeFlowerTuning.BoltMaxCount
        );
        aura.Bolts = new AuraStrand[count];
        float boltBase = Range(random, 0f, MathHelper.TwoPi);
        for (int i = 0; i < count; i++)
            aura.Bolts[i] = CreateBolt(
                random,
                boltBase
                    + MathHelper.TwoPi * i / count
                    + Range(
                        random,
                        -RainbladeFlowerTuning.BoltJitter,
                        RainbladeFlowerTuning.BoltJitter
                    ),
                i
            );
        int[] order = new int[count];
        for (int i = 0; i < count; i++)
            order[i] = i;
        Shuffle(random, order);
        int forks = RandomInt(
            random,
            RainbladeFlowerTuning.ForkMinCount,
            RainbladeFlowerTuning.ForkMaxCount
        );
        for (int i = 0; i < forks; i++)
        {
            AuraStrand bolt = aura.Bolts[order[i]];
            bolt.ForkSegment = RandomInt(
                random,
                RainbladeFlowerTuning.BoltForkMinSegment,
                RainbladeFlowerTuning.BoltForkMaxSegment
            );
            bolt.ForkAngleOffset =
                RandomSign(random)
                * Range(
                    random,
                    RainbladeFlowerTuning.BoltForkMinAngle,
                    RainbladeFlowerTuning.BoltForkMaxAngle
                );
            bolt.ForkLength = Range(
                random,
                RainbladeFlowerTuning.ForkMinLength,
                RainbladeFlowerTuning.ForkMaxLength
            );
        }
        CreateNeedles(random, aura);
    }

    private static void CreateNeedles(AuraRandom random, AuraData aura)
    {
        float needleBase = Range(random, 0f, MathHelper.TwoPi);
        for (int i = 0; i < aura.NeedleAngles.Length; i++)
        {
            aura.NeedleAngles[i] =
                needleBase
                + MathHelper.TwoPi * i / aura.NeedleAngles.Length
                + Range(
                    random,
                    -RainbladeFlowerTuning.NeedleJitter,
                    RainbladeFlowerTuning.NeedleJitter
                );
            aura.NeedleRadii[i] = Range(
                random,
                RainbladeFlowerTuning.NeedleMinEndRadius,
                RainbladeFlowerTuning.NeedleMaxEndRadius
            );
        }
    }

    private static AuraStrand CreateBolt(AuraRandom random, float angle, int index)
    {
        float startDelay =
            index < 2 ? 0f : Range(random, 0f, RainbladeFlowerTuning.BoltStartDelayMax);
        float endTime = Range(
            random,
            RainbladeFlowerTuning.BoltMinEndPhase,
            RainbladeFlowerTuning.BoltMaxEndPhase
        );
        var bolt = new AuraStrand
        {
            Angle = angle,
            Reach = Range(
                random,
                RainbladeFlowerTuning.BoltMinReach,
                RainbladeFlowerTuning.BoltMaxReach
            ),
            Root = Range(
                random,
                RainbladeFlowerTuning.BoltMinRoot,
                RainbladeFlowerTuning.BoltMaxRoot
            ),
            Curve = Range(
                random,
                -RainbladeFlowerTuning.BoltCurve,
                RainbladeFlowerTuning.BoltCurve
            ),
            StartDelay = startDelay,
            EndTime = MathF.Max(startDelay + 0.35f, endTime),
            Kinks = new float[RainbladeFlowerTuning.BoltSegments + 1],
        };
        for (int i = 1; i < RainbladeFlowerTuning.BoltSegments; i++)
            bolt.Kinks[i] =
                Range(random, RainbladeFlowerTuning.BoltMinKink, RainbladeFlowerTuning.BoltMaxKink)
                * (i % 2 == 0 ? 1f : -1f);
        return bolt;
    }

    private static void DrawAuraPass(SpriteBatch batch, BlendState blend, AuraPass pass)
    {
        bool began = false;
        try
        {
            batch.Begin(
                SpriteSortMode.Deferred,
                blend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
            began = true;
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (CanPresent(flower))
                    DrawAura(batch, flower, pass);
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }

    private static void DrawAura(SpriteBatch batch, Flower flower, AuraPass pass)
    {
        FlowerState state = flower.State;
        if (!state.Active)
            return;
        Vector2 center = flower.Center - Main.screenPosition;
        float radius = PetalRadius(flower.Diameter);

        if (pass == AuraPass.Ink)
            DrawInkDroplets(batch, flower, center, radius);

        // Electric bolts, needles & lock ring cut off cleanly by halfway (30t baseline).
        float lightningU = state.LightningPhase;
        if (lightningU < 1f && pass != AuraPass.Ink)
        {
            float lockU = state.LockPhase;
            if (pass == AuraPass.FrontGlow && lockU < 1f)
            {
                float ringRadius =
                    radius
                    * MathHelper.Lerp(
                        RainbladeFlowerTuning.LockStartRadius,
                        RainbladeFlowerTuning.LockEndRadius,
                        lockU
                    );
                Weep2DPrimitives.DrawCircle(
                    batch,
                    center,
                    ringRadius,
                    RainbladeFlowerTuning.BoltPink * (1f - lockU),
                    RainbladeFlowerTuning.LockWidth,
                    RainbladeFlowerTuning.LockSegments
                );
            }
            int split = flower.Aura.Bolts.Length / 2;
            int first = pass == AuraPass.BackGlow ? 0 : split;
            int end = pass == AuraPass.BackGlow ? split : flower.Aura.Bolts.Length;
            for (int i = first; i < end; i++)
                DrawBolt(batch, center, radius, lightningU, flower.Aura.Bolts[i]);
            if (pass == AuraPass.FrontGlow)
                DrawImpactNeedles(
                    batch,
                    center,
                    radius,
                    lightningU,
                    LightningOpacity(lightningU),
                    flower.Aura
                );
        }

        // Fast black-crimson lightning tendrils also strike from root and vanish by halfway (30t).
        if (state.TendrilPhase <= 0f || state.TendrilPhase >= 1f || pass == AuraPass.FrontGlow)
            return;
        for (int i = 0; i < flower.Aura.Tendrils.Length; i++)
            DrawTendril(batch, center, radius, state.TendrilPhase, flower.Aura.Tendrils[i], pass);
    }

    internal static Vector2 BoltPoint(
        Vector2 center,
        float radius,
        float u,
        AuraStrand bolt,
        int index
    )
    {
        float s = (float)index / RainbladeFlowerTuning.BoltSegments;
        Vector2 axis = (bolt.Angle + bolt.Curve * s).ToRotationVector2();
        float distance = MathHelper.Lerp(bolt.Root, bolt.Reach, s);
        float jitterPhase = MathF.Floor(u * RainbladeFlowerTuning.BoltJitterHz);
        float kink =
            (
                bolt.Kinks[index]
                + MathF.Sin(
                    jitterPhase * 1.9f + index * RainbladeFlowerTuning.BoltTremorStep + bolt.Angle
                ) * RainbladeFlowerTuning.BoltTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        return center + (axis * distance + new Vector2(-axis.Y, axis.X) * kink) * radius;
    }

    private static Color BoltColor(float u)
    {
        if (u < RainbladeFlowerTuning.ColorWarmEnd)
            return RainbladeFlowerTuning.BoltWhite;
        if (u >= RainbladeFlowerTuning.ColorRedEnd)
            return RainbladeFlowerTuning.BoltLate;
        return Color.Lerp(
            RainbladeFlowerTuning.BoltPink,
            RainbladeFlowerTuning.BoltRed,
            (u - RainbladeFlowerTuning.ColorWarmEnd)
                / (RainbladeFlowerTuning.ColorRedEnd - RainbladeFlowerTuning.ColorWarmEnd)
        );
    }

    private static void DrawBolt(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float phase,
        AuraStrand bolt
    )
    {
        float u = StrandLocalProgress(phase, bolt.StartDelay, bolt.EndTime);
        (float tail, float head) = ComputeLightningSpan(
            u,
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltRetractStart
        );
        if (head <= tail)
            return;

        float flicker =
            RainbladeFlowerTuning.BoltFlickerMin
            + (1f - RainbladeFlowerTuning.BoltFlickerMin)
                * (
                    0.5f
                    + 0.5f * MathF.Sin(u * RainbladeFlowerTuning.BoltFlickerSpeed + bolt.Angle * 7f)
                );
        float fade = LightningOpacity(u) * flicker;
        if (fade <= RainbladeFlowerTuning.MinDrawAlpha)
            return;

        Color coreColor = BoltColor(u) * fade;
        Color bloomColor =
            RainbladeFlowerTuning.AuraBloom * (RainbladeFlowerTuning.BloomOpacity * fade);
        float invSegments = 1f / RainbladeFlowerTuning.BoltSegments;

        for (int i = 0; i < RainbladeFlowerTuning.BoltSegments; i++)
        {
            float s0 = i * invSegments;
            float s1 = (i + 1) * invSegments;
            float clipStart = MathF.Max(s0, tail);
            float clipEnd = MathF.Min(s1, head);
            if (clipEnd <= clipStart)
                continue;

            Vector2 p0 = BoltPoint(center, radius, u, bolt, i);
            Vector2 p1 = BoltPoint(center, radius, u, bolt, i + 1);
            var start = Vector2.Lerp(p0, p1, (clipStart - s0) / invSegments);
            var end = Vector2.Lerp(p0, p1, (clipEnd - s0) / invSegments);
            float sMid = (clipStart + clipEnd) * 0.5f;
            float width = Math.Max(
                RainbladeFlowerTuning.BoltMinimumWidth,
                radius
                    * RainbladeFlowerTuning.BoltWidth
                    * (1f - RainbladeFlowerTuning.BoltTaper * sMid)
                    * (1f - RainbladeFlowerTuning.BoltAgeTaper * u)
            );
            Weep2DPrimitives.DrawGlowLine(
                batch,
                start,
                end,
                coreColor,
                bloomColor,
                width,
                width * RainbladeFlowerTuning.BoltGlowWidth
            );
        }

        DrawBoltFork(batch, center, radius, u, tail, head, bolt, coreColor);
    }

    private static void DrawBoltFork(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        float tail,
        float head,
        AuraStrand bolt,
        Color coreColor
    )
    {
        if (bolt.ForkSegment < 0)
            return;
        float forkPos = (bolt.ForkSegment + 1f) / RainbladeFlowerTuning.BoltSegments;
        (float forkTail, float forkHead) = ComputeForkSpan(
            tail,
            head,
            forkPos,
            RainbladeFlowerTuning.BoltForkGrowSpan,
            RainbladeFlowerTuning.BoltForkRetractSpan
        );
        if (forkHead <= forkTail)
            return;

        Vector2 root = BoltPoint(center, radius, u, bolt, bolt.ForkSegment + 1);
        Vector2 forkVec =
            (bolt.Angle + bolt.ForkAngleOffset).ToRotationVector2() * radius * bolt.ForkLength;
        Vector2 start = root + forkVec * forkTail;
        Vector2 end = root + forkVec * forkHead;
        float width = Math.Max(
            RainbladeFlowerTuning.BoltMinimumWidth,
            radius
                * RainbladeFlowerTuning.BoltWidth
                * (1f - RainbladeFlowerTuning.BoltTaper * forkPos)
                * (1f - RainbladeFlowerTuning.BoltAgeTaper * u)
        );
        Weep2DPrimitives.DrawLine(
            batch,
            start,
            end,
            coreColor,
            width * RainbladeFlowerTuning.ForkWidth
        );
    }

    private static void DrawImpactNeedles(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        float fade,
        AuraData aura
    )
    {
        if (u >= RainbladeFlowerTuning.NeedleEnd)
            return;
        float needleFade = (1f - u / RainbladeFlowerTuning.NeedleEnd) * fade;
        for (int i = 0; i < RainbladeFlowerTuning.NeedleCount; i++)
        {
            Vector2 axis = aura.NeedleAngles[i].ToRotationVector2();
            Weep2DPrimitives.DrawLine(
                batch,
                center + axis * radius * RainbladeFlowerTuning.NeedleStartRadius,
                center + axis * radius * aura.NeedleRadii[i],
                RainbladeFlowerTuning.BoltWhite * needleFade,
                radius * RainbladeFlowerTuning.NeedleWidth
            );
        }
    }
}
