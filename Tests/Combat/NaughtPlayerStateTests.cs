using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Tests;

public static class NaughtPlayerStateTests
{
    public static void Run()
    {
        TestDashChargeAndRecastLifecycle();
        TestDashPreviewStepAndRollback();
        TestCharmLoadoutPersistenceAndGating();
        TestCharmRuntimeTimersAndTriggers();
        TestAuditCorrectnessGuards();
    }

    private static void TestDashChargeAndRecastLifecycle()
    {
        var dash = new NaughtDashState();
        dash.Reset();
        int maxCharges = WeepBalance.Active.DashMaxCharges;
        if (dash.Charges != maxCharges || !dash.CanCast(inUltimate: false, hasActiveDash: false))
            throw new InvalidOperationException("Fresh NaughtDashState was not castable.");
        if (
            dash.CanCast(inUltimate: true, hasActiveDash: false)
            || dash.CanCast(inUltimate: false, hasActiveDash: true)
        )
            throw new InvalidOperationException(
                "NaughtDashState ignored ultimate or active-dash lock."
            );

        int cooldownTicks = WeepBalance.Active.DashRecastWindowTicks + 40;
        int idx0 = dash.ConsumeCharge(
            effectiveCooldownTicks: cooldownTicks,
            effectiveRecastCooldownTicks: 6
        );
        if (
            idx0 != 0
            || dash.Charges != maxCharges - 1
            || dash.Cooldown != cooldownTicks
            || dash.RecastCooldown != 6
            || dash.RecastWindow <= 0
        )
            throw new InvalidOperationException("First ConsumeCharge state mismatch.");

        if (dash.CanCast(inUltimate: false, hasActiveDash: false))
            throw new InvalidOperationException("Dash allowed cast while recast debounce active.");

        if (
            dash.TickAuthority(frozen: true)
            || dash.RecastCooldown != 6
            || dash.Cooldown != cooldownTicks
        )
            throw new InvalidOperationException("Frozen TickAuthority mutated dash timers.");

        for (int i = 0; i < 6; i++)
        {
            if (dash.TickAuthority(frozen: false))
                throw new InvalidOperationException("Clone fuse triggered prematurely.");
        }
        if (!dash.CanCast(inUltimate: false, hasActiveDash: false))
            throw new InvalidOperationException("Dash did not unlock after recast debounce.");

        bool fuseTriggered = false;
        while (dash.RecastWindow > 0)
            fuseTriggered |= dash.TickAuthority(frozen: false);
        if (!fuseTriggered || dash.Charges != 0)
            throw new InvalidOperationException(
                "Expiring partial-charge recast window did not zero charges and trigger clone fuse."
            );

        while (dash.Cooldown > 0)
            dash.TickAuthority(frozen: false);
        if (dash.Charges != maxCharges)
            throw new InvalidOperationException(
                "Dash cooldown completion did not refill charges to max."
            );

        for (int c = 0; c < maxCharges; c++)
            dash.ConsumeCharge(effectiveCooldownTicks: 30, effectiveRecastCooldownTicks: 5);
        if (dash.Charges != 0 || dash.RecastCooldown != 0 || dash.RecastWindow != 0)
            throw new InvalidOperationException("Final dash charge did not clear recast state.");

        dash.EnforceServerRecastFloor();
        if (dash.RecastCooldown != 1)
            throw new InvalidOperationException(
                "EnforceServerRecastFloor did not enforce minimum recast debounce of 1."
            );
    }

