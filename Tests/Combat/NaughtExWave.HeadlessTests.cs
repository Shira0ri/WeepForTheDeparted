using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtExWave
{
    internal static void RunTargetGenerationTests()
    {
        var target = new NPC { active = true, whoAmI = 4 };
        if (
            !MatchesTarget(target, 5, 5)
            || MatchesTarget(target, 5, 6)
            || MatchesTarget(target, 0, 0)
        )
            throw new InvalidOperationException(
                "EX target generation did not isolate a reused slot."
            );

        var wave = (NaughtExWave)new NaughtExWave().NewInstance(new Projectile());
        wave.targetGeneration = 5;
        using var stream = new System.IO.MemoryStream();
        using var writer = new System.IO.BinaryWriter(stream);
        wave.WriteState(writer);
        stream.Position = 0;
        var replica = (NaughtExWave)new NaughtExWave().NewInstance(new Projectile());
        using var reader = new System.IO.BinaryReader(stream);
        replica.ReadState(reader, accepted: true);
        if (replica.targetGeneration != 5 || MatchesTarget(target, replica.targetGeneration, 6))
            throw new InvalidOperationException(
                "EX target generation did not survive replication."
            );
    }

    internal static void RunScratchLifetimeTests()
    {
        int savedMode = Main.netMode;
        NPC[] savedNpcs = Main.npc;
        Player savedOwner = Main.player[0];
        UnifiedRandom savedRandom = Main.rand;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.player[0] = new Player { active = true, whoAmI = 0 };
            Main.npc = new NPC[Main.maxNPCs];
            for (int i = 0; i < Main.npc.Length; i++)
                Main.npc[i] = new NPC { whoAmI = i };
            var wave = (NaughtExWave)new NaughtExWave().NewInstance(new Projectile { owner = 0 });
            NPC target = Main.npc[0];
            target.active = true;
            target.lifeMax = 100;
            target.realLife = -1;
            target.position = new Vector2(10000f, 0f);
            wave.ExecuteRandomBounceHit();
            bool emptyBounceReleased = candidateScratch.Count == 0 && seenAnchorScratch.Count == 0;

            target.position = Vector2.Zero;
            Main.rand = new FailingBounceRandom();
            bool threw = false;
            try
            {
                wave.ExecuteRandomBounceHit();
            }
            catch (InvalidOperationException ex)
                when (string.Equals(
                        ex.Message,
                        "Injected bounce selection failure.",
                        StringComparison.Ordinal
                    )
                )
            {
                threw = true;
            }
            if (!threw)
                throw new InvalidOperationException(
                    "Bounce did not reach random target selection."
                );
            if (candidateScratch.Count != 0 || seenAnchorScratch.Count != 0)
                throw new InvalidOperationException(
                    "EX scratch retained targets after interrupted bounce selection."
                );
            if (!emptyBounceReleased)
                throw new InvalidOperationException(
                    "EX scratch retained targets after empty bounce."
                );
        }
        finally
        {
            candidateScratch.Clear();
            seenAnchorScratch.Clear();
            Main.netMode = savedMode;
            Main.npc = savedNpcs;
            Main.player[0] = savedOwner;
            Main.rand = savedRandom;
        }
    }

    private sealed class FailingBounceRandom : UnifiedRandom
    {
        public override int Next(int maxValue)
        {
            if (maxValue != 1 || candidateScratch.Count != 1 || seenAnchorScratch.Count != 1)
                throw new InvalidOperationException(
                    "Bounce did not collect its target before selection."
                );
            throw new InvalidOperationException("Injected bounce selection failure.");
        }
    }
}
