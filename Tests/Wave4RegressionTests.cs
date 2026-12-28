using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

public static class Wave4RegressionTests
{
    public static void Run()
    {
        RunSessionAndRefTests();
        RunNpcGenerationResolverTests();
        DomainNet.RunWave4ClampAndSessionTests();
        RunLightConeGuardTests();
        RunSlashVisualPaletteRoundTripTests();
        RunSlashVisualClampAndZeroTimeTests();
        RunModCallFallbackBoundaryTests();
        NaughtClone.RunWave4ClonePacketTests();
        NaughtExWave.RunWave4ValidationTests();
        FleetingStepSystem.RunWave4RegressionTests();
        NihilityTimeStopNpc.RunWave4ResetTests();
        CrimsonKnotGlobalNpc.RunWave4RecycleTests();
        NaughtPlayer.RunWave4InputRebaseTests();
        NaughtPlayer.RunWave4TimerSyncTests();
        NaughtPlayer.RunWave4SessionTests();
        SlashedDreamUltimate.RunWave4FastReplicaTimingTests();
    }

    private static void RunSlashVisualPaletteRoundTripTests()
    {
        var src = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 4, timeLeft = 12 });
        src.MaxTime = 18;
        src.SlashRadius = 175f;
        src.SlashSpan = 2.7f;
        src.AnchorToOwner = false;
        src.VisualOnly = true;
        src.ColHot = new Vector3(1.0f, 0.94f, 0.98f);
        src.ColBright = new Vector3(0.95f, 0.14f, 0.32f);
        src.ColDeep = new Vector3(0.46f, 0.04f, 0.58f);
        src.ColDark = new Vector3(0.10f, 0.01f, 0.14f);

        using var ms = new System.IO.MemoryStream();
        using var writer = new System.IO.BinaryWriter(ms);
        src.WriteState(writer);
        ms.Position = 0;

        var dst = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 4, timeLeft = 18 });
        using var reader = new System.IO.BinaryReader(ms);
        dst.ReadState(reader, accepted: true);
        if (
            ms.Position != ms.Length
            || dst.MaxTime != 18
            || dst.Projectile.timeLeft != 12
            || dst.ColBright != src.ColBright
            || dst.ColDeep != src.ColDeep
            || dst.ColDark != src.ColDark
            || dst.ColHot != src.ColHot
        )
            throw new InvalidOperationException(
                "NaughtSlashVisual palette/timeLeft round-trip failed."
            );

        var bad = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 5, timeLeft = 18 });
        bad.ColBright = new Vector3(float.NaN, 0.1f, 0.2f);
        using var badMs = new System.IO.MemoryStream();
        using var badWriter = new System.IO.BinaryWriter(badMs);
        bad.WriteState(badWriter);
        badMs.Position = 0;
        Vector3 savedBright = dst.ColBright;
        using var badReader = new System.IO.BinaryReader(badMs);
        dst.ReadState(badReader, accepted: true);
        if (badMs.Position != badMs.Length || dst.ColBright != savedBright)
            throw new InvalidOperationException(
                "NaughtSlashVisual did not consume or reject invalid NaN palette."
            );
    }

    private static void RunSlashVisualClampAndZeroTimeTests()
    {
        var dst = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 4, timeLeft = 18 });
        var clampedLow = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 6, timeLeft = 10 });
        clampedLow.MaxTime = 0;
        using var lowMs = new System.IO.MemoryStream();
        using var lowWriter = new System.IO.BinaryWriter(lowMs);
        clampedLow.WriteState(lowWriter);
        lowMs.Position = 0;
        using var lowReader = new System.IO.BinaryReader(lowMs);
        dst.ReadState(lowReader, accepted: true);
        if (dst.MaxTime != 1)
            throw new InvalidOperationException(
                "NaughtSlashVisual.WriteState did not clamp MaxTime=0 to 1."
            );

        var clampedHigh = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 7, timeLeft = 10 });
        clampedHigh.MaxTime = 100_000;
        using var highMs = new System.IO.MemoryStream();
        using var highWriter = new System.IO.BinaryWriter(highMs);
        clampedHigh.WriteState(highWriter);
        highMs.Position = 0;
        using var highReader = new System.IO.BinaryReader(highMs);
        dst.ReadState(highReader, accepted: true);
        if (dst.MaxTime != ushort.MaxValue)
            throw new InvalidOperationException(
                "NaughtSlashVisual.WriteState did not clamp oversized MaxTime to ushort.MaxValue."
            );

        var zeroTime = (NaughtSlashVisual)
            new NaughtSlashVisual().NewInstance(new Projectile { identity = 8, timeLeft = 0 });
        zeroTime.MaxTime = 24;
        zeroTime.ColHot = new Vector3(0.2f, 0.3f, 0.4f);
        using var zeroMs = new System.IO.MemoryStream();
        using var zeroWriter = new System.IO.BinaryWriter(zeroMs);
        zeroTime.WriteState(zeroWriter);
        zeroMs.Position = 0;
        int savedMaxTime = dst.MaxTime;
        int savedTimeLeft = dst.Projectile.timeLeft;
        Vector3 savedHot = dst.ColHot;
        using var zeroReader = new System.IO.BinaryReader(zeroMs);
        dst.ReadState(zeroReader, accepted: true);
        if (
            zeroMs.Position != zeroMs.Length
            || dst.MaxTime != savedMaxTime
            || dst.Projectile.timeLeft != savedTimeLeft
            || dst.ColHot != savedHot
        )
            throw new InvalidOperationException(
                "NaughtSlashVisual.ReadState did not reject timeLeft == 0 before mutating state."
            );
    }

    private static void RunModCallFallbackBoundaryTests()
    {
        if (
            !WeepForTheDepartedMod.IsValidDebuffRemaining(120, 120, usedFallback: false)
            || WeepForTheDepartedMod.IsValidDebuffRemaining(119, 120, usedFallback: false)
            || WeepForTheDepartedMod.IsValidDebuffRemaining(121, 120, usedFallback: false)
        )
            throw new InvalidOperationException(
                "Non-fallback NotifyNpcDebuffAppliedV1 boundary failed."
            );
        if (
            !WeepForTheDepartedMod.IsValidDebuffRemaining(0, 120, usedFallback: true)
            || !WeepForTheDepartedMod.IsValidDebuffRemaining(120, 120, usedFallback: true)
            || WeepForTheDepartedMod.IsValidDebuffRemaining(121, 120, usedFallback: true)
            || WeepForTheDepartedMod.IsValidDebuffRemaining(
                0,
                WeepForTheDepartedMod.MaxFallbackDebuffTicks + 1,
                usedFallback: true
            )
        )
            throw new InvalidOperationException(
                "Fallback NotifyNpcDebuffAppliedV1 boundary failed."
            );
    }

    private static void RunSessionAndRefTests()
    {
        int savedMode = Main.netMode;
        Projectile[] savedProjs = Main.projectile;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.projectile = new Projectile[Main.maxProjectiles];
            for (int i = 0; i < Main.projectile.Length; i++)
                Main.projectile[i] = new Projectile { whoAmI = i };

            Projectile p = Main.projectile[0];
            p.active = true;
            p.owner = 0;
            p.identity = 7;
            p.type = ProjectileID.WoodenArrowFriendly;
            if (
                new WeepProjectileRef(0, 7, ProjectileID.WoodenArrowFriendly, 0).ResolveActive()
                != null
            )
                throw new InvalidOperationException("ResolveActive accepted generation 0.");
            if (
                WeepProjectileRef.MatchesGeneration(0, 0)
                || WeepProjectileRef.MatchesGeneration(5, 0)
                || WeepProjectileRef.MatchesGeneration(5, 6)
                || !WeepProjectileRef.MatchesGeneration(5, 5)
            )
                throw new InvalidOperationException(
                    "WeepProjectileRef.MatchesGeneration failed generation isolation."
                );
        }
        finally
        {
            Main.netMode = savedMode;
            Main.projectile = savedProjs;
        }
    }

    private static void RunNpcGenerationResolverTests()
    {
        int savedMode = Main.netMode;
        NPC[] savedNpcs = Main.npc;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.npc = new NPC[Main.maxNPCs];
            for (int i = 0; i < Main.npc.Length; i++)
                Main.npc[i] = new NPC { whoAmI = i };

            NPC npc0 = Main.npc[0];
            npc0.active = true;
            npc0.life = 100;

            NPC npc5 = Main.npc[5];
            npc5.active = true;
            npc5.life = 100;

            WeepNpcGeneration.SetResolver(null);
            if (
                WeepNpcGeneration.Get((NPC?)null) != 0u
                || WeepNpcGeneration.Get(npc0) != 0u
                || WeepNpcGeneration.Get(npc5) != 0u
                || WeepNpcGeneration.Get(0) != 0u
                || WeepNpcGeneration.Get(5) != 0u
                || WeepNpcGeneration.Get(-1) != 0u
                || WeepNpcGeneration.Get(Main.maxNPCs) != 0u
            )
                throw new InvalidOperationException(
                    "Unbound WeepNpcGeneration must fail closed to 0u."
                );

            WeepNpcGeneration.SetResolver(npc =>
            {
                if (ReferenceEquals(npc, npc0))
                    return 11u;
                return ReferenceEquals(npc, npc5) ? 55u : 0u;
            });

            if (
                WeepNpcGeneration.Get(npc0) != 11u
                || WeepNpcGeneration.Get(0) != 11u
                || WeepNpcGeneration.Get(npc5) != 55u
                || WeepNpcGeneration.Get(5) != 55u
                || WeepNpcGeneration.Get(-1) != 0u
                || WeepNpcGeneration.Get(Main.maxNPCs) != 0u
                || WeepNpcGeneration.Get((NPC?)null) != 0u
            )
                throw new InvalidOperationException(
                    "Bound WeepNpcGeneration did not resolve live NPC generations accurately."
                );

            var ref5 = WeepNpcRef.Of(5);
            if (ref5.Slot != 5 || ref5.Generation != 55u || !ReferenceEquals(ref5.Resolve(), npc5))
                throw new InvalidOperationException(
                    "WeepNpcRef did not capture or resolve non-zero NPC slot 5."
                );

            var target5 = WeepCueTarget.FromNpc(npc5);
            if (target5.WireNpcSlot != 5 || target5.Generation != 55u)
                throw new InvalidOperationException(
                    "WeepCueTarget.FromNpc did not capture non-zero NPC slot 5 generation."
                );

            // Sample/dummy NPC created with whoAmI == 0 running SetDefaults must not clobber slot 0.
            var sampleNpc = new NPC { whoAmI = 0 };
            new CrimsonKnotGlobalNpc().SetDefaults(sampleNpc);

            var ref0 = WeepNpcRef.Of(0);
            if (
                WeepNpcGeneration.Get(0) != 11u
                || WeepNpcGeneration.Get(npc0) != 11u
                || ref0.Generation != 11u
                || !ReferenceEquals(ref0.Resolve(), npc0)
                || WeepNpcGeneration.Get(sampleNpc) != 0u
            )
                throw new InvalidOperationException(
                    "Sample NPC at whoAmI == 0 clobbered live slot 0 generation."
                );
        }
        finally
        {
            WeepNpcGeneration.SetResolver(null);
            Main.netMode = savedMode;
            Main.npc = savedNpcs;
        }
    }

    private static void RunLightConeGuardTests()
    {
        if (AcheronLightConePlayer.ComputeSweetSpotRadiusPx(float.NaN, 1f) <= 0f)
            throw new InvalidOperationException("Sweet spot accepted NaN base radius.");
        if (AcheronLightConePlayer.ComputeSweetSpotRadiusPx(100f, float.PositiveInfinity) <= 0f)
            throw new InvalidOperationException("Sweet spot accepted Infinity scale.");
        if (AcheronLightConePlayer.ComputeProximityFactor(float.NaN, 100f) != 0f)
            throw new InvalidOperationException("Proximity factor accepted NaN distance.");
        if (AcheronLightConePlayer.ComputeProximityFactor(50f, float.NegativeInfinity) != 0f)
            throw new InvalidOperationException("Proximity factor accepted Infinity radius.");
    }
}
