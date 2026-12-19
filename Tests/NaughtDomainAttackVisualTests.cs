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
            bool matchesDomainPalette =
                normal.ColCore == red.ColCore
                && normal.ColMid == red.ColMid
                && normal.ColDeep == red.ColDeep
                && normal.ColEdge == red.ColEdge;
            if (matchesDomainPalette != (beat == 3))
                throw new InvalidOperationException(
                    "Only the fourth hit outside Domain must use the Domain crimson palette."
                );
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
    }
}
