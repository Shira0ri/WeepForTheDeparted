using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Shaders
{
	[Autoload(Side = ModSide.Client)]
	public sealed class ShaderLoader : ModSystem
	{
		private enum Slot
		{
			Slash, Flow, BlackHoleSky, NihilityDomain, WorldGrade, FinaleWound,
			FinaleBlade, Dismember, FlowerBloom, SheathFlash, CrimsonKnot,
			BloodLotus, BloodBlossomNeedle, VoidHorizon, SyncCrossSlash,
			ThunderCore, WitheredRiver, UltQuad, NaughtSlashArc, Count
		}

		private static readonly Asset<Effect>[] slots = new Asset<Effect>[(int)Slot.Count];
		private static readonly bool[] attempted = new bool[(int)Slot.Count];

		private static Effect Get(Slot slot, string relativePath)
		{
			if (Main.dedServ)
				return null;

			int index = (int)slot;
			if (!attempted[index])
			{
				attempted[index] = true;
				try
				{
					slots[index] = ChrysosShaderLoader.LoadShader(ModContent.GetInstance<WeepForTheDeparted>(), relativePath);
				}
				catch (Exception ex)
				{
					ModContent.GetInstance<WeepForTheDeparted>()?.Logger.Warn($"Failed to load shader {relativePath}: {ex.Message}");
				}
			}

			return slots[index]?.Value;
		}

		public override void Unload()
		{
			Array.Clear(slots);
			Array.Clear(attempted);
		}

		public static Effect SlashShader => Get(Slot.Slash, "Content/Shaders/OniCrimsonSlash");
		public static Effect FlowShader => Get(Slot.Flow, "Content/Shaders/OniKamuiFlow");
		public static Effect BlackHoleSkyShader => Get(Slot.BlackHoleSky, "Content/Shaders/BlackHoleSky");
		public static Effect NihilityDomainShader => Get(Slot.NihilityDomain, "Content/Shaders/NihilityDomain");
		public static Effect WorldGradeShader => Get(Slot.WorldGrade, "Content/Shaders/OniWorldGrade");
		public static Effect FinaleWoundShader => Get(Slot.FinaleWound, "Content/Shaders/OniFinaleWound");
		public static Effect FinaleBladeShader => Get(Slot.FinaleBlade, "Content/Shaders/OniFinaleBlade");
		public static Effect DismemberShader => Get(Slot.Dismember, "Content/Shaders/OniDismember");
		public static Effect FlowerBloomShader => Get(Slot.FlowerBloom, "Content/Shaders/FlowerBloom");
		public static Effect SheathFlashShader => Get(Slot.SheathFlash, "Content/Shaders/SheathFlash");
		public static Effect CrimsonKnotShader => Get(Slot.CrimsonKnot, "Content/Shaders/CrimsonKnot");
		public static Effect BloodLotusShader => Get(Slot.BloodLotus, "Content/Shaders/BloodLotusShockwave");
		public static Effect BloodBlossomNeedleShader => Get(Slot.BloodBlossomNeedle, "Content/Shaders/BloodBlossomNeedle");
		public static Effect VoidHorizonShader => Get(Slot.VoidHorizon, "Content/Shaders/VoidHorizonPortal");
		public static Effect SyncCrossSlashShader => Get(Slot.SyncCrossSlash, "Content/Shaders/OniSyncCrossSlash");
		public static Effect ThunderCoreShader => Get(Slot.ThunderCore, "Content/Shaders/ThunderCoreLightning");
		public static Effect WitheredRiverShader => Get(Slot.WitheredRiver, "Content/Shaders/WitheredRiver");
		public static Effect UltQuadShader => Get(Slot.UltQuad, "Content/Shaders/UltQuad");
		public static Effect NaughtSlashArcShader => Get(Slot.NaughtSlashArc, "Content/Shaders/NaughtSlashArc");
	}
}
