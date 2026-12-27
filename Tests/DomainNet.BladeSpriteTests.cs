using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void RunBladeSpriteTests()
    {
        int savedNetMode = Main.netMode;
        Field saved = fields[0];
        var savedContains = WeepVisualHost.Contains;
        try
        {
            WeepVisualHost.Contains = Contains;
            fields[0] = new Field { Phase = 2, Origin = Vector2.Zero };
            Main.netMode = NetmodeID.SinglePlayer;
            CheckBladeSprite(0, Vector2.Zero, true);
            CheckBladeSprite(0, new Vector2(MaxRadius + 1f, 0f), true);
            Main.netMode = NetmodeID.MultiplayerClient;
            CheckBladeSprite(0, new Vector2(MaxRadius + 1f, 0f), false);
            Main.netMode = NetmodeID.SinglePlayer;
            CheckBladeSprite(-1, Vector2.Zero, false);
            CheckBladeSprite(Main.maxPlayers, Vector2.Zero, false);
            fields[0].IsPartial = true;
            fields[0].Wave = 2;
            CheckBladeSprite(0, Vector2.Zero, true);
            CheckBladeSprite(0, new Vector2(fields[0].ActiveMaxRadius + 1f, 0f), false);
            fields[0].Wave = 0;
            CheckBladeSprite(0, Vector2.Zero, false);
            fields[0].Phase = 0;
            CheckBladeSprite(0, Vector2.Zero, false);
        }
        finally
        {
            Main.netMode = savedNetMode;
            WeepVisualHost.Contains = savedContains;
            fields[0] = saved;
        }
    }

    private static void CheckBladeSprite(int owner, Vector2 position, bool red)
    {
        string expected = red ? "/NaughtUltBlade" : "/NaughtBlade";
        if (
            !NaughtDomainAttackVisuals
                .BladeTexturePath(owner, position)
                .EndsWith(expected, StringComparison.Ordinal)
        )
            throw new InvalidOperationException(
                "Blade sprite did not match its owner's full/partial domain."
            );
    }
}
