using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace WeepForTheDeparted.Common.Visuals
{
	public sealed partial class NihilityAfterimageRenderer
	{
		private static readonly Vector2[] OctoboltRimDirs =
		[
			new(-1f, -1f),
			new(1f, -1f),
			new(-1f, 1f),
			new(1f, 1f)
		];

		/// <summary>
		/// Zero-RT-swap two-stage Octobolt silhouette renderer: 4 diagonal additive lavender rim
		/// passes followed by a deep electric-indigo core pass with lean shear and custom arm pose.
		/// </summary>
		public static void RenderOctoboltClone(
			Player owner,
			Vector2 worldCenter,
			int direction,
			float gravDir,
			Rectangle bodyFrame,
			Rectangle legFrame,
			Player.CompositeArmData frontArm,
			Player.CompositeArmData backArm,
			float leanShear,
			float bodyTilt,
			float scaleX,
			float scaleY,
			Color bodyInkColor,
			Color rimGlowColor,
			float bodyAlpha,
			float rimAlpha,
			float rimOffsetPx)
		{
			if (mannequin == null || owner == null || Main.dedServ)
				return;

			ConfigurePose(owner.position, direction, gravDir, bodyFrame, legFrame, 0f, Vector2.Zero);
			mannequin.compositeFrontArm = frontArm;
			mannequin.compositeBackArm = backArm;
			Vector2 targetScreen = worldCenter - Main.screenPosition;

			try
			{
				for (int i = 0; i < OctoboltRimDirs.Length; i++)
				{
					activePass = new GhostPassState
					{
						Mode = GhostPassMode.OctoboltClone,
						TargetScreen = targetScreen,
						OffsetScreen = OctoboltRimDirs[i] * rimOffsetPx,
						ScaleX = scaleX,
						ScaleY = scaleY,
						LeanShear = leanShear,
						BodyTilt = bodyTilt,
						RimColor = rimGlowColor,
					Alpha = rimAlpha * 0.62f,
					IsRimPass = true
				};
				Main.PlayerRenderer.DrawPlayer(Main.Camera, mannequin, mannequin.position, 0f, Vector2.Zero);
			}

			activePass = new GhostPassState
			{
				Mode = GhostPassMode.OctoboltClone,
				TargetScreen = targetScreen,
				OffsetScreen = Vector2.Zero,
				ScaleX = scaleX,
				ScaleY = scaleY,
				LeanShear = leanShear,
				BodyTilt = bodyTilt,
				InkColor = bodyInkColor,
				TintStrength = WeepOctoboltTuning.CloneTintStrength,
				Alpha = bodyAlpha,
				IsRimPass = false
			};
				Main.PlayerRenderer.DrawPlayer(Main.Camera, mannequin, mannequin.position, 0f, Vector2.Zero);
			}
			finally
			{
				activePass = default;
			}
		}

		private static void ApplyOctoboltDrawSet(ref PlayerDrawSet drawInfo)
		{
			Vector2 srcCenter = drawInfo.drawPlayer.MountedCenter - Main.screenPosition;
			Ult3DProjection.TransformPlayerDrawData(
				ref drawInfo,
				srcCenter,
				activePass.TargetScreen + activePass.OffsetScreen,
				activePass.ScaleX,
				activePass.ScaleY,
				activePass.LeanShear,
				activePass.BodyTilt,
				activePass.IsRimPass ? activePass.RimColor : activePass.InkColor,
				activePass.IsRimPass ? 1f : activePass.TintStrength,
				activePass.Alpha,
				minOpaqueFloor: 0.85f);

			if (!activePass.IsRimPass)
				return;

			Color rim = activePass.RimColor;
			for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
			{
				DrawData d = drawInfo.DrawDataCache[i];
				float lum = Math.Max(d.color.A / 255f, Math.Max(d.color.R, Math.Max(d.color.G, d.color.B)) / 255f);
				d.color = new Color(
					(byte)Math.Clamp(rim.R * lum, 0, 255),
					(byte)Math.Clamp(rim.G * lum, 0, 255),
					(byte)Math.Clamp(rim.B * lum, 0, 255),
					(byte)0);
				d.shader = 0;
				drawInfo.DrawDataCache[i] = d;
			}
		}
	}
}
