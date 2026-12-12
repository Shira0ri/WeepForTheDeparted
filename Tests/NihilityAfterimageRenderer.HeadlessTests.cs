using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NihilityAfterimageRenderer
{
    internal static void RunRimTests()
    {
        var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
        player.position = new Vector2(-10f, -21f);
        player.width = 20;
        player.height = 42;
        player.gravDir = 1f;
        player.mount = new Mount();
        DrawData sprite = new()
        {
            position = Vector2.Zero,
            color = new Color(255, 255, 255, 0),
            scale = Vector2.One,
            shader = 7,
        };
        DrawData rectangle = new(
            null,
            new Rectangle(0, 0, 10, 10),
            null,
            Color.White,
            0f,
            Vector2.Zero,
            SpriteEffects.None,
            0f
        );
        try
        {
            foreach (float alpha in new[] { 0f, 0.001f, 0.5f, 1f })
            {
                CheckRimFrame(
                    player,
                    sprite,
                    rectangle,
                    alpha,
                    Color.White,
                    new Color(127, 127, 127, 0)
                );
                CheckRimFrame(
                    player,
                    sprite,
                    rectangle,
                    alpha,
                    new Color(200, 100, 50),
                    new Color(78, 39, 19, 0)
                );
            }
        }
        finally
        {
            activePass = default;
        }
    }

    private static void CheckRimFrame(
        Player player,
        DrawData sprite,
        DrawData rectangle,
        float alpha,
        Color rimColor,
        Color expectedColor
    )
    {
        activePass = new GhostPassState
        {
            Mode = GhostPassMode.OctoboltClone,
            TargetScreen = new Vector2(0.4f),
            ScaleX = 1f,
            ScaleY = 1f,
            InkColor = new Color(10, 20, 60),
            RimColor = rimColor,
            TintStrength = 1f,
            Alpha = alpha,
            RimAlpha = 0.5f,
            RimOffsetPx = 1.55f,
        };
        var info = new PlayerDrawSet
        {
            drawPlayer = player,
            DrawDataCache = new List<DrawData> { sprite, rectangle },
        };
        ApplyOctoboltDrawSet(ref info);
        if (
            info.DrawDataCache.Count != 10
            || info.DrawDataCache[0].color != expectedColor
            || info.DrawDataCache[0].shader != 0
        )
            throw new InvalidOperationException(
                "Rim color depends on core fade/tint instead of its source."
            );
        if (
            info.DrawDataCache[1].destinationRectangle != new Rectangle(-1, -1, 10, 10)
            || info.DrawDataCache[9].destinationRectangle != new Rectangle(0, 0, 10, 10)
        )
            throw new InvalidOperationException(
                "Fractional rectangle rim offset was rounded after the core."
            );
        if (
            octoboltSourceScratch.Count != 0
            || octoboltRimPassScratch.Count != 0
            || octoboltRimScratch.Count != 0
        )
            throw new InvalidOperationException("Rim source scratch retained draw references.");
    }
}
