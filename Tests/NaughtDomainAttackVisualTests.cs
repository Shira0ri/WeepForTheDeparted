using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class NaughtDomainAttackVisualTests
{
    internal static void Run()
    {
        foreach (
            Color source in new[]
            {
                Color.White,
                Color.Black,
                new Color(185, 45, 255),
                new Color(195, 50, 255, 0),
                new Color(246, 224, 255, 120),
            }
        )
        {
            if (NaughtDomainAttackVisuals.Tint(source, false) != source)
                throw new InvalidOperationException("Normal attack colors changed.");
            Color red = NaughtDomainAttackVisuals.Tint(source, true);
            if (red.A != source.A || red.R < red.B || red.R < red.G)
                throw new InvalidOperationException(
                    "Crimson tint lost alpha or retained a violet hue."
                );
        }
        Color white = NaughtDomainAttackVisuals.Tint(Color.White, true);
        if (white.G < 230 || white.B < 230)
            throw new InvalidOperationException("White-hot highlights must stay near white.");
        for (int beat = 0; beat < 4; beat++)
        {
            NaughtSlashArcDef normal = NaughtSlashArcRenderer.BuildBeatDef(
                beat,
                0.3f,
                1,
                140f,
                0.2f
            );
            NaughtSlashArcDef red = NaughtDomainAttackVisuals.Tint(normal, true);
            foreach (var property in typeof(NaughtSlashArcDef).GetProperties())
            {
                if (
                    property.PropertyType != typeof(Vector3)
                    && !Equals(property.GetValue(normal), property.GetValue(red))
                )
                    throw new InvalidOperationException(
                        "Domain palette changed slash geometry or hit timing."
                    );
            }
            if (red.ColMid != NaughtDomainAttackTuning.Bright)
                throw new InvalidOperationException(
                    "Domain slash did not receive its crimson palette."
                );
        }
        VerifyIntersectsArcSmallSweep();
    }

    private static void VerifyIntersectsArcSmallSweep()
    {
        var def = new NaughtSlashArcDef
        {
            SweepFrames = 100,
            GatherFrames = 0,
            CreepAmt = 0f,
            Life = 120,
            Span = 3.2f,
            Thick = 0.3f,
            HalfX = 100f,
            HalfY = 100f,
            Flip = 1f,
        };
        if (
            NaughtSlashArcRenderer.IntersectsArc(
                in def,
                Vector2.Zero,
                Vector2.Zero,
                0f,
                new Rectangle(-50, -50, 100, 100)
            )
        )
            throw new InvalidOperationException("Zero-sweep arc should not intersect.");
        const float smallTick = 1.2f;
        NaughtSlashBandSample sample = NaughtSlashArcRenderer.SampleBand(
            in def,
            Vector2.Zero,
            0.04f,
            smallTick
        );
        var hitBox = new Rectangle((int)sample.Center.X - 8, (int)sample.Center.Y - 8, 16, 16);
        var farBox = new Rectangle(1000, 1000, 16, 16);
        if (
            !NaughtSlashArcRenderer.IntersectsArc(
                in def,
                Vector2.Zero,
                Vector2.Zero,
                smallTick,
                hitBox
            )
        )
            throw new InvalidOperationException("Small-sweep arc missed its 0.04 band sample.");
        if (
            NaughtSlashArcRenderer.IntersectsArc(
                in def,
                Vector2.Zero,
                Vector2.Zero,
                smallTick,
                farBox
            )
        )
            throw new InvalidOperationException("Small-sweep arc reported a distant false hit.");
    }
}
