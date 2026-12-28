using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class RainbladeFlowerAura
{
    internal static RainbladeFlowerAuraData CreateAura(int seed)
    {
        var random = new RainbladeFlowerAuraData.AuraRandom(seed);
        var aura = new RainbladeFlowerAuraData
        {
            FlowerTilt = random.Range(
                -RainbladeFlowerTuning.FlowerTiltMax,
                RainbladeFlowerTuning.FlowerTiltMax
            ),
        };
        int count = random.RandomInt(
            RainbladeFlowerTuning.TendrilMinCount,
            RainbladeFlowerTuning.TendrilMaxCount
        );
        aura.Tendrils = new RainbladeFlowerAuraData.AuraStrand[count];
        int[] valleys = new int[RainbladeFlowerTuning.PetalAngles.Length];
        for (int i = 0; i < valleys.Length; i++)
            valleys[i] = i;
        random.Shuffle(valleys);
        for (int i = 0; i < count; i++)
        {
            bool extra = i >= valleys.Length;
            int valley = extra ? random.RandomInt(0, valleys.Length - 1) : valleys[i];
            float jitter = random.Range(
                -RainbladeFlowerTuning.ValleyJitter,
                RainbladeFlowerTuning.ValleyJitter
            );
            aura.Tendrils[i] = RainbladeFlowerTendrils.CreateTendril(
                random,
                RainbladeFlowerTuning.PetalAngles[valley]
                    + aura.FlowerTilt
                    + MathHelper.ToRadians(RainbladeFlowerTuning.ValleyAngle + jitter),
                i
            );
        }
        RainbladeFlowerTendrils.ConfigureTendrilForks(random, aura.Tendrils);
        CreateBoltsAndNeedles(random, aura);
        RainbladeFlowerInkSplash.CreateInkSplash(random, aura);
        return aura;
    }

    internal static void DrawAura(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float slashAngle,
        RainbladeFlowerAuraData aura,
        RainbladeFlowerTimeline.FlowerState state,
        RainbladeFlowerAuraData.AuraPass pass
    )
    {
        if (!state.Active)
            return;

        if (pass == RainbladeFlowerAuraData.AuraPass.Ink)
            RainbladeFlowerInkSplash.DrawInkDroplets(
                batch,
                center,
                radius,
                slashAngle,
                aura,
                state
            );

        // Electric bolts, needles & lock ring cut off cleanly by halfway (30t baseline).
        float lightningU = state.LightningPhase;
        if (lightningU < 1f && pass != RainbladeFlowerAuraData.AuraPass.Ink)
        {
            float lockU = state.LockPhase;
            if (pass == RainbladeFlowerAuraData.AuraPass.FrontGlow && lockU < 1f)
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
            int split = aura.Bolts.Length / 2;
            int first = pass == RainbladeFlowerAuraData.AuraPass.BackGlow ? 0 : split;
            int end = pass == RainbladeFlowerAuraData.AuraPass.BackGlow ? split : aura.Bolts.Length;
            for (int i = first; i < end; i++)
                DrawBolt(batch, center, radius, lightningU, aura.Bolts[i]);
            if (pass == RainbladeFlowerAuraData.AuraPass.FrontGlow)
                DrawImpactNeedles(
                    batch,
                    center,
                    radius,
                    lightningU,
                    RainbladeFlowerTimeline.LightningOpacity(lightningU),
                    aura
                );
        }

        // Fast black-crimson lightning tendrils also strike from root and vanish by halfway (30t).
        if (
            state.TendrilPhase <= 0f
            || state.TendrilPhase >= 1f
            || pass == RainbladeFlowerAuraData.AuraPass.FrontGlow
        )
            return;
        for (int i = 0; i < aura.Tendrils.Length; i++)
            RainbladeFlowerTendrils.DrawTendril(
                batch,
                center,
                radius,
                state.TendrilPhase,
                aura.Tendrils[i],
                pass
            );
    }

    internal static Vector2 BoltPoint(
        Vector2 center,
        float radius,
        float u,
        RainbladeFlowerAuraData.AuraStrand bolt,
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

    private static void CreateBoltsAndNeedles(
        RainbladeFlowerAuraData.AuraRandom random,
        RainbladeFlowerAuraData aura
    )
    {
        int count = random.RandomInt(
            RainbladeFlowerTuning.BoltMinCount,
            RainbladeFlowerTuning.BoltMaxCount
        );
        aura.Bolts = new RainbladeFlowerAuraData.AuraStrand[count];
        float boltBase = random.Range(0f, MathHelper.TwoPi);
        for (int i = 0; i < count; i++)
            aura.Bolts[i] = CreateBolt(
                random,
                boltBase
                    + MathHelper.TwoPi * i / count
                    + random.Range(
                        -RainbladeFlowerTuning.BoltJitter,
                        RainbladeFlowerTuning.BoltJitter
                    ),
                i
            );
        int[] order = new int[count];
        for (int i = 0; i < count; i++)
            order[i] = i;
        random.Shuffle(order);
        int forks = random.RandomInt(
            RainbladeFlowerTuning.ForkMinCount,
            RainbladeFlowerTuning.ForkMaxCount
        );
        for (int i = 0; i < forks; i++)
        {
            RainbladeFlowerAuraData.AuraStrand bolt = aura.Bolts[order[i]];
            bolt.ForkSegment = random.RandomInt(
                RainbladeFlowerTuning.BoltForkMinSegment,
                RainbladeFlowerTuning.BoltForkMaxSegment
            );
            bolt.ForkAngleOffset =
                random.RandomSign()
                * random.Range(
                    RainbladeFlowerTuning.BoltForkMinAngle,
                    RainbladeFlowerTuning.BoltForkMaxAngle
                );
            bolt.ForkLength = random.Range(
                RainbladeFlowerTuning.ForkMinLength,
                RainbladeFlowerTuning.ForkMaxLength
            );
        }
        CreateNeedles(random, aura);
    }

    private static void CreateNeedles(
        RainbladeFlowerAuraData.AuraRandom random,
        RainbladeFlowerAuraData aura
    )
    {
        float needleBase = random.Range(0f, MathHelper.TwoPi);
        for (int i = 0; i < aura.NeedleAngles.Length; i++)
        {
            aura.NeedleAngles[i] =
                needleBase
                + MathHelper.TwoPi * i / aura.NeedleAngles.Length
                + random.Range(
                    -RainbladeFlowerTuning.NeedleJitter,
                    RainbladeFlowerTuning.NeedleJitter
                );
            aura.NeedleRadii[i] = random.Range(
                RainbladeFlowerTuning.NeedleMinEndRadius,
                RainbladeFlowerTuning.NeedleMaxEndRadius
            );
        }
    }

    private static RainbladeFlowerAuraData.AuraStrand CreateBolt(
        RainbladeFlowerAuraData.AuraRandom random,
        float angle,
        int index
    )
    {
        float startDelay =
            index < 2 ? 0f : random.Range(0f, RainbladeFlowerTuning.BoltStartDelayMax);
        float endTime = random.Range(
            RainbladeFlowerTuning.BoltMinEndPhase,
            RainbladeFlowerTuning.BoltMaxEndPhase
        );
        var bolt = new RainbladeFlowerAuraData.AuraStrand
        {
            Angle = angle,
            Reach = random.Range(
                RainbladeFlowerTuning.BoltMinReach,
                RainbladeFlowerTuning.BoltMaxReach
            ),
            Root = random.Range(
                RainbladeFlowerTuning.BoltMinRoot,
                RainbladeFlowerTuning.BoltMaxRoot
            ),
            Curve = random.Range(-RainbladeFlowerTuning.BoltCurve, RainbladeFlowerTuning.BoltCurve),
            StartDelay = startDelay,
            EndTime = MathF.Max(startDelay + 0.35f, endTime),
            Kinks = new float[RainbladeFlowerTuning.BoltSegments + 1],
        };
        for (int i = 1; i < RainbladeFlowerTuning.BoltSegments; i++)
            bolt.Kinks[i] =
                random.Range(RainbladeFlowerTuning.BoltMinKink, RainbladeFlowerTuning.BoltMaxKink)
                * (i % 2 == 0 ? 1f : -1f);
        return bolt;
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
        RainbladeFlowerAuraData.AuraStrand bolt
    )
    {
        float u = RainbladeFlowerTimeline.StrandLocalProgress(phase, bolt.StartDelay, bolt.EndTime);
        (float tail, float head) = RainbladeFlowerTimeline.ComputeLightningSpan(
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
        float fade = RainbladeFlowerTimeline.LightningOpacity(u) * flicker;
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
        RainbladeFlowerAuraData.AuraStrand bolt,
        Color coreColor
    )
    {
        if (bolt.ForkSegment < 0)
            return;
        float forkPos = (bolt.ForkSegment + 1f) / RainbladeFlowerTuning.BoltSegments;
        (float forkTail, float forkHead) = RainbladeFlowerTimeline.ComputeForkSpan(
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
        RainbladeFlowerAuraData aura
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
