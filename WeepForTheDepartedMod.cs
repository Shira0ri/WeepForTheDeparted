using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted;

public class WeepForTheDepartedMod : Mod
{
    public override void Load() => WeepCompatibility.Load();

    public override void Unload() => WeepCompatibility.Unload();

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        ArgumentNullException.ThrowIfNull(reader);
        WeepNet.Handle(reader, whoAmI);
    }

    public override object Call(params object[] args)
    {
        if (args is ["BeginIncomingPeelV2"])
            return true;
        if (args is ["GetIncomingPeelV2", NPC target])
            return CrimsonKnotGlobalNpc.HasWitheredRiverDebuff(target)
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
            || !AttributedNpcDebuffSystem.IsBalefireBind(buffType)
            || !CrimsonKnotGlobalNpc.IsDebuffTarget(root)
            || (
                !usedFallback
                && AttributedNpcDebuffSystem.ReadRemaining(root, buffType) != newRemainingTicks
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
