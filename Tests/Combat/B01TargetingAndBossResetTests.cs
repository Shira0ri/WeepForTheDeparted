using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Tests;

internal static class B01TargetingAndBossResetTests
{
    internal static void Run()
    {
        TestOctoboltBlastSelectsClosestAnchor();
        TestDomainAbortEndsMechanicsWhilePlayingCloseWave();
        TestBossStartResetWipesStateAndReleasesMidUltCleanly();
        TestMpClientBossStartReleasesReplicaUltimateAndGrantsInvuln();
    }

    private static void TestOctoboltBlastSelectsClosestAnchor()
    {
        NPC[] saved = SnapshotNpcs();
        Player savedPlayer = Main.player[0];
        int savedMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            ClearNpcs();
            Main.player[0] = new Player
            {
                active = true,
                whoAmI = 0,
                position = new Vector2(1000f, 1000f),
            };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[0]);

            NPC closeNormal = PutNpc(
                0,
                NPCID.Zombie,
                200,
                200,
                Main.player[0].MountedCenter + new Vector2(96f, 0f)
            );
            NPC farBoss = PutNpc(
                1,
                NPCID.EyeofCthulhu,
                5000,
                5000,
                Main.player[0].MountedCenter + new Vector2(800f, 0f)
            );
            farBoss.boss = true;

            NPC? selected = naught.FindCycleSlashTarget(Main.player[0].MountedCenter);
            Check(
                ReferenceEquals(selected, closeNormal),
                "Octobolt Flash RMB Blast initial anchor must target closest enemy rather than skipping to a far boss."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.player[0] = savedPlayer;
            RestoreNpcs(saved);
        }
    }

    private static void TestDomainAbortEndsMechanicsWhilePlayingCloseWave()
    {
        int savedMode = Main.netMode;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            DomainNet.Clear();
            Main.player[0] = new Player { active = true, whoAmI = 0 };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[0]);
            naught.EnsureSession();

            DomainNet.Toggle(naught);
            Check(DomainNet.IsFullActive(0), "Opened domain must be mechanically active.");

            DomainNet.AbortForBossStart(naught);
            Check(
                !DomainNet.IsActive(0)
                    && !DomainNet.IsFullActive(0)
                    && !DomainNet.Contains(0, Main.player[0].Center),
                "AbortForBossStart must immediately end domain mechanics."
            );

            // Wire round-trip must preserve MechanicallyEnded + Phase 3 closing wave
            using var ms = new MemoryStream();
            using (var writer = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                var field = new DomainNet.Field
                {
                    Session = naught.NetworkSession,
                    Phase = 3,
                    MechanicallyEnded = true,
                    Start = WeepNet.Tick,
                    PhaseDuration = DomainNet.ScalePhaseDuration(45),
                    StartRadius = DomainNet.MaxRadius,
                    Origin = Vector2.Zero,
                    CloseCenter = Vector2.Zero,
                };
                DomainNet.WriteState(writer, 0, field, revision: 99, tick: WeepNet.Tick);
            }

            ms.Position = 0;
            DomainNet.Clear();
            using (var reader = new BinaryReader(ms))
                DomainNet.Receive(reader);

            Check(
                !DomainNet.IsActive(0) && !DomainNet.Contains(0, Vector2.Zero),
                "Received MechanicallyEnded closing domain must remain mechanically inactive."
            );
        }
        finally
        {
            DomainNet.Clear();
            Main.netMode = savedMode;
            Main.player[0] = savedPlayer;
        }
    }

    private static void TestBossStartResetWipesStateAndReleasesMidUltCleanly()
    {
        int savedMode = Main.netMode;
        int savedMyPlayer = Main.myPlayer;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            DomainNet.Clear();
            Main.player[0] = new Player
            {
                active = true,
                whoAmI = 0,
                immune = false,
                immuneTime = 0,
            };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[0]);
            naught.EnsureSession();

            DomainNet.Toggle(naught);
            naught.SlashedDream = 7;
            naught.OverflowDream = 2;
            naught.DomainCooldown = 300;
            naught.ExFollowUpCooldown = 180;
            naught.UltimateRecastCooldown = 120;
            naught.VoidPhasingCooldown = 600;
            naught.MarkRedOniBossEncounterTriggered();
            naught.NetSync.ReplicaUltimate = true;
            naught.BeginUltCamera(Vector2.Zero, Vector2.Zero);

            CrimsonKnotSystemBossReset.ResetPlayerForBossStartServer(naught);

            Check(
                naught.SlashedDream == 0 && naught.OverflowDream == 0,
                "Boss-start reset must zero SlashedDream and OverflowDream."
            );
            Check(
                naught.DomainCooldown == 0
                    && naught.ExFollowUpCooldown == 0
                    && naught.UltimateRecastCooldown == 0
                    && naught.VoidPhasingCooldown == 0,
                "Boss-start reset must refresh offensive and defensive cooldowns."
            );
            Check(
                naught.CanTriggerRedOniBossEncounter(),
                "Boss-start reset must clear RedOniBossEncounterTriggered before passives run."
            );
            Check(
                !naught.NetSync.ReplicaUltimate && !DomainNet.IsActive(0),
                "Boss-start reset must clear ReplicaUltimate and end domain mechanics."
            );
            Check(
                Main.player[0].immune
                    && Main.player[0].immuneTime >= ChrysosLibTuning.PostSuspendedInvulnTicks,
                "Mid-Ult boss-start abort must grant base post-exit invulnerability grace frames."
            );
        }
        finally
        {
            DomainNet.Clear();
            Main.netMode = savedMode;
            Main.myPlayer = savedMyPlayer;
            Main.player[0] = savedPlayer;
        }
    }

    private static void TestMpClientBossStartReleasesReplicaUltimateAndGrantsInvuln()
    {
        int savedMode = Main.netMode;
        int savedMyPlayer = Main.myPlayer;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            Main.player[0] = new Player
            {
                active = true,
                whoAmI = 0,
                immune = false,
                immuneTime = 0,
            };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[0]);
            naught.NetSync.ReplicaUltimate = true;
            naught.BeginUltCamera(Vector2.Zero, Vector2.Zero);

            CrimsonKnotSystemBossReset.ResetPlayerForBossStartClient(naught);

            Check(
                !naught.NetSync.ReplicaUltimate && !naught.UltCameraLocked,
                "MP client boss-start reset must clear ReplicaUltimate and release camera lock."
            );
            Check(
                Main.player[0].immune
                    && Main.player[0].immuneTime >= ChrysosLibTuning.PostSuspendedInvulnTicks,
                "MP client boss-start reset must grant post-exit invulnerability when aborting Ultimate."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.myPlayer = savedMyPlayer;
            Main.player[0] = savedPlayer;
        }
    }

    private static NPC PutNpc(int slot, int type, int life, int lifeMax, Vector2 center)
    {
        var npc = new NPC
        {
            active = true,
            whoAmI = slot,
            type = type,
            life = life,
            lifeMax = lifeMax,
            width = 32,
            height = 32,
            realLife = -1,
        };
        npc.Center = center;
        Main.npc[slot] = npc;
        return npc;
    }

    private static NPC[] SnapshotNpcs()
    {
        var copy = new NPC[Main.npc.Length];
        Array.Copy(Main.npc, copy, copy.Length);
        return copy;
    }

    private static void ClearNpcs()
    {
        for (int i = 0; i < Main.npc.Length; i++)
            Main.npc[i] = new NPC { active = false, whoAmI = i };
    }

    private static void RestoreNpcs(NPC[] saved) => Array.Copy(saved, Main.npc, saved.Length);

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
