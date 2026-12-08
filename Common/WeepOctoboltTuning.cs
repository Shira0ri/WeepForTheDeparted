using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common
{
	internal readonly record struct OctoboltClonePosePreset(
		int BodyFrameIndex,
		int LegFrameIndex,
		float FrontArmRot,
		Player.CompositeArmStretchAmount FrontArmStretch,
		float BackArmRot,
		Player.CompositeArmStretchAmount BackArmStretch,
		float LeanShear,
		float BodyTilt,
		float ScaleX,
		float ScaleY,
		float CrescentAngleOffset,
		float CrescentRadius);

	/// <summary>
	/// Single source of truth for Octobolt Flash RMB visual palette, timings,
	/// clone pose presets, and Cross-Rift scaling constants.
	/// </summary>
	internal static class WeepOctoboltTuning
	{
		// Pure Octobolt Violet-Indigo-White Palette (HDR linear vectors for shaders + SDR Colors for particles/rims)
		public static readonly Vector3 ColHotVec = new(1.65f, 1.48f, 1.95f);
		public static readonly Vector3 ColBrightVec = new(0.95f, 0.32f, 1.75f);
		public static readonly Vector3 ColDeepVec = new(0.42f, 0.08f, 0.92f);
		public static readonly Vector3 ColAbyssVec = new(0.03f, 0.01f, 0.08f);

		public static readonly Color HotLavender = new(245, 228, 255);
		public static readonly Color ElectricViolet = new(182, 72, 255);
		public static readonly Color DeepIndigo = new(44, 16, 108);
		public static readonly Color CloneRimColor = new(235, 195, 255);
		public static readonly Color CloneBodyInk = new(34, 14, 92);

		public static readonly ChrysosLightningPalette OctoboltLightningPalette = new(
			Hot: new Color(252, 240, 255),
			Bright: new Color(185, 78, 255),
			Deep: new Color(82, 18, 175),
			Dark: new Color(18, 4, 48),
			Glint: new Color(245, 228, 255));

		// Phase A: Dash & Tsuba Glint (F31-F38)
		public const int DashTrailLifetime = 24;
		public const int StarGlintDuration = 11;
		public const float StarGlintHalfSize = 68f;
		public const float DashBeamHalfWidth = 28f;
		public const float DashEchoHalfWidth = 11f;
		public const float DashLightningHalfWidth = 22f;
		public const float DashArrivalCrescentRadius = 74f;

		// Phase B: Suspended Clones (F38-F56)
		public const float CloneBodyAlpha = 0.62f;
		public const float CloneRimAlpha = 0.72f;
		public const float CloneRimOffsetPx = 2.2f;
		public const int CloneCollectionPulseTicks = 14;
		public const float CloneHoverCrescentWidth = 0.42f;

		// Phase C: Chained Collector & Cross-Rift Finale (F57-F80)
		public const int FinaleTensionTicks = 4;
		public const int CollectorRunnerFrames = 5;
		public const float CollectorBeamHalfWidth = 18f;
		public const float CollectorSpinRingRadius = 92f;
		public const float CollectorPerimeterMinPx = 185f;
		public const float CollectorPerimeterMaxPx = 255f;
		public const float CollectorChainDistMaxPx = 700f;

		public const int RiftImpactTicks = 4;
		public const int RiftLifetime = 36;
		public static readonly int[] RiftLightningCounts = [4, 6, 8];
		public static readonly float[] RiftCameraPunches = [3.5f, 5.5f, 8.5f];
		public const float RiftCameraPunchMaxPx = 10f;
		public const float RiftCameraTaperStartPx = 400f;
		public const float RiftCameraTaperEndPx = 1400f;

		public static OctoboltClonePosePreset GetClonePose(byte variant, int direction, float gravDir)
		{
			float d = direction >= 0 ? 1f : -1f;
			float g = gravDir >= 0f ? 1f : -1f;
			return (variant % 3) switch
			{
				// 0: Low crouch-draw stance (F38-F43 lead-in)
				0 => new OctoboltClonePosePreset(
					BodyFrameIndex: 4,
					LegFrameIndex: 9,
					FrontArmRot: -d * 0.92f * g,
					FrontArmStretch: Player.CompositeArmStretchAmount.Full,
					BackArmRot: d * 0.58f * g,
					BackArmStretch: Player.CompositeArmStretchAmount.ThreeQuarters,
					LeanShear: d * 0.22f,
					BodyTilt: d * 0.14f,
					ScaleX: 1.05f,
					ScaleY: 0.92f,
					CrescentAngleOffset: -0.45f * d,
					CrescentRadius: 64f),

				// 1: Mid-air reverse cross-slash stance
				1 => new OctoboltClonePosePreset(
					BodyFrameIndex: 2,
					LegFrameIndex: 5,
					FrontArmRot: -d * 2.15f * g,
					FrontArmStretch: Player.CompositeArmStretchAmount.Full,
					BackArmRot: -d * 0.32f * g,
					BackArmStretch: Player.CompositeArmStretchAmount.Quarter,
					LeanShear: -d * 0.14f,
					BodyTilt: -d * 0.16f,
					ScaleX: 1.02f,
					ScaleY: 1.00f,
					CrescentAngleOffset: 0.55f * d,
					CrescentRadius: 72f),

				// 2: High forward blitz lunge stance
				_ => new OctoboltClonePosePreset(
					BodyFrameIndex: 5,
					LegFrameIndex: 14,
					FrontArmRot: -d * 1.48f * g,
					FrontArmStretch: Player.CompositeArmStretchAmount.Full,
					BackArmRot: d * 0.95f * g,
					BackArmStretch: Player.CompositeArmStretchAmount.Full,
					LeanShear: d * 0.28f,
					BodyTilt: d * 0.18f,
					ScaleX: 1.08f,
					ScaleY: 0.95f,
					CrescentAngleOffset: 0.12f * d,
					CrescentRadius: 78f),
			};
		}
	}
}