    private static void TestDashPreviewStepAndRollback()
    {
        var dash = new NaughtDashState();
        var start = new Vector2(10f, 20f);
        var end = new Vector2(110f, 20f);
        var preVel = new Vector2(-2f, 4f);
        dash.BeginPreview(
            sequence: 7u,
            tick: 100u,
            start: start,
            end: end,
            direction: Vector2.UnitX,
            preDashVelocity: preVel
        );

        var mid = dash.StepPreview(
            currentTick: 104u,
            dashDuration: 8,
            cancelWithoutRollback: false
        );
        if (
            !mid.ApplyTransform
            || mid.RolledBack
            || mid.Position.X <= start.X
            || mid.Position.X >= end.X
            || mid.Direction != 1
        )
            throw new InvalidOperationException("Mid-dash preview interpolation failed.");

        var expired = dash.StepPreview(
            currentTick: 121u,
            dashDuration: 8,
            cancelWithoutRollback: false
        );
        if (
            !expired.ApplyTransform
            || !expired.RolledBack
            || expired.Position != start
            || expired.Velocity != preVel
            || dash.Preview != null
        )
            throw new InvalidOperationException("Expired dash preview did not roll back.");

        dash.BeginPreview(8u, 200u, start, end, Vector2.UnitX, preVel);
        var cancelled = dash.StepPreview(
            currentTick: 202u,
            dashDuration: 8,
            cancelWithoutRollback: true
        );
        if (cancelled.ApplyTransform || dash.Preview != null)
            throw new InvalidOperationException("Cancel without rollback did not clear preview.");
    }

    private static void TestCharmLoadoutPersistenceAndGating()
    {
        bool savedBoss1 = NPC.downedBoss1;
        bool savedBoss2 = NPC.downedBoss2;
        bool savedBoss3 = NPC.downedBoss3;
        try
        {
            NPC.downedBoss1 = true;
            NPC.downedBoss2 = false;
            NPC.downedBoss3 = false;

            var charms = new NaughtCharmRuntime();
            if (charms.SetPreference(0, "FleetingStep", singlePlayer: true))
                throw new InvalidOperationException(
                    "SinglePlayer SetPreference requested net send."
                );
            if (!charms.HasSoul("FleetingStep") || !charms.HasCharm("FleetingStep"))
                throw new InvalidOperationException("Unlocked Soul charm did not activate.");

            if (!charms.SetPreference(0, "StillWater", singlePlayer: false))
                throw new InvalidOperationException(
                    "Multiplayer SetPreference did not request net send."
                );
            if (
                !string.Equals(charms.Equipped[0], "FleetingStep", StringComparison.Ordinal)
                || charms.PreferredLoadout is null
            )
                throw new InvalidOperationException(
                    "Multiplayer SetPreference mutated Equipped directly."
                );

            var saved = charms.CaptureSaveKeys();
            if (
                saved.Count != 3
                || !string.Equals(saved[0], "StillWater", StringComparison.Ordinal)
            )
                throw new InvalidOperationException(
                    "CaptureSaveKeys did not prefer PreferredLoadout."
                );

            charms.LoadSavedKeys(["FleetingStep", "RetiredCharmKey", "KarmaSever"]);
            if (
                !string.Equals(charms.Equipped[0], "FleetingStep", StringComparison.Ordinal)
                || charms.Equipped[1].Length != 0
                || !string.Equals(charms.Equipped[2], "KarmaSever", StringComparison.Ordinal)
            )
                throw new InvalidOperationException("LoadSavedKeys failed validation.");

            var orig = new NaughtCharmRuntime.CharmLoadout(2, 3, 4);
            using var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                orig.Write(bw);
            ms.Position = 0;
            using var br = new BinaryReader(ms);
            var decoded = NaughtCharmRuntime.CharmLoadout.Read(br);
            if (!decoded.Valid || decoded != orig)
                throw new InvalidOperationException("CharmLoadout wire round-trip failed.");

            // ApplyUnlockedLoadout strips locked charms (StillWater, ShadowMarionette, KarmaSever) to empty.
            charms.ApplyUnlockedLoadout(new NaughtCharmRuntime.CharmLoadout(2, 2, 1));
            if (
                !string.Equals(charms.Equipped[0], "FleetingStep", StringComparison.Ordinal)
                || charms.Equipped[1].Length != 0
                || charms.Equipped[2].Length != 0
            )
                throw new InvalidOperationException(
                    "ApplyUnlockedLoadout did not strip locked charms while keeping unlocked ones."
                );
        }
        finally
        {
            NPC.downedBoss1 = savedBoss1;
            NPC.downedBoss2 = savedBoss2;
            NPC.downedBoss3 = savedBoss3;
        }
    }

