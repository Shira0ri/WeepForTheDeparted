using ChrysosLib;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Systems;

internal static class CrimsonKnotSystemBossReset
{
    internal static void OnBossFightStartedServer()
    {
        if (!WeepNet.Authority)
            return;

        ModContent.GetInstance<CrimsonKnotSystem>()?.ResetVanillaEoWState();
        ClearPreExistingCrimsonKnotsServer();
        ClearActiveKitProjectilesServer();

        for (int p = 0; p < Main.maxPlayers; p++)
        {
            Player? player = Main.player[p];
            if (player is { active: true } && player.TryGetModPlayer<NaughtPlayer>(out var np))
                ResetPlayerForBossStartServer(np);
        }
    }

    internal static void OnBossFightStartedClient()
    {
        CrimsonKnotTransferBeam.ClearClientBeams();
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile? proj = Main.projectile[i];
                if (
                    proj is { active: true, ModProjectile: WeepProjectile wp }
                    && wp.IsUltimateBossResetFirst
                )
                    wp.OnBossFightStartClear();
            }
        }

        for (int p = 0; p < Main.maxPlayers; p++)
        {
            Player? player = Main.player[p];
            if (player is { active: true } && player.TryGetModPlayer<NaughtPlayer>(out var np))
                ResetPlayerForBossStartClient(np);
        }
    }

    internal static void ResetPlayerForBossStartServer(NaughtPlayer np)
    {
        if (!WeepNet.Authority)
            return;

        DomainNet.AbortForBossStart(np);
        ReleaseMidUltIfActive(np);

        np.SlashedDream =
            ChrysosDebug.InfiniteUltEnergy && np.Player.active && !np.Player.dead
                ? NaughtPlayer.MaxSlashedDream
                : 0;
        np.OverflowDream = 0;
        np.ClearKitTimersForBossStart();

        int rainleafBuff = ModContent.BuffType<RainleafCooldownBuff>();
        if (rainleafBuff > 0 && np.Player.HasBuff(rainleafBuff))
        {
            np.Player.ClearBuff(rainleafBuff);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.PlayerBuffs, -1, -1, null, np.Player.whoAmI);
        }

        if (Main.netMode == NetmodeID.Server)
            np.PublishState(force: true);
    }

    internal static void ResetPlayerForBossStartClient(NaughtPlayer np)
    {
        ReleaseMidUltIfActive(np);
        np.UltLockedSlot = -1;
        np.ClientSync.Reset();
        np.Dash.ClearPreview();
        int rainleafBuff = ModContent.BuffType<RainleafCooldownBuff>();
        if (rainleafBuff > 0)
            np.Player.ClearBuff(rainleafBuff);
    }

    private static void ReleaseMidUltIfActive(NaughtPlayer np)
    {
        if (
            !np.NetSync.ReplicaUltimate
            && !np.IsUltVisualActive
            && !np.UltCameraLocked
            && !np.HasActiveSuspendedState
        )
            return;

        np.NetSync.ReplicaUltimate = false;
        np.ReleaseSuspendedStatePostUltimate();
        np.ResetUltVisualAndCameraState(immediateCamera: false);
        NihilityTimeStopSystem.Exit("SlashedDreamUltimate");
    }

    private static void ClearPreExistingCrimsonKnotsServer()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC? npc = Main.npc[i];
            if (
                npc is { active: true }
                && npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot)
                && knot.CrimsonKnotStacks > 0
            )
                knot.ClearCrimsonKnot();
        }
    }

    private static void ClearActiveKitProjectilesServer()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile? proj = Main.projectile[i];
            if (
                proj is { active: true, ModProjectile: WeepProjectile wp }
                && wp.IsUltimateBossResetFirst
                && wp.OnBossFightStartClear()
            )
                proj.Kill();
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile? proj = Main.projectile[i];
            if (
                proj is { active: true, ModProjectile: WeepProjectile wp }
                && !wp.IsUltimateBossResetFirst
                && wp.OnBossFightStartClear()
            )
                proj.Kill();
        }
    }
}
