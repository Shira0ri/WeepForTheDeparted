using System;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Tests;

internal static class B03CalamityRipperLifecycleTests
{
    internal static void Run()
    {
        TestNaughtPlayerLifecycleClearsSuspendedPlayer();
        TestPostUpdateRunSpeedsClearsSuspendedFlagWhenNotInUltimate();
    }

    private static void TestNaughtPlayerLifecycleClearsSuspendedPlayer()
    {
        int savedNetMode = Main.netMode;
        int savedMyPlayer = Main.myPlayer;
        Player savedPlayer = Main.player[0];
        Projectile[]? savedProjectiles = Main.projectile;
        NPC[]? savedNpcs = Main.npc;
        try
        {
            var freshProjectiles = new Projectile[Main.maxProjectiles + 1];
            for (int i = 0; i < freshProjectiles.Length; i++)
                freshProjectiles[i] = new Projectile();
            Main.projectile = freshProjectiles;
            var freshNpcs = new NPC[Main.maxNPCs + 1];
            for (int i = 0; i < freshNpcs.Length; i++)
                freshNpcs[i] = new NPC();
            Main.npc = freshNpcs;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            DomainNet.Clear();

            var player = new Player
            {
                active = true,
                whoAmI = 0,
                statLife = 500,
                statLifeMax2 = 500,
            };
            Main.player[0] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
            naught.EnsureSession();

            ChrysosSuspendedStateHelper.BeginSuspendedRelease(player);
            Check(
                ChrysosSuspendedStateHelper.IsPlayerSuspended(player),
                "BeginSuspendedRelease must mark NaughtPlayer suspended."
            );
            naught.UpdateDead();
            Check(
                !ChrysosSuspendedStateHelper.IsPlayerSuspended(player),
                "UpdateDead must clear suspended player tracking."
            );

            AssertResetClearsSuspended(player, naught.OnRespawn, nameof(naught.OnRespawn));
            AssertResetClearsSuspended(player, naught.OnEnterWorld, nameof(naught.OnEnterWorld));
            AssertResetClearsSuspended(
                player,
                naught.PlayerDisconnect,
                nameof(naught.PlayerDisconnect)
            );
            AssertResetClearsSuspended(
                player,
                naught.ReleaseSuspendedStatePostUltimate,
                nameof(naught.ReleaseSuspendedStatePostUltimate)
            );
        }
        finally
        {
            ChrysosSuspendedStateHelper.ClearSuspendedPlayer(Main.player[0]);
            DomainNet.Clear();
            if (savedProjectiles is not null)
                Main.projectile = savedProjectiles;
            if (savedNpcs is not null)
                Main.npc = savedNpcs;
            Main.player[0] = savedPlayer;
            Main.myPlayer = savedMyPlayer;
            Main.netMode = savedNetMode;
        }
    }

    private static void AssertResetClearsSuspended(
        Player player,
        Action resetAction,
        string resetName
    )
    {
        ChrysosSuspendedStateHelper.LockSuspendedControls(player, lockedSlot: 0);
        Check(
            ChrysosSuspendedStateHelper.IsPlayerSuspended(player),
            $"LockSuspendedControls must mark player suspended before {resetName}."
        );
        resetAction();
        Check(
            !ChrysosSuspendedStateHelper.IsPlayerSuspended(player),
            $"{resetName} must clear suspended player tracking."
        );
    }

    private static void TestPostUpdateRunSpeedsClearsSuspendedFlagWhenNotInUltimate()
    {
        int savedNetMode = Main.netMode;
        int savedMyPlayer = Main.myPlayer;
        Player savedPlayer = Main.player[2];
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = 255;

            var player = new Player
            {
                active = true,
                whoAmI = 2,
                buffType = [BuffID.Wrath],
                buffTime = [300],
            };
            Main.player[2] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);

            // Simulate server-side suspended buff freeze, then Ultimate exit on PostUpdateRunSpeeds.
            ChrysosSuspendedStateHelper.FreezeBuffDurations(player);
            Check(
                player.buffTime[0] == 301 && ChrysosSuspendedStateHelper.IsPlayerSuspended(player),
                "Dedicated server FreezeBuffDurations must freeze buffs and mark player suspended."
            );

            naught.PostUpdateRunSpeeds();
            Check(
                !ChrysosSuspendedStateHelper.IsPlayerSuspended(player),
                "PostUpdateRunSpeeds when IsInUltimate is false must clear suspended player tracking."
            );
        }
        finally
        {
            ChrysosSuspendedStateHelper.ClearSuspendedPlayer(Main.player[2]);
            Main.player[2] = savedPlayer;
            Main.myPlayer = savedMyPlayer;
            Main.netMode = savedNetMode;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
