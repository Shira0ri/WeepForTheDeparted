using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted
{
	public class WeepForTheDeparted : Mod
	{
		public override void HandlePacket(BinaryReader reader, int whoAmI) => WeepNet.Handle(reader, whoAmI);

		public override object Call(params object[] args)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient
				|| args is not ["NotifyNpcDebuffAppliedV1", Player caster, NPC root, int buffType,
				int previousRemainingTicks, int newRemainingTicks, bool usedFallback]
				|| !AttributedNpcDebuffSystem.IsBalefireBind(buffType)
				|| !CrimsonKnotGlobalNPC.IsDebuffTarget(root)
				|| (!usedFallback && AttributedNpcDebuffSystem.ReadRemaining(root, buffType) != newRemainingTicks))
				return false;

			return CrimsonKnotGlobalNPC.NotifyDebuffApplied(caster, root, buffType, previousRemainingTicks, newRemainingTicks);
		}
	}
}
