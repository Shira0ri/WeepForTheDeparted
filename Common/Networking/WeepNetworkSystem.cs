using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

public sealed class WeepNetworkSystem : ModSystem
{
    private readonly bool[] joined = new bool[Main.maxPlayers];

    public override void ClearWorld()
    {
        Array.Clear(joined);
        NaughtPlayer.ResetNetworkSessions();
        CasterProjectile.ResetGenerations();
        CrimsonKnotGlobalNpc.ResetGenerations();
        DomainNet.Clear();
        UltimateNet.Clear();
        DismemberNet.Clear();
        Content.Projectiles.Charms.VoidFissure.ClearCooldowns();
    }

    public override void OnWorldUnload() => ClearWorld();

    public override bool HijackSendData(
        int whoAmI,
        int msgType,
        int remoteClient,
        int ignoreClient,
        Terraria.Localization.NetworkText text,
        int number,
        float number2,
        float number3,
        float number4,
        int number5,
        int number6,
        int number7
    )
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return false;
        return msgType == MessageID.SyncProjectile
            && (uint)number < Main.maxProjectiles
            && Main.projectile[number].ModProjectile is Content.Projectiles.CrimsonKnotTransferBeam;
    }

    public override void PostUpdateEverything()
    {
        DomainNet.Update();
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;

        DismemberNet.Update();
        if (Main.netMode == NetmodeID.Server)
        {
            foreach (Player player in Main.ActivePlayers)
                player.GetModPlayer<NaughtPlayer>().PublishState();

            CasterProjectile.FlushSpawns();
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.ModProjectile is Content.Projectiles.SlashedDreamUltimate ultimate)
                    ultimate.Publish();

            for (int slot = 0; slot < Main.maxPlayers; slot++)
            {
                bool connected =
                    Main.player[slot].active && Netplay.Clients[slot] is { State: >= 10 };
                if (connected && !joined[slot])
                {
                    foreach (Player player in Main.ActivePlayers)
                        player.GetModPlayer<NaughtPlayer>().SyncPlayer(slot, -1, false);
                    FleetingStepSystem.SendJoinState(slot);
                    DismemberNet.SendJoinState(slot);
                }
                joined[slot] = connected;
            }
        }
    }
}
