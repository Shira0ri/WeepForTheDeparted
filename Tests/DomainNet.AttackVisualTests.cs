using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void RunAttackVisualSnapshotTests()
    {
        int savedNetMode = Main.netMode;
        Field savedOwner = fields[0];
        Field savedOther = fields[1];
        Projectile[] savedProjectiles = Main.projectile;
        try
        {
            Main.projectile = new Projectile[Main.maxProjectiles + 1];
            for (int i = 0; i < Main.projectile.Length; i++)
                Main.projectile[i] = new Projectile { active = false };
            fields[0] = new Field { Phase = 2, Origin = Vector2.Zero };
            fields[1] = null!;
            Main.netMode = NetmodeID.SinglePlayer;
            CheckAttackSnapshot(0, Vector2.Zero, true);
            CheckAttackSnapshot(1, Vector2.Zero, false);
            CheckAttackSnapshot(-1, Vector2.Zero, false);
            CheckAttackSnapshot(Main.maxPlayers, Vector2.Zero, false);
            CheckAttackSnapshot(0, new Vector2(MaxRadius + 1f, 0f), true);
            Main.netMode = NetmodeID.Server;
            CheckAttackSnapshot(0, new Vector2(MaxRadius, 0f), true);
            CheckAttackSnapshot(0, new Vector2(MaxRadius + 1f, 0f), false);
            Main.netMode = NetmodeID.SinglePlayer;
            fields[0].IsPartial = true;
            CheckAttackSnapshot(0, Vector2.Zero, false);
            fields[0].IsPartial = false;
            fields[0].Phase = 1;
            fields[0].Start = WeepNet.Tick;
            CheckAttackSnapshot(0, Vector2.Zero, false);
            fields[0].Phase = 3;
            fields[0].StartRadius = MaxRadius;
            CheckAttackSnapshot(0, Vector2.Zero, true);
            fields[0].StartRadius = 0f;
            CheckAttackSnapshot(0, Vector2.Zero, false);
            fields[0].Phase = 0;
            CheckAttackSnapshot(0, Vector2.Zero, false);
        }
        finally
        {
            Main.netMode = savedNetMode;
            fields[0] = savedOwner;
            fields[1] = savedOther;
            Main.projectile = savedProjectiles;
        }
    }

    private static void CheckAttackSnapshot(int owner, Vector2 position, bool expected)
    {
        if (NaughtDomainAttackVisuals.Capture(owner, position) != expected)
            throw new InvalidOperationException(
                "Attack visuals must use the owner's contained full field."
            );
    }
}
