using System;
using System.Linq;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc
{
    internal static void RunWave4RecycleTests()
    {
        var global = new CrimsonKnotGlobalNpc();
        var npc = new NPC { whoAmI = 0, active = true };
        global.CrimsonKnotStacks = 5;
        global.PopTimer = 8;
        global.HighestObservedHpRatio = 0.9f;
        global.WitheredRiverFallbackTimer = 40;
        global.Crucible.OverlapCount = 2;
        global.Crucible.OwnerWhoAmI = 0;
        global.Crucible.AccumulatedDot = 100f;
        global.Crucible.ExposedThisCycle = true;
        global.Crucible.DisplayedChargeRatio = 0.5f;
        global.Marionette.SharedDebuffs.Add(BuffID.OnFire);
        global.redOniBySession[42u] = 1;
        global.Crucible.Owners.Add(0);
        global.ResetTransientDebuffState();
        if (global.Crucible.Owners.Count != 0)
            throw new InvalidOperationException(
                "CrimsonKnotGlobalNpc.ResetTransientDebuffState leaked Crucible.Owners."
            );

        global.Crucible.OverlapCount = 2;
        global.Crucible.OwnerWhoAmI = 0;
        global.Crucible.AccumulatedDot = 100f;
        global.Crucible.ExposedThisCycle = true;
        global.Crucible.DisplayedChargeRatio = 0.5f;
        global.Crucible.Owners.Add(0);
        global.SetDefaults(npc);

        if (
            global.CrimsonKnotStacks != 0
            || global.PopTimer != 0
            || global.HighestObservedHpRatio != 0f
            || global.WitheredRiverFallbackTimer != 0
            || global.Crucible.OverlapCount != 0
            || global.Crucible.OwnerWhoAmI != -1
            || global.Crucible.AccumulatedDot != 0f
            || global.Crucible.ExposedThisCycle
            || global.Crucible.DisplayedChargeRatio != 0f
            || global.Marionette.SharedDebuffs.Count != 0
            || global.redOniBySession.Count != 0
            || global.Crucible.Owners.Count != 0
        )
            throw new InvalidOperationException(
                "CrimsonKnotGlobalNpc.SetDefaults leaked recycled entity state."
            );

        VerifyCrucibleOwnersAndPerFrameReset(global);
        VerifyCrucibleOwnerAndSegmentClear(global, npc);
        VerifyTruncatedExtraAiAndMarionetteIsolation(global, npc);
        VerifyStickyValidCrucibleOwner(global);
        VerifyNihilityProgressionAndBalanceStageTable();
    }

    private static void VerifyTruncatedExtraAiAndMarionetteIsolation(
        CrimsonKnotGlobalNpc global,
        NPC npc
    )
    {
        global.CrimsonKnotStacks = 3;
        using (var truncated = new System.IO.MemoryStream(new byte[] { 1, 2, 3 }))
        using (var reader = new System.IO.BinaryReader(truncated))
            global.ReceiveExtraAI(npc, null!, reader);
        if (global.CrimsonKnotStacks != 3)
            throw new InvalidOperationException(
                "Truncated ReceiveExtraAI mutated CrimsonKnotStacks."
            );

        Projectile[] savedProjectiles = Main.projectile;
        try
        {
            Main.projectile = new Projectile[Main.maxProjectiles];
            for (int i = 0; i < Main.projectile.Length; i++)
                Main.projectile[i] = new Projectile { active = false };
            if (
                CrimsonKnotMarionetteController.CollectShareCounts(
                    0,
                    0,
                    stackalloc int[Main.maxNPCs],
                    stackalloc int[Main.maxNPCs],
                    TryReadMarionetteClone
                ) != 0
            )
                throw new InvalidOperationException(
                    "CollectMarionetteShareCounts should return 0 when no clones are active."
                );
        }
        finally
        {
            Main.projectile = savedProjectiles;
        }
    }

    private static void VerifyCrucibleOwnersAndPerFrameReset(CrimsonKnotGlobalNpc global)
    {
        Player[] savedPlayers = Main.player;
        try
        {
            Main.player = new Player[Main.maxPlayers];
            for (int i = 0; i < Main.player.Length; i++)
                Main.player[i] = new Player { whoAmI = i };

            static bool IsValidOwner(int slot) => TryGetValidCrucibleOwner(slot, out _);
            global.Crucible.Owners.Add(0);
            if (
                global.Crucible.FindLowestValidOwner(IsValidOwner) != -1
                || global.Crucible.Owners.Count != 0
            )
                throw new InvalidOperationException(
                    "FindLowestValidOwner did not prune invalid owner slot."
                );

            Main.player[1].active = true;
            Main.player[1].dead = true;
            Main.player[2].active = true;
            Main.player[2].ghost = true;
            Main.player[3].active = true;
            if (
                CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(null)
                || CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(Main.player[0])
                || CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(Main.player[1])
                || CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(Main.player[2])
                || !CrimsonKnotCharmEngine.IsEligibleCruciblePlayer(Main.player[3])
            )
                throw new InvalidOperationException(
                    "IsEligibleCruciblePlayer did not enforce active && !dead && !ghost."
                );

            global.Crucible.Owners.Add(1);
            global.Crucible.Owners.Add(2);
            if (
                global.Crucible.FindLowestValidOwner(IsValidOwner) != -1
                || global.Crucible.Owners.Count != 0
            )
                throw new InvalidOperationException(
                    "FindLowestValidOwner did not filter dead/ghost owners."
                );

            VerifyPreserveLiveOwners(global);
        }
        finally
        {
            Main.player = savedPlayers;
        }
    }

    private static void VerifyPreserveLiveOwners(CrimsonKnotGlobalNpc global)
    {
        bool savedDownedGolem = NPC.downedGolemBoss;
        try
        {
            NPC.downedGolemBoss = true;
            var validOwner = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[3]);
            validOwner.EquippedCharms[1] = "ShadowCrucible";
            Main.player[4].active = true;
            var unequippedOwner = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[4]);
            NaughtPlayer? Resolve(Player p) =>
                p.whoAmI switch
                {
                    3 => validOwner,
                    4 => unequippedOwner,
                    _ => null,
                };
            bool IsValid(int slot) => TryGetValidCrucibleOwner(slot, out _, Resolve);

            global.Crucible.OverlapCount = 2;
            global.Crucible.Owners.Add(0);
            global.Crucible.Owners.Add(1);
            global.Crucible.Owners.Add(2);
            global.Crucible.Owners.Add(3);
            global.Crucible.Owners.Add(4);
            global.Crucible.Owners.Add(Main.maxPlayers);
            global.Crucible.ClearPerFrameState(preserveLiveOwners: true, IsValid);
            if (
                global.Crucible.OverlapCount != 0
                || global.Crucible.Owners.Count != 1
                || !global.Crucible.Owners.Contains(3)
            )
                throw new InvalidOperationException(
                    "ClearPerFrameState(preserveLiveOwners: true) did not preserve valid owner while pruning invalid owners."
                );

            global.Crucible.OverlapCount = 2;
            global.Crucible.Owners.Add(3);
            global.Crucible.ClearPerFrameState(preserveLiveOwners: false, static slot =>
                TryGetValidCrucibleOwner(slot, out _)
            );
            if (global.Crucible.OverlapCount != 0 || global.Crucible.Owners.Count != 0)
                throw new InvalidOperationException(
                    "ClearPerFrameState did not clear Crucible.Owners."
                );
        }
        finally
        {
            NPC.downedGolemBoss = savedDownedGolem;
        }
    }

    private static void VerifyCrucibleOwnerAndSegmentClear(CrimsonKnotGlobalNpc global, NPC npc)
    {
        int savedMode = Main.netMode;
        NPC[] savedNpcs = Main.npc;
        try
        {
            Main.npc = new NPC[Main.maxNPCs];
            for (int i = 0; i < Main.npc.Length; i++)
                Main.npc[i] = new NPC { whoAmI = i };
            global.Crucible.OverlapCount = 1;
            global.Crucible.OwnerWhoAmI = 0;
            global.Crucible.AccumulatedDot = 50f;
            global.Crucible.ExposedThisCycle = true;
            global.Crucible.DisplayedChargeRatio = 0.4f;
            global.Crucible.ClearState();
            if (
                global.Crucible.OverlapCount != 0
                || global.Crucible.OwnerWhoAmI != -1
                || global.Crucible.AccumulatedDot != 0f
                || global.Crucible.ExposedThisCycle
                || global.Crucible.DisplayedChargeRatio != 0f
                || global.Crucible.Owners.Count != 0
            )
                throw new InvalidOperationException("ClearState leaked crucible fields.");

            npc.buffType[0] = BuffID.OnFire;
            npc.buffTime[0] = 120;
            Main.netMode = NetmodeID.MultiplayerClient;
            global.Crucible.OverlapCount = 1;
            global.Crucible.OwnerWhoAmI = 0;
            global.Crucible.Owners.Add(0);
            global.Crucible.HandleOwnerDisconnect(
                npc,
                0,
                isAuthority: false,
                static slot => TryGetValidCrucibleOwner(slot, out _),
                ClearCrucibleOnAnchorAndSegments
            );
            if (
                global.Crucible.OwnerWhoAmI != -1
                || global.Crucible.OverlapCount != 0
                || global.Crucible.Owners.Count != 0
                || npc.FindBuffIndex(BuffID.OnFire) == -1
            )
                throw new InvalidOperationException(
                    "Non-authority disconnect did not clear tracking safely without DelBuff."
                );

            Main.npc[1].active = true;
            Main.npc[1].realLife = 0;
            Main.npc[1].buffType[0] = BuffID.OnFire;
            Main.npc[1].buffTime[0] = 120;
            CrimsonKnotCharmEngine.ClearCrucibleBuffsOnAnchorAndSegments(
                npc,
                crucibleDebuffType: BuffID.OnFire
            );
            if (
                npc.FindBuffIndex(BuffID.OnFire) != -1
                || Main.npc[1].FindBuffIndex(BuffID.OnFire) != -1
            )
                throw new InvalidOperationException(
                    "ClearCrucibleBuffsOnAnchorAndSegments did not remove debuff from anchor and segments."
                );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.npc = savedNpcs;
        }
    }

    private static void VerifyStickyValidCrucibleOwner(CrimsonKnotGlobalNpc global)
    {
        Player[] savedPlayers = Main.player;
        bool savedDownedGolem = NPC.downedGolemBoss;
        try
        {
            NPC.downedGolemBoss = true;
            Main.player = new Player[Main.maxPlayers];
            for (int i = 0; i < Main.player.Length; i++)
                Main.player[i] = new Player { whoAmI = i };

            Main.player[1].active = true;
            Main.player[3].active = true;
            var owner1 = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[1]);
            owner1.EquippedCharms[1] = "ShadowCrucible";
            var owner3 = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[3]);
            owner3.EquippedCharms[1] = "ShadowCrucible";
            NaughtPlayer? Resolve(Player p) =>
                p.whoAmI switch
                {
                    1 => owner1,
                    3 => owner3,
                    _ => null,
                };
            bool IsValid(int slot) => TryGetValidCrucibleOwner(slot, out _, Resolve);

            global.Crucible.ClearState();
            global.Crucible.RegisterOverlapOwner(3, IsValid);
            if (global.Crucible.OwnerWhoAmI != 3)
                throw new InvalidOperationException(
                    "RegisterOverlapOwner did not assign initial valid owner."
                );

            // Lower-slot player must NOT steal active valid owner's charge.
            global.Crucible.RegisterOverlapOwner(1, IsValid);
            if (global.Crucible.OwnerWhoAmI != 3 || !global.Crucible.Owners.Contains(1))
                throw new InvalidOperationException(
                    "Lower-slot player stole active valid Crucible owner."
                );

            // Once current owner dies, lower-slot valid owner may take over.
            Main.player[3].dead = true;
            global.Crucible.RegisterOverlapOwner(1, IsValid);
            if (global.Crucible.OwnerWhoAmI != 1)
                throw new InvalidOperationException(
                    "RegisterOverlapOwner did not reassign after previous owner died."
                );
        }
        finally
        {
            NPC.downedGolemBoss = savedDownedGolem;
            Main.player = savedPlayers;
        }
    }

    private static void VerifyNihilityProgressionAndBalanceStageTable()
    {
        int vanillaStageCount = Enum.GetValues<ChrysosVanillaStage>().Length;
        if (
            WeepBalance.VanillaBaseDamageTable.Length != vanillaStageCount
            || WeepBalance.VanillaBonusCritTable.Length != vanillaStageCount
        )
            throw new InvalidOperationException(
                $"Vanilla stage tables must have {vanillaStageCount} entries matching ChrysosVanillaStage."
            );

        foreach (
            string charmKey in NaughtCharmRuntime
                .CharmOrderTable.SelectMany(static slot => slot)
                .Where(static key => !string.IsNullOrEmpty(key))
        )
        {
            ChrysosVanillaStage req = NihilityProgression.GetCharmRequiredStage(charmKey);
            if (!Enum.IsDefined(req))
                throw new InvalidOperationException(
                    $"Charm '{charmKey}' has undefined required ChrysosVanillaStage {req}."
                );

            if (!NihilityProgression.IsCharmUnlockedForStage(charmKey, req))
                throw new InvalidOperationException(
                    $"Charm '{charmKey}' was locked at its required stage {req}."
                );

            if (
                req > ChrysosVanillaStage.PreBoss
                && NihilityProgression.IsCharmUnlockedForStage(
                    charmKey,
                    (ChrysosVanillaStage)((int)req - 1)
                )
            )
                throw new InvalidOperationException(
                    $"Charm '{charmKey}' unlocked before its required stage {req}."
                );
        }

        if (
            WeepBalance.Calamity.DashCooldownTicks != WeepBalance.Vanilla.DashCooldownTicks
            || WeepBalance.Calamity.BaseSwordDamage == WeepBalance.Vanilla.BaseSwordDamage
        )
            throw new InvalidOperationException(
                "WeepBalance.Calamity profile inheritance check failed."
            );
    }
}
