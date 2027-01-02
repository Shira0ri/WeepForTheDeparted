using System;
using System.IO;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted;

public class WeepForTheDepartedMod : Mod
{
    internal const int MaxFallbackDebuffTicks = 60 * 60 * 5;

    public override void Load()
    {
        WeepModRuntime.Bind(() => GetPacket(), Logger);
        WeepCompatibility.Load();
        ChrysosBossTracker.SubscribeBossFightStarted(
            CrimsonKnotSystemBossReset.OnBossFightStartedServer
        );
        ChrysosBossTracker.SubscribeBossFightStartedClient(
            CrimsonKnotSystemBossReset.OnBossFightStartedClient
        );
    }

    public override void Unload()
    {
        ChrysosBossTracker.UnsubscribeBossFightStarted(
            CrimsonKnotSystemBossReset.OnBossFightStartedServer
        );
        ChrysosBossTracker.UnsubscribeBossFightStartedClient(
            CrimsonKnotSystemBossReset.OnBossFightStartedClient
        );
        OctoboltVolleyController.ClearStaticScratch();
        WeepProjectileKinds.Clear();
        WeepBalance.AdvanceWorldGeneration();
        WeepCompatibility.Unload();
        WeepModRuntime.Clear();
    }

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        ArgumentNullException.ThrowIfNull(reader);
        WeepNet.Handle(reader, whoAmI);
    }

    internal static bool IsValidDebuffRemaining(
        int actualRemainingTicks,
        int newRemainingTicks,
        bool usedFallback
    ) =>
        usedFallback
            ? actualRemainingTicks <= newRemainingTicks
                && newRemainingTicks <= MaxFallbackDebuffTicks
            : actualRemainingTicks == newRemainingTicks;

    public override object Call(params object[] args)
    {
        if (args is ["BeginIncomingPeelV2"])
            return true;
        if (args is ["GetIncomingPeelV2", NPC target])
            return target is { active: true } && CrimsonKnotGlobalNpc.HasWitheredRiverDebuff(target)
                ? WeepBalance.Active.WitheredRiverDrPeel
                : 0f;

        if (
            Main.netMode == NetmodeID.MultiplayerClient
            || args
                is not [
                    "NotifyNpcDebuffAppliedV1",
                    Player caster,
                    NPC root,
                    int buffType,
                    int previousRemainingTicks,
                    int newRemainingTicks,
                    bool usedFallback,
                ]
            || caster is not { active: true }
            || !AttributedNpcDebuffSystem.IsSharedDebuff(buffType)
            || !CrimsonKnotGlobalNpc.IsDebuffTarget(root)
            || previousRemainingTicks < 0
            || newRemainingTicks <= previousRemainingTicks
            || !IsValidDebuffRemaining(
                AttributedNpcDebuffSystem.ReadRemaining(root, buffType),
                newRemainingTicks,
                usedFallback
            )
        )
            return false;

        return CrimsonKnotGlobalNpc.NotifyDebuffApplied(
            caster,
            root,
            buffType,
            previousRemainingTicks,
            newRemainingTicks
        );
    }
}
