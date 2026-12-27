using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class NaughtSureHitAndE4Tests
{
    internal static void Run()
    {
        TestHeldSwingDoubleHitModifyAndTracking();
        TestE4DomainShredAndDefenseCap();
    }

    private static void TestHeldSwingDoubleHitModifyAndTracking()
    {
        Player? previousPlayer = Main.player[0];
        int previousNetMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            var owner = new Player
            {
                whoAmI = 0,
                active = true,
                position = new Vector2(100f, 100f),
                width = 20,
                height = 42,
            };
            Main.player[0] = owner;

            var projectile = new Projectile { active = true, owner = 0 };
            var swing = (NaughtHeldSwing)new NaughtHeldSwing().NewInstance(projectile);
            var slash = new NaughtHeldSwing.ActiveSlash { Beat = 3, DomainRed = false };
            swing.ActiveSlashes.Add(slash);

            var target = new NPC
            {
                whoAmI = 7,
                active = true,
                life = 1000,
                position = new Vector2(160f, 100f),
                width = 32,
                height = 48,
            };

            Check(!swing.HasHitNPC(target.whoAmI), "Target should start unhit.");

            // Single-channel arc hit (no prior Sure-Hit): FinalDamage stays 1.0f.
            NPC.HitModifiers firstArc = new() { FinalDamage = StatModifier.Default };
            swing.ModifyHitNPC(target, ref firstArc);
            Check(
                MathF.Abs(firstArc.FinalDamage.ApplyTo(1f) - 1f) < 0.0001f,
                "Arc hit without prior Sure-Hit should deal 100% damage."
            );

            // Simulate Beat 4 Sure-Hit landing first: registers SureHitTargets without blocking arc echo.
            Check(slash.SureHitTargets.Add(target.whoAmI), "First Sure-Hit should register.");
            Check(
                !slash.SureHitTargets.Add(target.whoAmI),
                "Duplicate Sure-Hit on same beat must reject."
            );
            Check(swing.HasHitNPC(target.whoAmI), "HasHitNPC must see Sure-Hit targets.");

            // Arc hit after Sure-Hit on the same slash scales by SureHitDoubleHitMult.
            NPC.HitModifiers echoArc = new() { FinalDamage = StatModifier.Default };
            swing.ModifyHitNPC(target, ref echoArc);
            float expectedEcho = WeepBalance.SureHitDoubleHitMult;
            Check(
                MathF.Abs(echoArc.FinalDamage.ApplyTo(1f) - expectedEcho) < 0.0001f,
                $"Arc double-hit echo expected {expectedEcho}, got {echoArc.FinalDamage.ApplyTo(1f)}."
            );

            Check(
                slash.ArcHitTargets.Add(target.whoAmI),
                "Blade arc echo should register independently."
            );
            Check(!slash.ArcHitTargets.Add(target.whoAmI), "Duplicate blade arc hit must reject.");
        }
        finally
        {
            Main.player[0] = previousPlayer;
            Main.netMode = previousNetMode;
        }
    }

    private static void TestE4DomainShredAndDefenseCap()
    {
        float e4UltMult = WeepBalance.E4UltimateDamageMult;
        Check(
            MathF.Abs(e4UltMult - 1.18f) < 0.0001f,
            $"E4UltimateDamageMult expected 1.18f, got {e4UltMult}."
        );
        Check(
            MathF.Abs(WeepBalance.ActiveDomainDrShredFraction(false) - 0.10f) < 0.0001f
                && MathF.Abs(WeepBalance.ActiveDomainDrShredFraction(true) - 0.15f) < 0.0001f,
            "E4 DR shred upgrade mismatch."
        );
        Check(
            MathF.Abs(WeepBalance.ActiveDomainDefenseShredFraction(false) - 0.45f) < 0.0001f
                && MathF.Abs(WeepBalance.ActiveDomainDefenseShredFraction(true) - 0.75f) < 0.0001f,
            "E4 DEF shred upgrade mismatch."
        );
        Check(
            WeepBalance.ActiveDomainShredDurationTicks(false) == 180
                && WeepBalance.ActiveDomainShredDurationTicks(true) == 540,
            "E4 linger duration upgrade mismatch."
        );

        // Verify 0%-DR DEF shred path (45% base -> 75% E4) with clean static unregister in finally.
        bool simulatedE4 = false;
        var npc = new NPC
        {
            active = true,
            life = 100,
            realLife = -1,
        };
        npc.buffType[0] = BuffID.Bleeding;
        npc.buffTime[0] = 180;

        try
        {
            ChrysosCombatModifierSystem.RegisterDynamicDamageReductionShredBuff(
                BuffID.Bleeding,
                () => WeepBalance.ActiveDomainDrShredFraction(simulatedE4),
                () => WeepBalance.ActiveDomainDefenseShredFraction(simulatedE4)
            );

            float baseDefMult = ChrysosCombatModifierSystem.GetDefenseShredMultiplier(npc);
            Check(
                MathF.Abs(baseDefMult - (1f - 0.45f)) < 0.0001f,
                $"Base 0%-DR DEF shred expected 0.55, got {baseDefMult}."
            );

            simulatedE4 = true;
            float e4DefMult = ChrysosCombatModifierSystem.GetDefenseShredMultiplier(npc);
            Check(
                MathF.Abs(e4DefMult - (1f - 0.75f)) < 0.0001f,
                $"E4 0%-DR DEF shred expected 0.25, got {e4DefMult}."
            );
        }
        finally
        {
            ChrysosCombatModifierSystem.UnregisterDamageReductionShredBuff(BuffID.Bleeding);
        }

        Check(
            MathF.Abs(ChrysosCombatModifierSystem.GetDefenseShredMultiplier(npc) - 1f) < 0.0001f,
            "UnregisterDamageReductionShredBuff must fully restore neutral defense multiplier."
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