    private static void TestCharmRuntimeTimersAndTriggers()
    {
        bool savedBoss1 = NPC.downedBoss1;
        bool savedBoss2 = NPC.downedBoss2;
        bool savedBoss3 = NPC.downedBoss3;
        bool savedHardMode = Main.hardMode;
        bool savedMech1 = NPC.downedMechBoss1;
        bool savedMech2 = NPC.downedMechBoss2;
        bool savedPlant = NPC.downedPlantBoss;
        bool savedEmpress = NPC.downedEmpressOfLight;
        try
        {
            NPC.downedBoss1 = true;
            NPC.downedBoss2 = true;
            NPC.downedBoss3 = true;
            Main.hardMode = true;
            NPC.downedMechBoss1 = true;
            NPC.downedMechBoss2 = true;
            NPC.downedPlantBoss = true;
            NPC.downedEmpressOfLight = true;

            var charms = new NaughtCharmRuntime();
            VerifyRainleafAndStillWater(charms);
            VerifyRedOniAndFleetingStep(charms);
            VerifyMarionetteAndE2Passive(charms);
        }
        finally
        {
            NPC.downedBoss1 = savedBoss1;
            NPC.downedBoss2 = savedBoss2;
            NPC.downedBoss3 = savedBoss3;
            Main.hardMode = savedHardMode;
            NPC.downedMechBoss1 = savedMech1;
            NPC.downedMechBoss2 = savedMech2;
            NPC.downedPlantBoss = savedPlant;
            NPC.downedEmpressOfLight = savedEmpress;
        }
    }

    private static void VerifyRainleafAndStillWater(NaughtCharmRuntime charms)
    {
        charms.Equipped[0] = "Rainleaf";
        charms.TickRainleafAuthority(
            frozen: false,
            naughtActive: true,
            inUltimate: false,
            playerAlive: true,
            prevStatLife: 200,
            currentStatLife: 40,
            thresholdHp: 50,
            out bool immuneNoBlink,
            out bool shouldTrigger
        );
        if (immuneNoBlink || !shouldTrigger)
            throw new InvalidOperationException("Rainleaf failed to trigger on threshold cross.");

        // Draining-at-threshold path via TookAuthoritativeHurtThisTick + unconditional flag clear.
        charms.TookAuthoritativeHurtThisTick = true;
        charms.TickRainleafAuthority(
            frozen: false,
            naughtActive: true,
            inUltimate: false,
            playerAlive: true,
            prevStatLife: 40,
            currentStatLife: 40,
            thresholdHp: 50,
            out _,
            out bool hurtTrigger
        );
        if (!hurtTrigger || charms.TookAuthoritativeHurtThisTick)
            throw new InvalidOperationException(
                "Rainleaf failed draining-at-threshold trigger or leaked hurt flag."
            );

        if (
            !charms.CanAcceptServerRainleafRequest(true, true, false, 40, 50, true)
            || charms.CanAcceptServerRainleafRequest(false, true, false, 40, 50, true)
            || charms.CanAcceptServerRainleafRequest(true, true, false, 60, 50, true)
        )
            throw new InvalidOperationException("CanAcceptServerRainleafRequest guard mismatch.");

        charms.ActivateVoidPhasing();
        if (
            !charms.IsPhaseImmune
            || charms.VoidPhasingTimer <= 0
            || charms.VoidPhasingCooldown <= 0
            || charms.CanAcceptServerRainleafRequest(true, true, false, 40, 50, true)
        )
            throw new InvalidOperationException(
                "ActivateVoidPhasing did not set timer and cooldown."
            );

        charms.Equipped[0] = "StillWater";
        if (charms.TickStillWaterAuthority(true, naughtActive: false, serverLostLife: true))
            throw new InvalidOperationException(
                "Still Water should not reset or tick while Naught is inactive."
            );
        for (int i = 0; i < WeepBalance.StillWaterFocusDurationTicks; i++)
        {
            if (
                charms.TickStillWaterAuthority(
                    playerAlive: true,
                    naughtActive: true,
                    serverLostLife: false
                )
            )
                throw new InvalidOperationException(
                    "Still Water reset unexpectedly without life loss."
                );
        }
        if (!charms.IsStillWaterActive(naughtActive: true))
            throw new InvalidOperationException(
                "Still Water did not activate after full focus duration."
            );
        if (!charms.TickStillWaterAuthority(true, naughtActive: true, serverLostLife: true))
            throw new InvalidOperationException(
                "Still Water did not signal reset on server life loss."
            );
        if (!charms.ResetStillWaterOnDamage() || charms.StillWaterFocusTimer != 0)
            throw new InvalidOperationException(
                "Still Water ResetOnDamage did not report active and clear."
            );
    }

