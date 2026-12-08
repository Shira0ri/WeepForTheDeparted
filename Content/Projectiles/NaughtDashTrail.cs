using System;
using System.IO;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public class NaughtDashTrail : WeepProjectile
	{
		public const int TrailLifetime = WeepOctoboltTuning.DashTrailLifetime;

		public override string Texture => "ChrysosLib/Assets/Textures/NoiseSoft01";

		private Vector2 startPos;
		private Vector2 endPos;
		private byte chargeIndex;
		private bool initialized = false;

		public override void SetDefaults()
		{
			Projectile.width = 2;
			Projectile.height = 2;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.timeLeft = TrailLifetime;
		}

		public void InitTrail(Vector2 start, Vector2 end, byte charge = 0)
		{
			startPos = start;
			endPos = end;
			chargeIndex = (byte)(charge % 3);
			Projectile.Center = (start + end) * 0.5f;
			initialized = true;
		}

		internal override void WriteState(BinaryWriter writer)
		{
			writer.WriteVector(startPos);
			writer.WriteVector(endPos);
			writer.Write(chargeIndex);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			Vector2 start = reader.ReadFiniteVector(), end = reader.ReadFiniteVector();
			byte charge = reader.ReadByte();
			if (accepted && charge <= 2)
				InitTrail(start, end, charge);
		}

		public override void AI()
		{
			if (!Main.dedServ && Main.rand.NextBool(2) && initialized)
			{
				float f = Main.rand.NextFloat();
				Vector2 p = Vector2.Lerp(startPos, endPos, f) + Main.rand.NextVector2Circular(8f, 8f);
				Vector2 vel = -Vector2.UnitY * Main.rand.NextFloat(0.5f, 1.5f) + Main.rand.NextVector2Circular(1f, 1f);
				Color col = Main.rand.NextBool() ? WeepOctoboltTuning.ElectricViolet : WeepOctoboltTuning.HotLavender;
				WeepParticles.Spawn<VoidSparkPRT>(p, vel, col, 0.75f);
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			if (!initialized)
				return false;

			Vector2 diff = endPos - startPos;
			float lenSq = diff.LengthSquared();
			if (lenSq < 64f)
				return false;

			int age = TrailLifetime - Projectile.timeLeft;
			float progress = MathHelper.Clamp(age / (float)TrailLifetime, 0f, 1f);
			float opacity = MathHelper.Clamp(Projectile.timeLeft / (float)TrailLifetime, 0f, 1f);
			float flash = MathHelper.Clamp(1f - progress * 2.6f, 0f, 1f);
			float seed = (Projectile.identity % 17) * 0.17f + chargeIndex * 0.31f;

			float len = MathF.Sqrt(lenSq);
			Vector2 dir = diff / len;
			Vector2 perp = new(-dir.Y, dir.X);
			float angle = dir.ToRotation();
			float echoSign = chargeIndex == 1 ? -1f : 1f;

			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return false;

			try
			{
				// 1. 4-point tsuba cross-star glint at dash origin (F31-F33)
				if (age <= WeepOctoboltTuning.StarGlintDuration)
				{
					float starProg = MathHelper.Clamp(age / (float)WeepOctoboltTuning.StarGlintDuration, 0f, 1f);
					scope.DrawStarGlint(startPos, WeepOctoboltTuning.StarGlintHalfSize, angle + 0.15f * chargeIndex, starProg, 1f, seed);
				}

				// 2. Primary razor laser-slash dash beam (F34-F36)
				scope.DrawRazorBeam(startPos - dir * 18f, endPos + dir * 24f, WeepOctoboltTuning.DashBeamHalfWidth, progress, flash, opacity, seed);

				// 3. Angular zig-zag echo lines (F36-F37)
				Vector2 mid = Vector2.Lerp(startPos, endPos, 0.45f) + perp * (echoSign * 18f);
				Vector2 echoEndA = mid + dir.RotatedBy(echoSign * 0.34f) * (len * 0.62f);
				Vector2 echoStartB = Vector2.Lerp(startPos, endPos, 0.25f) - perp * (echoSign * 14f);
				Vector2 echoEndB = echoStartB + dir.RotatedBy(-echoSign * 0.28f) * (len * 0.54f);
				scope.DrawRazorBeam(mid - dir * 20f, echoEndA, WeepOctoboltTuning.DashEchoHalfWidth, progress * 1.15f, flash * 0.8f, opacity * 0.82f, seed + 0.23f);
				scope.DrawRazorBeam(echoStartB, echoEndB, WeepOctoboltTuning.DashEchoHalfWidth * 0.85f, progress * 1.25f, flash * 0.6f, opacity * 0.65f, seed + 0.51f);

				// 4. Curved arrival energy crescent at destination (F38-F41)
				scope.DrawCrescentArc(endPos, WeepOctoboltTuning.DashArrivalCrescentRadius, angle, 2.45f, 0.36f, echoSign, progress, flash * 0.85f, opacity * 0.90f, seed + 0.11f);

				// 5. Crackling electric-violet lightning along the dash path
				DrawDashLightning(startPos, endPos, dir, perp, opacity, flash, age);
			}
			finally
			{
				scope.End();
			}

			return false;
		}

		private void DrawDashLightning(Vector2 start, Vector2 end, Vector2 dir, Vector2 perp, float opacity, float flash, int age)
		{
			Span<Vector2> pts = stackalloc Vector2[6];
			int jitterStep = age / 3;
			float amp = 16f * (0.45f + 0.55f * opacity);
			for (int i = 0; i < pts.Length; i++)
			{
				float t = i / (float)(pts.Length - 1);
				float edgeGate = MathF.Sin(t * MathHelper.Pi);
				float hash = MathF.Sin((Projectile.identity * 13.7f + i * 5.3f + jitterStep * 7.1f)) * amp * edgeGate;
				pts[i] = Vector2.Lerp(start, end, t) + perp * hash;
			}

			ChrysosLightningParams lp = new()
			{
				HalfWidth = WeepOctoboltTuning.DashLightningHalfWidth,
				Opacity = opacity * 0.92f,
				Flash = flash,
				Seed = (Projectile.identity % 23) * 0.13f + jitterStep * 0.29f,
				CoreWidth = 0.28f,
				CrackAmp = 0.55f,
				DarkEdge = 0.35f,
				TaperEnds = 0.35f,
				Palette = WeepOctoboltTuning.OctoboltLightningPalette,
				NoiseTexture = ChrysosShaderLoader.NoiseSoft01?.Value
			};
			ChrysosTrailRenderer.DrawLightning(pts, in lp);
		}
	}
}
