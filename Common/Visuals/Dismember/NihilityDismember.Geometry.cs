using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals.Dismember
{
	public partial class NihilityDismember
	{
		public static Vector2 ComputeBodySize(NPC npc)
		{
			if (npc == null)
				return Vector2.Zero;

			Vector2 hitboxSize = new Vector2(Math.Max(npc.width, 0f), Math.Max(npc.height, 0f));
			Vector2 frameSize = ResolveCurrentFrameSize(npc, hitboxSize);

			float scale = Math.Abs(npc.scale);
			if (!float.IsFinite(scale))
				scale = 1f;

			float spriteWidth = frameSize.X * scale;
			float spriteHeight = frameSize.Y * scale;

			float rotation = float.IsFinite(npc.rotation) ? npc.rotation : 0f;
			float cos = Math.Abs((float)Math.Cos(rotation));
			float sin = Math.Abs((float)Math.Sin(rotation));
			float rotatedWidth = spriteWidth * cos + spriteHeight * sin;
			float rotatedHeight = spriteWidth * sin + spriteHeight * cos;

			float width = Math.Max(rotatedWidth, hitboxSize.X);
			float height = Math.Max(rotatedHeight, hitboxSize.Y);
			if (!float.IsFinite(width))
				width = hitboxSize.X;
			if (!float.IsFinite(height))
				height = hitboxSize.Y;

			return new Vector2(Math.Max(width, 1f), Math.Max(height, 1f));
		}

		private static Vector2 ResolveCurrentFrameSize(NPC npc, Vector2 hitboxSize)
		{
			float width = Math.Max(npc.frame.Width, 0f);
			float height = Math.Max(npc.frame.Height, 0f);

			if (width <= 0f)
				width = hitboxSize.X;
			if (height <= 0f)
				height = hitboxSize.Y;

			if ((width <= 0f || height <= 0f) && !Main.dedServ && npc.type >= NPCID.None && npc.type < TextureAssets.Npc.Length)
			{
				Main.instance.LoadNPC(npc.type);
				Texture2D texture = TextureAssets.Npc[npc.type].Value;
				int frames = Math.Max(Main.npcFrameCount[npc.type], 1);
				if (width <= 0f)
					width = texture.Width;
				if (height <= 0f)
					height = texture.Height / (float)frames;
			}

			return new Vector2(Math.Max(width, 1f), Math.Max(height, 1f));
		}

		private static int ClampCaptureDimension(float size)
		{
			if (!float.IsFinite(size))
				return MaxCaptureDimension;

			int pixels = (int)Math.Ceiling(Math.Max(size, MinCaptureDimension));
			pixels = (pixels + 1) & ~1;
			return Math.Clamp(pixels, MinCaptureDimension, MaxCaptureDimension);
		}

		public static void ComputeSnapSize(NPC npc, out int width, out int height)
		{
			Vector2 bodySize = ComputeBodySize(npc);
			float padX = MathHelper.Clamp(bodySize.X * CapturePaddingRatio, MinCapturePadding, MaxCapturePadding);

			float drawOffsetY = npc?.gfxOffY ?? 0f;
			if (npc?.ModNPC != null)
				drawOffsetY += npc.ModNPC.DrawOffsetY;
			if (!float.IsFinite(drawOffsetY))
				drawOffsetY = 0f;

			float padY = MathHelper.Clamp(bodySize.Y * CapturePaddingRatio + Math.Abs(drawOffsetY), MinCapturePadding, MaxCapturePadding);

			width = ClampCaptureDimension(bodySize.X + padX * 2f);
			height = ClampCaptureDimension(bodySize.Y + padY * 2f);
		}

		private static void AddCut(DismemberEntry entry, Vector2 cutPointWorld, float cutAngle, int holdFrames)
		{
			if (entry.SnapWidth <= 0 || entry.Cuts.Count >= 12)
				return;

			Vector2 local = cutPointWorld - entry.AnchorCenter;
			local.X = MathHelper.Clamp(local.X, -entry.SnapWidth * 0.35f, entry.SnapWidth * 0.35f);
			local.Y = MathHelper.Clamp(local.Y, -entry.SnapHeight * 0.35f, entry.SnapHeight * 0.35f);

			Vector2 dir = cutAngle.ToRotationVector2();
			DismemberCut cut = new DismemberCut
			{
				PointLocal = local,
				Normal = new Vector2(-dir.Y, dir.X),
				Birth = entry.Timer,
				Hold = holdFrames
			};

			SplitPieces(entry, in cut);
			entry.Cuts.Add(cut);
		}

		private static void SplitPieces(DismemberEntry entry, in DismemberCut cut)
		{
			List<DismemberPiece> next = new List<DismemberPiece>(entry.Pieces.Count * 2);
			foreach (DismemberPiece piece in entry.Pieces)
			{
				if (next.Count >= MaxPieces)
				{
					next.Add(piece);
					continue;
				}

				List<Vector2> posSide = ClipHalfPlane(piece.Verts, cut.PointLocal, cut.Normal, 1f);
				List<Vector2> negSide = ClipHalfPlane(piece.Verts, cut.PointLocal, cut.Normal, -1f);

				if (posSide.Count >= 3 && negSide.Count >= 3 && PolyArea(posSide) >= MinPieceArea && PolyArea(negSide) >= MinPieceArea)
				{
					next.Add(MakeChild(piece, posSide, 1));
					next.Add(MakeChild(piece, negSide, -1));
				}
				else
				{
					piece.CutSides.Add(0);
					piece.CutSpins.Add(0f);
					next.Add(piece);
				}
			}

			entry.Pieces.Clear();
			entry.Pieces.AddRange(next);
		}

		private static DismemberPiece MakeChild(DismemberPiece parent, List<Vector2> verts, sbyte side)
		{
			DismemberPiece child = new DismemberPiece
			{
				Verts = verts.ToArray(),
				Centroid = PolyCentroid(verts)
			};
			child.CutSides.AddRange(parent.CutSides);
			child.CutSpins.AddRange(parent.CutSpins);
			child.CutSides.Add(side);
			child.CutSpins.Add(side * Main.rand.NextFloat(0.015f, 0.045f));
			return child;
		}

		public static List<Vector2> ClipHalfPlane(Vector2[] poly, Vector2 p, Vector2 n, float side)
		{
			List<Vector2> result = new List<Vector2>(poly.Length + 2);
			for (int i = 0; i < poly.Length; i++)
			{
				Vector2 a = poly[i];
				Vector2 b = poly[(i + 1) % poly.Length];
				float da = Vector2.Dot(a - p, n) * side;
				float db = Vector2.Dot(b - p, n) * side;

				if (da >= 0f)
					result.Add(a);

				if ((da >= 0f) != (db >= 0f))
				{
					result.Add(Vector2.Lerp(a, b, da / (da - db)));
				}
			}
			return result;
		}

		public static float PolyArea(List<Vector2> poly)
		{
			float area = 0f;
			for (int i = 0; i < poly.Count; i++)
			{
				Vector2 p0 = poly[i];
				Vector2 p1 = poly[(i + 1) % poly.Count];
				area += p0.X * p1.Y - p1.X * p0.Y;
			}
			return Math.Abs(area) * 0.5f;
		}

		public static Vector2 PolyCentroid(List<Vector2> poly)
		{
			float signedArea = 0f;
			Vector2 acc = Vector2.Zero;
			for (int i = 0; i < poly.Count; i++)
			{
				Vector2 p0 = poly[i];
				Vector2 p1 = poly[(i + 1) % poly.Count];
				float cross = p0.X * p1.Y - p1.X * p0.Y;
				signedArea += cross;
				acc += (p0 + p1) * cross;
			}

			if (Math.Abs(signedArea) < 1e-4f)
			{
				Vector2 avg = Vector2.Zero;
				foreach (Vector2 v in poly)
					avg += v;
				return avg / Math.Max(poly.Count, 1);
			}

			return acc / (3f * signedArea);
		}

		public static float SeparationCurve(int age, int hold)
		{
			if (age < hold)
				return 0f;

			float progress = MathHelper.Clamp((age - hold) / (float)SeparateFrames, 0f, 1f);
			return 1f - (float)Math.Pow(1f - progress, 3); // EaseOutCubic
		}

		public static void GetPieceMotion(DismemberEntry entry, DismemberPiece piece, out Vector2 offset, out float rotation)
		{
			offset = Vector2.Zero;
			rotation = 0f;

			for (int i = 0; i < entry.Cuts.Count; i++)
			{
				sbyte side = i < piece.CutSides.Count ? piece.CutSides[i] : (sbyte)0;
				if (side == 0)
					continue;

				DismemberCut cut = entry.Cuts[i];
				int age = entry.Timer - cut.Birth;
				float curve = SeparationCurve(age, cut.Hold);
				float maxSlide = 22f; // slide distance in pixels

				offset += cut.Normal * (side * maxSlide * curve);
				if (i < piece.CutSpins.Count)
				{
					rotation += piece.CutSpins[i] * curve;
				}
			}

			// Smoothly converge severed pieces back to zero offset during ultimate sheathing
			if (ReassembleFactor > 0f)
			{
				float remain = MathHelper.Clamp(1f - ReassembleFactor, 0f, 1f);
				offset *= remain;
				rotation *= remain;
			}
		}
	}
}
