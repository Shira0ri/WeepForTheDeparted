using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class B07RedOniReworkTests
{
    private static readonly int TestNaughtItemType = ItemID.Count + 77;

    internal static void Run()
    {
        TestProfilesUniformlyConfigureFiveDreamAndFiveKnots();
        TestBossStartResetOrdersWipeBeforeRedOniOpener();
        TestBossStartRedOniRespectsGuards();
        TestOnEnterWorldAndOnRespawnDoNotTriggerRedOni();
        TestSelectRedOniRailWinnerPrioritizesBossAndAnchor();
        TestSelectRedOniRailWinnerTieBreaksHpDistanceAndFiltersInvalid();
        TestRailPayloadDeliveryAdditiveCapAndWhiffPreservation();
        TestLifecyclePersistsThroughUltAndExpiresAfterGrace();
        TestLifecycleClearsOnDeathDisconnectWorldAndClientReset();
        TestMpSyncRoundTripsRedOniKnotPrimedBit();
        TestMpSyncAcceptsFlagBitBounds();
        TestMilestonesRemovedFromGlobalNpcAndCues();
    }

    private static void TestProfilesUniformlyConfigureFiveDreamAndFiveKnots()
    {
        Check(
            WeepBalance.Vanilla.RedOniOpenerDream == 5
                && WeepBalance.Vanilla.RedOniOpenerKnots == 5,
            "Vanilla profile must configure RedOniOpenerDream=5 and RedOniOpenerKnots=5."
        );
        Check(
            WeepBalance.Calamity.RedOniOpenerDream == 5
                && WeepBalance.Calamity.RedOniOpenerKnots == 5,
            "Calamity profile must configure RedOniOpenerDream=5 and RedOniOpenerKnots=5."
        );
    }

    private static void TestBossStartResetOrdersWipeBeforeRedOniOpener()
    {
        int savedMode = Main.netMode;
        int savedMyPlayer = Main.myPlayer;
        bool savedBoss1 = NPC.downedBoss1;
        int savedNaughtItem = WeepProjectileKinds.NaughtItemType;
        Player savedPlayer = Main.player[0];
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.dedServ = true;
            DomainNet.Clear();
            WeepProjectileKinds.NaughtItemType = TestNaughtItemType;
            NPC.downedBoss1 = true;

            Player player = CreatePlayerWithNaught(hasNaught: true);
            Main.player[0] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
            naught.EnsureSession();
            naught.SlashedDream = 7;
            naught.OverflowDream = 2;

            CrimsonKnotSystemBossReset.ResetPlayerForBossStartServer(naught);
            CrimsonKnotSystemBossReset.ResetPlayerForBossStartClient(naught);

            Check(
                naught.SlashedDream == WeepBalance.Active.RedOniOpenerDream
                    && naught.OverflowDream == 0
                    && naught.RedOniKnotPrimed
                    && !naught.CanTriggerRedOniBossEncounter(),
                "SinglePlayer boss-start (server reset followed by client reset) must wipe meters first (7->0), arm Red Oni (5 Dream + RedOniKnotPrimed), and preserve RedOniKnotPrimed across the client callback."
            );
        }
        finally
        {
            DomainNet.Clear();
            Main.netMode = savedMode;
            Main.myPlayer = savedMyPlayer;
            Main.dedServ = savedDedServ;
            NPC.downedBoss1 = savedBoss1;
            WeepProjectileKinds.NaughtItemType = savedNaughtItem;
            Main.player[0] = savedPlayer;
        }
    }

    private static void TestBossStartRedOniRespectsGuards()
    {
        int savedMode = Main.netMode;
        int savedMyPlayer = Main.myPlayer;
        bool savedBoss1 = NPC.downedBoss1;
        int savedNaughtItem = WeepProjectileKinds.NaughtItemType;
        Player savedPlayer = Main.player[0];
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.dedServ = true;
            DomainNet.Clear();
            WeepProjectileKinds.NaughtItemType = TestNaughtItemType;

            AssertBossStartDoesNotArm(downedBoss1: true, hasNaught: false, dead: false);
            AssertBossStartDoesNotArm(downedBoss1: false, hasNaught: true, dead: false);
            AssertBossStartDoesNotArm(downedBoss1: true, hasNaught: true, dead: true);
        }
        finally
        {
            DomainNet.Clear();
            Main.netMode = savedMode;
            Main.myPlayer = savedMyPlayer;
            Main.dedServ = savedDedServ;
            NPC.downedBoss1 = savedBoss1;
            WeepProjectileKinds.NaughtItemType = savedNaughtItem;
            Main.player[0] = savedPlayer;
        }
    }

    private static void AssertBossStartDoesNotArm(bool downedBoss1, bool hasNaught, bool dead)
    {
        NPC.downedBoss1 = downedBoss1;
        Player player = CreatePlayerWithNaught(hasNaught);
        player.dead = dead;
        Main.player[0] = player;
        var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
        naught.SlashedDream = 6;
        CrimsonKnotSystemBossReset.ResetPlayerForBossStartServer(naught);
        Check(
            naught.SlashedDream == 0 && !naught.RedOniKnotPrimed,
            "Red Oni must not trigger when missing A2 unlock, Naught inventory, or living state."
        );
    }

    private static void TestOnEnterWorldAndOnRespawnDoNotTriggerRedOni()
    {
        int savedMode = Main.netMode;
        bool savedBoss1 = NPC.downedBoss1;
        int savedNaughtItem = WeepProjectileKinds.NaughtItemType;
        Player savedPlayer = Main.player[0];
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            NPC.downedBoss1 = true;
            WeepProjectileKinds.NaughtItemType = TestNaughtItemType;

            Player player = CreatePlayerWithNaught(hasNaught: true);
            Main.player[0] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);

            naught.OnEnterWorld();
            Check(
                naught.SlashedDream == 0 && !naught.RedOniKnotPrimed,
                "OnEnterWorld must never trigger Red Oni opener."
            );

            naught.Charms.ArmRedOniKnotPrimed();
            naught.OnRespawn();
            Check(
                naught.SlashedDream == 0 && !naught.RedOniKnotPrimed,
                "OnRespawn must clear primed state and must never trigger Red Oni opener."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.dedServ = savedDedServ;
            NPC.downedBoss1 = savedBoss1;
            WeepProjectileKinds.NaughtItemType = savedNaughtItem;
            Main.player[0] = savedPlayer;
        }
    }

    private static void TestSelectRedOniRailWinnerPrioritizesBossAndAnchor()
    {
        NPC?[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            Vector2 ownerCenter = new(1000f, 1000f);

            // 1. Boss at higher whoAmI beats higher-HP, closer normal enemy at slot 0.
            NPC lowSlotNormal = PutNpc(
                0,
                NPCID.Zombie,
                life: 10000,
                lifeMax: 10000,
                ownerCenter + new Vector2(80f, 0f)
            );
            NPC highSlotBoss = PutNpc(
                25,
                NPCID.EyeofCthulhu,
                life: 2000,
                lifeMax: 2800,
                ownerCenter + new Vector2(600f, 0f),
                boss: true
            );

            NPC? winner = CrimsonKnotTargeting.SelectRedOniRailWinner(
                [lowSlotNormal, highSlotBoss],
                ownerCenter
            );
            Check(
                ReferenceEquals(winner, highSlotBoss),
                "Boss must beat higher-HP closer normal enemy regardless of whoAmI slot order."
            );

            // 2. Boss segment resolves to boss anchor and beats normal enemy.
            NPC wormHead = PutNpc(
                10,
                NPCID.TheDestroyer,
                life: 50000,
                lifeMax: 80000,
                ownerCenter + new Vector2(900f, 0f),
                boss: true
            );
            NPC wormBody = PutNpc(
                2,
                NPCID.TheDestroyerBody,
                life: 50000,
                lifeMax: 80000,
                ownerCenter + new Vector2(300f, 0f),
                realLife: 10
            );
            NPC? wormWinner = CrimsonKnotTargeting.SelectRedOniRailWinner(
                [lowSlotNormal, wormBody],
                ownerCenter
            );
            Check(
                ReferenceEquals(wormWinner, wormHead),
                "Boss segment must resolve to its knot anchor and beat non-boss targets."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestSelectRedOniRailWinnerTieBreaksHpDistanceAndFiltersInvalid()
    {
        NPC?[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            Vector2 ownerCenter = new(1000f, 1000f);

            // 1. Among non-bosses, highest current HP beats closer lower-HP enemy.
            NPC closerWeak = PutNpc(
                1,
                NPCID.Zombie,
                life: 300,
                lifeMax: 500,
                ownerCenter + new Vector2(100f, 0f)
            );
            NPC fartherStrong = PutNpc(
                12,
                NPCID.Zombie,
                life: 900,
                lifeMax: 900,
                ownerCenter + new Vector2(500f, 0f)
            );
            NPC? hpWinner = CrimsonKnotTargeting.SelectRedOniRailWinner(
                [closerWeak, fartherStrong],
                ownerCenter
            );
            Check(
                ReferenceEquals(hpWinner, fartherStrong),
                "Among non-bosses, highest current HP must win regardless of slot order."
            );

            // 2. Among equal-HP non-bosses, closest distance to wielder wins.
            NPC fartherEqual = PutNpc(
                3,
                NPCID.Zombie,
                life: 600,
                lifeMax: 600,
                ownerCenter + new Vector2(450f, 0f)
            );
            NPC closerEqual = PutNpc(
                18,
                NPCID.Zombie,
                life: 600,
                lifeMax: 600,
                ownerCenter + new Vector2(150f, 0f)
            );
            NPC? distWinner = CrimsonKnotTargeting.SelectRedOniRailWinner(
                [fartherEqual, closerEqual],
                ownerCenter
            );
            Check(
                ReferenceEquals(distWinner, closerEqual),
                "Among equal-HP non-bosses, closest enemy to owner must win."
            );

            // 3. Dead/inactive, friendly, and low-HP prop (lifeMax <= 5) NPCs are ignored.
            NPC deadBoss = PutNpc(
                4,
                NPCID.EyeofCthulhu,
                life: 0,
                lifeMax: 2800,
                ownerCenter + new Vector2(60f, 0f),
                boss: true
            );
            NPC friendly = PutNpc(
                5,
                NPCID.Guide,
                life: 250,
                lifeMax: 250,
                ownerCenter + new Vector2(40f, 0f)
            );
            friendly.friendly = true;
            NPC lowHpProp = PutNpc(
                6,
                NPCID.BurningSphere,
                life: 1,
                lifeMax: 1,
                ownerCenter + new Vector2(20f, 0f)
            );
            NPC? filteredWinner = CrimsonKnotTargeting.SelectRedOniRailWinner(
                [deadBoss, friendly, lowHpProp],
                ownerCenter
            );
            Check(
                filteredWinner == null,
                "Dead, friendly, and low-HP prop NPCs must not be selected as Red Oni rail winners."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestRailPayloadDeliveryAdditiveCapAndWhiffPreservation()
    {
        int savedMode = Main.netMode;
        bool savedDedServ = Main.dedServ;
        NPC?[] savedNpcs = SnapshotAndClearNpcs();
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            Player player = CreatePlayerWithNaught(hasNaught: true);
            Main.player[0] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
            naught.Charms.ArmRedOniKnotPrimed();

            // Whiffing (empty targets) preserves RedOniKnotPrimed.
            Check(
                !naught.TryConsumeRedOniRailPayload(Array.Empty<NPC>()) && naught.RedOniKnotPrimed,
                "Whiffing Void-Rending Slash must not consume RedOniKnotPrimed."
            );

            // Immune/0-damage rail strike never invokes OnRailExecutionHit or consumes RedOniKnotPrimed.
            var stubHost = new StubRailHost { KnotStacks = 2 };
            NPC boss = PutNpc(
                6,
                NPCID.EyeofCthulhu,
                life: 3000,
                lifeMax: 3000,
                player.MountedCenter + new Vector2(200f, 0f),
                boss: true
            );
            NaughtHeldSwingSureHitExecutor.NotifyRailExecutionIfApplicable(
                stubHost,
                boss,
                damageDone: 0,
                isRailExecution: true
            );
            Check(
                stubHost.RailHitCalls == 0 && naught.RedOniKnotPrimed,
                "0-damage immune rail hit must not trigger rail callbacks or consume RedOniKnotPrimed."
            );

            // Rail damage modifiers read pre-Red-Oni knots (2 stacks => 1.10x) before Red Oni adds +5.
            var mods = new NPC.HitModifiers();
            NaughtHeldSwingSureHitExecutor.ApplyRailExecutionModifiers(stubHost, boss, ref mods);
            float expectedMult = 1f + (2 * WeepBalance.SureHitRailKnotBonusPerStack);
            Check(
                Math.Abs(mods.FinalDamage.Multiplicative - expectedMult) < 0.0001f,
                "Rail damage calculation must use pre-Red-Oni knot stacks before post-hit +5 delivery."
            );

            // Simulate post-hit additive knot delivery on a boss with 2 existing stacks -> 7, and cap at 9.
            var knotData = new CrimsonKnotGlobalNpc();
            knotData.AddCrimsonKnot(boss, 2, player.whoAmI);
            Check(knotData.CrimsonKnotStacks == 2, "Pre-existing knot count setup failed.");

            NPC? deliveredTarget = null;
            int deliveredCount = 0;
            bool consumed = naught.TryConsumeRedOniRailPayload([boss], (winner, count) =>
            {
                deliveredTarget = winner;
                deliveredCount = count;
                knotData.AddCrimsonKnot(winner, count, player.whoAmI);
            });
            Check(
                consumed
                    && !naught.RedOniKnotPrimed
                    && ReferenceEquals(deliveredTarget, boss)
                    && deliveredCount == WeepBalance.Active.RedOniOpenerKnots
                    && knotData.CrimsonKnotStacks == 7,
                "Valid rail hit must consume RedOniKnotPrimed and add +5 Crimson Knots (2 -> 7)."
            );

            // Second cash-in attempt after consumption must be ignored.
            Check(
                !naught.TryConsumeRedOniRailPayload([boss], (_, _) => deliveredCount = -1)
                    && deliveredCount == WeepBalance.Active.RedOniOpenerKnots,
                "Consumed RedOniKnotPrimed must not fire a second time."
            );

            // Re-arm and verify additive delivery clamps at MaxKnotStacks (7 + 5 -> 9).
            naught.Charms.ArmRedOniKnotPrimed();
            naught.TryConsumeRedOniRailPayload([boss], (winner, count) =>
                knotData.AddCrimsonKnot(winner, count, player.whoAmI)
            );
            Check(
                knotData.CrimsonKnotStacks == CrimsonKnotGlobalNpc.MaxKnotStacks,
                "Additive Red Oni knots must clamp at MaxKnotStacks (9)."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.dedServ = savedDedServ;
            Main.player[0] = savedPlayer;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestLifecyclePersistsThroughUltAndExpiresAfterGrace()
    {
        int savedMode = Main.netMode;
        bool savedDedServ = Main.dedServ;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            Player player = CreatePlayerWithNaught(hasNaught: true);
            Main.player[0] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);

            // 1. Persists through Ultimate cast if unspent.
            naught.Charms.MarkRedOniBossEncounterTriggered();
            naught.Charms.ArmRedOniKnotPrimed();
            naught.NetSync.ReplicaUltimate = true;
            naught.Charms.TickCharmBuffTimersAuthority(
                frozen: false,
                playerAlive: true,
                inUltimate: true
            );
            naught.NetSync.ReplicaUltimate = false;
            Check(
                naught.RedOniKnotPrimed,
                "RedOniKnotPrimed must persist through an Ultimate cast if unspent."
            );

            // 2. Grace window ticks down when no boss is alive and resets if a boss is alive.
            for (int i = 0; i < WeepBalance.RedOniEncounterResetTicks - 1; i++)
                naught.Charms.TickRedOniBossEncounterReset(frozen: false, anyBossAlive: false);
            Check(
                naught.RedOniKnotPrimed,
                "RedOniKnotPrimed must remain armed before grace window completes."
            );
            naught.Charms.TickRedOniBossEncounterReset(frozen: false, anyBossAlive: true);
            for (int i = 0; i < WeepBalance.RedOniEncounterResetTicks - 1; i++)
                naught.Charms.TickRedOniBossEncounterReset(frozen: false, anyBossAlive: false);
            Check(
                naught.RedOniKnotPrimed,
                "Seeing an active boss must reset the boss-end grace counter."
            );
            naught.Charms.TickRedOniBossEncounterReset(frozen: false, anyBossAlive: false);
            Check(
                !naught.RedOniKnotPrimed && naught.CanTriggerRedOniBossEncounter(),
                "Completing boss-end grace window must clear RedOniKnotPrimed and encounter flag."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.dedServ = savedDedServ;
            Main.player[0] = savedPlayer;
        }
    }

    private static void TestLifecycleClearsOnDeathDisconnectWorldAndClientReset()
    {
        int savedMode = Main.netMode;
        bool savedDedServ = Main.dedServ;
        NPC?[] savedNpcs = SnapshotAndClearNpcs();
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            Player player = CreatePlayerWithNaught(hasNaught: true);
            Main.player[0] = player;
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);

            // 1. Death clears RedOniKnotPrimed.
            naught.Charms.ArmRedOniKnotPrimed();
            naught.UpdateDead();
            Check(!naught.RedOniKnotPrimed, "UpdateDead must clear RedOniKnotPrimed.");

            // 2. Disconnect clears RedOniKnotPrimed.
            naught.Charms.ArmRedOniKnotPrimed();
            naught.PlayerDisconnect();
            Check(!naught.RedOniKnotPrimed, "PlayerDisconnect must clear RedOniKnotPrimed.");

            // 3. OnEnterWorld clears RedOniKnotPrimed.
            naught.Charms.ArmRedOniKnotPrimed();
            naught.OnEnterWorld();
            Check(!naught.RedOniKnotPrimed, "OnEnterWorld must clear RedOniKnotPrimed.");

            // 4. Client boss-start reset must NOT clobber freshly-replicated RedOniKnotPrimed
            // (in MP, PlayerState from server PublishState arrives before SyncBossFightStarted;
            // in SP, client callback runs immediately after server callback).
            naught.Charms.ArmRedOniKnotPrimed();
            CrimsonKnotSystemBossReset.ResetPlayerForBossStartClient(naught);
            Check(
                naught.RedOniKnotPrimed,
                "ResetPlayerForBossStartClient must preserve authoritative/replicated RedOniKnotPrimed."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.dedServ = savedDedServ;
            Main.player[0] = savedPlayer;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestMpSyncRoundTripsRedOniKnotPrimedBit()
    {
        int savedMode = Main.netMode;
        bool savedDedServ = Main.dedServ;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.dedServ = true;

            var serverSync = new NaughtNetSyncState();
            var serverCharms = new NaughtCharmRuntime();
            var serverDash = new NaughtDashState();
            serverCharms.ArmRedOniKnotPrimed();

            bool publishedArmed = serverSync.TryPrepareStatePublish(
                toWho: -1,
                force: false,
                tick: 10u,
                playerActive: true,
                inUltimate: false,
                domainActive: false,
                serverCharms,
                slashedDream: 5,
                overflowDream: 0,
                serverDash,
                ultimateRecastCooldown: 0,
                domainCooldown: 0,
                domainHoldTimer: 0,
                out ReadOnlySpan<byte> armedState,
                out ReadOnlySpan<ushort> armedTimers
            );
            Check(
                publishedArmed && (armedState[0] & 8) != 0,
                "TryPrepareStatePublish must set bit 8 when RedOniKnotPrimed is true."
            );

            Player replicaPlayer = CreatePlayerWithNaught(hasNaught: true);
            Main.player[0] = replicaPlayer;
            var replica = (NaughtPlayer)new NaughtPlayer().NewInstance(replicaPlayer);

            RoundTripPacketToReplica(
                serverSync,
                10u,
                armedState,
                armedTimers,
                replica,
                session: 1u
            );
            Check(
                replica.RedOniKnotPrimed && replica.SlashedDream == 5,
                "Replica must apply RedOniKnotPrimed=true and SlashedDream=5 from PlayerState packet."
            );

            // Clearing RedOniKnotPrimed must mark state dirty even without force=true.
            serverCharms.ClearRedOniKnotPrimed();
            bool publishedCleared = serverSync.TryPrepareStatePublish(
                toWho: -1,
                force: false,
                tick: 11u,
                playerActive: true,
                inUltimate: false,
                domainActive: false,
                serverCharms,
                slashedDream: 5,
                overflowDream: 0,
                serverDash,
                ultimateRecastCooldown: 0,
                domainCooldown: 0,
                domainHoldTimer: 0,
                out ReadOnlySpan<byte> clearedState,
                out ReadOnlySpan<ushort> clearedTimers
            );
            Check(
                publishedCleared && (clearedState[0] & 8) == 0,
                "Consuming RedOniKnotPrimed must trigger dirty state publish with bit 8 cleared."
            );

            RoundTripPacketToReplica(
                serverSync,
                11u,
                clearedState,
                clearedTimers,
                replica,
                session: 1u
            );
            Check(
                !replica.RedOniKnotPrimed,
                "Replica must clear RedOniKnotPrimed when bit 8 is cleared."
            );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.dedServ = savedDedServ;
            Main.player[0] = savedPlayer;
        }
    }

    private static void TestMpSyncAcceptsFlagBitBounds()
    {
        var syncValidator = new NaughtNetSyncState();
        var maxValidFlags = new NaughtNetSyncState.PlayerStatePacketData(
            Revision: 1u,
            LoadoutAck: 0u,
            InputAck: 0u,
            DashAck: 0u,
            Flags: 15,
            Loadout: new NaughtCharmRuntime.CharmLoadout(0, 0, 0),
            Dream: 5,
            Overflow: 0,
            DashCharges: 0
        );
        var invalidFlags = maxValidFlags with { Flags = 16 };
        Check(
            syncValidator.CanAcceptPlayerState(1u, in maxValidFlags)
                && !syncValidator.CanAcceptPlayerState(1u, in invalidFlags),
            "CanAcceptPlayerState must accept Flags <= 15 (with RedOniKnotPrimed bit) and reject >= 16."
        );
    }

    private static void TestMilestonesRemovedFromGlobalNpcAndCues()
    {
        Type globalNpcType = typeof(CrimsonKnotGlobalNpc);
        const BindingFlags PublicMembers =
            BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        Check(
            globalNpcType.GetMethod("EvaluateRedOniMilestones", PublicMembers) == null
                && globalNpcType.GetField("RedOniThresholds", PublicMembers) == null
                && globalNpcType.GetMethod("TriggerMilestoneFeedback", PublicMembers) == null,
            "Legacy Red Oni boss HP-threshold milestone members must be completely removed."
        );
        Check(
            !Enum.IsDefined(typeof(WeepCueId), "RedOniMilestone"),
            "WeepCueId.RedOniMilestone must be removed."
        );
    }

    private static void RoundTripPacketToReplica(
        NaughtNetSyncState serverSync,
        uint tick,
        ReadOnlySpan<byte> state,
        ReadOnlySpan<ushort> timers,
        NaughtPlayer replica,
        uint session
    )
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            serverSync.WritePlayerStatePayload(writer, tick, 0u, 0u, state, timers);

        stream.Position = 0;
        Span<ushort> decodedTimers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];
        NaughtNetSyncState.PlayerStatePacketData decoded;
        using (var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            decoded = NaughtNetSyncState.ReadPlayerStatePayload(reader, decodedTimers);

        replica.ApplyReceivedPlayerState(session, in decoded, decodedTimers);
    }

    private sealed class StubRailHost : NaughtHeldSwingSureHitExecutor.IHost
    {
        public bool IsExecutingSureHit { get; set; }
        public int KnotStacks { get; set; }
        public int RailHitCalls { get; private set; }

        public int GetRailKnotStacks(NPC target) => KnotStacks;

        public void OnSureHitApplied(
            NaughtHeldSwingActiveSlash slash,
            NPC target,
            NPC.HitInfo hit,
            int damageDone
        ) { }

        public void OnRailExecutionHit(NPC target, int damageDone) => RailHitCalls++;

        public void OnRailExecutionBatchCompleted(IReadOnlyList<NPC> struckTargets) { }

        public void TriggerMiniCut(NPC target, float cutAngle, int durationTicks) { }

        public void TriggerRailBand(
            NPC target,
            Vector2 originWorld,
            Vector2 aimDir,
            bool inDomain
        ) { }
    }

    private static Player CreatePlayerWithNaught(bool hasNaught)
    {
        var player = new Player
        {
            active = true,
            whoAmI = 0,
            position = new Vector2(1000f, 1000f),
            width = 20,
            height = 42,
        };
        if (hasNaught)
            player.inventory[0] = new Item { type = TestNaughtItemType, stack = 1 };
        return player;
    }

    private static NPC PutNpc(
        int slot,
        int type,
        int life,
        int lifeMax,
        Vector2 center,
        bool boss = false,
        int realLife = -1
    )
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
            boss = boss,
            realLife = realLife,
            chaseable = true,
        };
        npc.Center = center;
        Main.npc[slot] = npc;
        return npc;
    }

    private static NPC?[] SnapshotAndClearNpcs()
    {
        var saved = new NPC?[Main.maxNPCs];
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            saved[i] = Main.npc[i];
            Main.npc[i] = new NPC { active = false, whoAmI = i };
        }
        return saved;
    }

    private static void RestoreNpcs(NPC?[] saved)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
            Main.npc[i] = saved[i];
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