    private static void VerifyMarionetteAndE2Passive(NaughtCharmRuntime charms)
    {
        charms.Equipped[1] = "ShadowMarionette";
        if (charms.TickMarionetteCycleAuthority(frozen: false, playerAlive: true, activeClones: 0))
            throw new InvalidOperationException("Marionette triggered with 0 clones.");
        for (int i = 0; i < WeepBalance.MarionetteCycleIntervalTicks - 1; i++)
        {
            if (charms.TickMarionetteCycleAuthority(false, true, activeClones: 2))
                throw new InvalidOperationException("Marionette fired early.");
        }
        if (charms.TickMarionetteCycleAuthority(frozen: true, playerAlive: true, activeClones: 2))
            throw new InvalidOperationException("Marionette fired while frozen.");
        if (!charms.TickMarionetteCycleAuthority(false, true, activeClones: 2))
            throw new InvalidOperationException("Marionette did not fire at interval.");
        if (charms.MarionetteCycleTimer != 0)
            throw new InvalidOperationException("Marionette timer did not reset after fire.");

        charms.MarkE2CombatActivity();
        charms.E2CombatActivityTimer = 1;
        int interval = WeepBalance.Active.E2PassiveDreamIntervalTicks;
        for (int i = 0; i < interval - 1; i++)
        {
            if (charms.TickE2PassiveDreamAuthority(false, true, true, true, bossNearby: true))
                throw new InvalidOperationException("E2 passive Dream granted early.");
        }
        if (charms.TickE2PassiveDreamAuthority(true, true, true, true, bossNearby: true))
            throw new InvalidOperationException("E2 passive Dream granted while frozen.");
        if (!charms.TickE2PassiveDreamAuthority(false, true, true, true, bossNearby: true))
            throw new InvalidOperationException("E2 passive Dream did not grant at interval.");

        charms.E2PassiveDreamTimer = 10;
        if (
            charms.TickE2PassiveDreamAuthority(
                false,
                true,
                true,
                naughtActive: false,
                bossNearby: true
            )
            || charms.E2PassiveDreamTimer != 0
        )
            throw new InvalidOperationException(
                "E2 passive Dream did not reset when Naught became inactive."
            );
    }

