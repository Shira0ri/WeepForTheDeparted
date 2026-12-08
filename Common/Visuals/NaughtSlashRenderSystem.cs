using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// Client-only render coordinator bracketing Terraria player drawing for NaughtHeldSwing
	/// and NaughtSlashVisual: draws far (-Z) arc halves + far blade before players, and near (+Z)
	/// arc halves followed by near blade + shadow after players. Also holds frozen fading arcs
	/// handed off when a swing ends or is Flash-Step cancelled.
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public sealed class NaughtSlashRenderSystem : ModSystem
	{
		private const int MaxLingeringSlashes = 24;

		private struct LingeringSlash
		{
			public NaughtSlashArcDef Def;
			public Vector2 Center;
			public float Age;
			public float SpeedMult;
		}

		private static readonly List<LingeringSlash> lingeringSlashes = new(MaxLingeringSlashes);
		private static readonly List<NaughtHeldSwing> activeSwingsScratch = new(8);
		private static readonly List<NaughtSlashVisual> activeMirrorsScratch = new(16);

		public override void Load()
		{
			if (Main.dedServ)
				return;

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.BeforePlayers,
				DrawFarPass,
				isActive: HasAnyDrawable,
				weight: 1.05f);

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.AfterPlayers,
				DrawNearSlashPass,
				isActive: HasAnyDrawable,
				weight: 1.00f);

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.AfterPlayers,
				DrawNearBladePass,
				isActive: HasAnyDrawable,
				weight: 1.08f);
		}

		public override void OnWorldLoad() => ClearAll();
		public override void OnWorldUnload() => ClearAll();
		public override void ClearWorld() => ClearAll();

		public override void Unload()
		{
			ClearAll();
		}

		private static void ClearAll()
		{
			lingeringSlashes.Clear();
			activeSwingsScratch.Clear();
			activeMirrorsScratch.Clear();
		}

		public static void AddLingering(in NaughtSlashArcDef def, Vector2 frozenCenter,
			float currentAge, float speedMult, int maxRemainFrames = -1)
		{
			if (Main.dedServ || currentAge >= def.Life)
				return;

			float age = MathF.Max(0f, currentAge);
			if (maxRemainFrames > 0 && (def.Life - age) > maxRemainFrames)
				age = def.Life - maxRemainFrames;

			if (lingeringSlashes.Count >= MaxLingeringSlashes)
				lingeringSlashes.RemoveAt(0);

			lingeringSlashes.Add(new LingeringSlash
			{
				Def = def,
				Center = frozenCenter,
				Age = age,
				SpeedMult = MathF.Max(0.1f, speedMult)
			});
		}

		public override void PostUpdateProjectiles()
		{
			if (Main.dedServ || Main.gamePaused || lingeringSlashes.Count == 0)
				return;

			for (int i = lingeringSlashes.Count - 1; i >= 0; i--)
			{
				LingeringSlash item = lingeringSlashes[i];
				item.Age += item.SpeedMult;
				if (item.Age >= item.Def.Life)
					lingeringSlashes.RemoveAt(i);
				else
					lingeringSlashes[i] = item;
			}
		}

		private static bool HasAnyDrawable()
		{
			if (Main.gameMenu || Main.dedServ)
				return false;

			if (lingeringSlashes.Count > 0)
				return true;

			int swingType = ModContent.ProjectileType<NaughtHeldSwing>();
			int visualType = ModContent.ProjectileType<NaughtSlashVisual>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active)
					continue;
				if (p.type == swingType || p.type == visualType)
					return true;
			}
			return false;
		}

		private static void CollectActiveSwings()
		{
			activeSwingsScratch.Clear();
			int swingType = ModContent.ProjectileType<NaughtHeldSwing>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == swingType && p.ModProjectile is NaughtHeldSwing swing
					&& swing.Owner != null && swing.Owner.active && DomainNet.CanPresent(swing.Owner))
				{
					activeSwingsScratch.Add(swing);
				}
			}
		}

		private static void CollectActiveMirrors()
		{
			activeMirrorsScratch.Clear();
			int visualType = ModContent.ProjectileType<NaughtSlashVisual>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == visualType && p.ModProjectile is NaughtSlashVisual visual
					&& (visual.Owner == null || DomainNet.CanPresent(visual.Owner)))
				{
					activeMirrorsScratch.Add(visual);
				}
			}
		}

		private static void DrawFarPass(SpriteBatch sb, GraphicsDevice device)
		{
			CollectActiveSwings();
			if (activeSwingsScratch.Count == 0 && lingeringSlashes.Count == 0)
				return;

			if (NaughtSlashArcRenderer.BeginDraw(device, out Effect fx, out var pb, out var pr, out var pd))
			{
				try
				{
					for (int i = 0; i < activeSwingsScratch.Count; i++)
						activeSwingsScratch[i].DrawArcLayers(device, fx, farPass: true);

					for (int i = 0; i < lingeringSlashes.Count; i++)
					{
						LingeringSlash item = lingeringSlashes[i];
						if (item.Def.FarDim > 0f)
							NaughtSlashArcRenderer.DrawTwoLayers(device, fx, in item.Def, item.Center, item.Age, -1f);
					}
				}
				finally
				{
					NaughtSlashArcRenderer.EndDraw(device, pb, pr, pd);
				}
			}

			bool anyFarBlade = false;
			for (int i = 0; i < activeSwingsScratch.Count; i++)
			{
				if (activeSwingsScratch[i].NeedsFarBladeDraw)
				{
					anyFarBlade = true;
					break;
				}
			}

			if (!anyFarBlade)
				return;

			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
				DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
			try
			{
				for (int i = 0; i < activeSwingsScratch.Count; i++)
					activeSwingsScratch[i].DrawBladeLayer(sb, nearSide: false);
			}
			finally
			{
				sb.End();
			}
		}

		private static void DrawNearSlashPass(SpriteBatch sb, GraphicsDevice device)
		{
			CollectActiveSwings();
			CollectActiveMirrors();
			if (activeSwingsScratch.Count == 0 && activeMirrorsScratch.Count == 0 && lingeringSlashes.Count == 0)
				return;

			if (!NaughtSlashArcRenderer.BeginDraw(device, out Effect fx, out var pb, out var pr, out var pd))
				return;

			try
			{
				for (int i = 0; i < activeSwingsScratch.Count; i++)
					activeSwingsScratch[i].DrawArcLayers(device, fx, farPass: false);

				for (int i = 0; i < lingeringSlashes.Count; i++)
				{
					LingeringSlash item = lingeringSlashes[i];
					float depthPass = item.Def.FarDim > 0f ? 1f : 0f;
					NaughtSlashArcRenderer.DrawTwoLayers(device, fx, in item.Def, item.Center, item.Age, depthPass);
				}

				for (int i = 0; i < activeMirrorsScratch.Count; i++)
					activeMirrorsScratch[i].DrawArc(device, fx);
			}
			finally
			{
				NaughtSlashArcRenderer.EndDraw(device, pb, pr, pd);
			}
		}

		private static void DrawNearBladePass(SpriteBatch sb, GraphicsDevice device)
		{
			CollectActiveSwings();
			if (activeSwingsScratch.Count == 0)
				return;

			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
				DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
			try
			{
				for (int i = 0; i < activeSwingsScratch.Count; i++)
					activeSwingsScratch[i].DrawBladeLayer(sb, nearSide: true);
			}
			finally
			{
				sb.End();
			}
		}
	}
}