    private static void VerifyRedOniAndFleetingStep(NaughtCharmRuntime charms)
    {
        charms.MarkRedOniBossEncounterTriggered();
        charms.ArmRedOniKnotPrimed();
        if (charms.CanTriggerRedOniBossEncounter || !charms.RedOniKnotPrimed)
            throw new InvalidOperationException("Red Oni encounter/primed flags did not latch.");
        for (int i = 0; i < WeepBalance.RedOniEncounterResetTicks; i++)
            charms.TickRedOniBossEncounterReset(frozen: false, anyBossAlive: false);
        if (!charms.CanTriggerRedOniBossEncounter || charms.RedOniKnotPrimed)
            throw new InvalidOperationException(
                "Red Oni encounter/primed flags did not reset after timeout."
            );

        charms.Equipped[0] = "FleetingStep";
        charms.FleetingStepSlowTimer = 2;
        if (
            charms.TickCharmBuffTimersAuthority(frozen: false, playerAlive: true, inUltimate: false)
        )
            throw new InvalidOperationException("Fleeting Step expired with 1 tick left.");
        if (
            !charms.TickCharmBuffTimersAuthority(
                frozen: false,
                playerAlive: true,
                inUltimate: false
            )
        )
            throw new InvalidOperationException("Fleeting Step did not signal expiry at 0.");

        charms.FleetingStepSlowTimer = 5;
        charms.ClientRainleafGraceTicks = 10;
        if (
            !charms.ResetTransientTimers()
            || charms.IsPhaseImmune
            || charms.FleetingStepSlowTimer != 0
        )
            throw new InvalidOperationException("ResetTransientTimers did not clear charm state.");
    }

    private static void TestAuditCorrectnessGuards()
    {
        int prevItemType = WeepProjectileKinds.NaughtItemType;
        try
        {
            WeepProjectileKinds.NaughtItemType = 0;
            if (WeepProjectileKinds.IsNaughtItemType(0))
                throw new InvalidOperationException(
                    "IsNaughtItemType must reject ItemID.None (0) even when unregistered."
                );

            WeepProjectileKinds.NaughtItemType = 42;
            if (
                !WeepProjectileKinds.IsNaughtItemType(42) || WeepProjectileKinds.IsNaughtItemType(0)
            )
                throw new InvalidOperationException(
                    "IsNaughtItemType failed positive registered item matching."
                );
        }
        finally
        {
            WeepProjectileKinds.NaughtItemType = prevItemType;
        }

        var input = new NaughtInputState();
        NaughtInputState.RemoteInputDecision first = input.AcceptRemoteInput(
            sequence: 1u,
            buttons: 1,
            aim: Vector2.Zero,
            mountedCenter: Vector2.Zero,
            currentTick: 10u,
            isServer: false
        );
        if (!first.Accepted)
            throw new InvalidOperationException("Initial remote input should be accepted.");

        NaughtInputState.RemoteInputDecision clientJump = input.AcceptRemoteInput(
            sequence: 200u,
            buttons: 1,
            aim: Vector2.Zero,
            mountedCenter: Vector2.Zero,
            currentTick: 12u,
            isServer: false
        );
        if (
            clientJump.Accepted
            || clientJump.RequestResync
            || input.HasInputResync
            || input.LastInputResyncTick != 0
        )
            throw new InvalidOperationException(
                "Non-server AcceptRemoteInput must not request resync or mutate resync throttle."
            );

        NaughtInputState.RemoteInputDecision serverJump = input.AcceptRemoteInput(
            sequence: 201u,
            buttons: 1,
            aim: Vector2.Zero,
            mountedCenter: Vector2.Zero,
            currentTick: 12u,
            isServer: true
        );
        if (
            serverJump.Accepted
            || !serverJump.RequestResync
            || !input.HasInputResync
            || input.LastInputResyncTick != 12u
        )
            throw new InvalidOperationException(
                "Server AcceptRemoteInput failed to request resync and record throttle tick."
            );

        var sync = new NaughtNetSyncState();
        var validPacket = new NaughtNetSyncState.PlayerStatePacketData(
            Revision: 1u,
            LoadoutAck: 0u,
            InputAck: 0u,
            DashAck: 0u,
            Flags: 0,
            Loadout: new NaughtCharmRuntime.CharmLoadout(0, 0, 0),
            Dream: 0,
            Overflow: 0,
            DashCharges: 0
        );
        if (sync.CanAcceptPlayerState(0u, in validPacket))
            throw new InvalidOperationException("CanAcceptPlayerState must reject session 0.");
        if (!sync.CanAcceptPlayerState(1u, in validPacket))
            throw new InvalidOperationException(
                "CanAcceptPlayerState rejected valid non-zero session packet."
            );
    }
}
