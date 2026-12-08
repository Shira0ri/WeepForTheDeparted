using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals
{
	public static partial class NaughtSlashArcRenderer
	{
		public static float EaseOutCubic(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			return 1f - MathF.Pow(1f - x, 3f);
		}

		public static float EaseOutQuad(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			float inv = 1f - x;
			return 1f - inv * inv;
		}

		public static float EaseOutBack(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			const float c1 = 1.70158f;
			const float c3 = c1 + 1f;
			float xm = x - 1f;
			return 1f + c3 * xm * xm * xm + c1 * xm * xm;
		}

		public static float SmoothStep01(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			return x * x * (3f - 2f * x);
		}

		public static float Sweep(in NaughtSlashArcDef d, float lt)
		{
			float t = lt / MathF.Max(d.SweepFrames, 1f);
			if (d.GatherFrames > 0)
			{
				float g = d.GatherFrames / MathF.Max(d.SweepFrames, 1f);
				if (t < g)
					return d.CreepAmt * EaseOutCubic(t / MathF.Max(g, 0.001f));

				float s = MathHelper.Clamp((t - g) / MathF.Max(1f - g, 0.001f), 0f, 1f);
				if (d.BurstTaut > 0f)
					return MathHelper.Lerp(MathF.Max(d.CreepAmt, d.BurstTaut), 1f, s * s);

				return d.CreepAmt + (1f - d.CreepAmt) * EaseOutQuad(s);
			}
			return EaseOutCubic(t);
		}

		public static float Erode(in NaughtSlashArcDef d, float lt)
			=> SmoothStep01((lt - d.ErodeStart) / MathF.Max(d.ErodeFrames, 1f));

		public static float ColorShift(in NaughtSlashArcDef d, float lt)
			=> MathHelper.Clamp((lt - d.ColorShiftDelay) / MathF.Max(d.ColorShiftFrames, 1f), 0f, 1f);

		public static float Opacity(in NaughtSlashArcDef d, float lt)
			=> d.Opacity * (1f - MathHelper.Clamp((lt - (d.Life - 6f)) / 6f, 0f, 1f));

		public static float FrontGlow(in NaughtSlashArcDef d, float lt)
		{
			if (d.BurstTaut > 0f && lt >= d.GatherFrames && lt < d.SweepFrames)
				return d.FrontGlow * 1.45f;

			return lt <= d.SweepFrames + 1f
				? d.FrontGlow
				: d.FrontGlow * MathF.Max(0f, 1f - (lt - d.SweepFrames - 1f) / 5f);
		}

		public static NaughtSlashAnim GetAnim(in NaughtSlashArcDef d, float lt)
		{
			float lifeT = MathHelper.Clamp(lt / MathF.Max(d.Life, 1f), 0f, 1f);
			float thinOut = 1f - 0.40f * SmoothStep01((lifeT - 0.45f) / 0.55f);
			float scale;
			float rotOff;
			float thickMul;

			if (d.BurstTaut > 0f)
			{
				float burstDenom = MathF.Max(d.SweepFrames - d.GatherFrames, 1f);
				float s = d.GatherFrames > 0
					? MathHelper.Clamp((lt - d.GatherFrames) / burstDenom, 0f, 1f)
					: MathHelper.Clamp(lt / MathF.Max(d.SweepFrames, 1f), 0f, 1f);

				if (lt < d.GatherFrames)
				{
					float gT = MathHelper.Clamp(lt / MathF.Max(d.GatherFrames, 1f), 0f, 1f);
					scale = MathHelper.Lerp(0.64f, 0.82f, gT);
					thickMul = 0.68f;
				}
				else if (lt >= d.SweepFrames)
				{
					scale = 1f + (lt < d.SweepFrames + 1f ? d.LandPop : 0f);
					thickMul = 1.12f;
				}
				else
				{
					scale = MathHelper.Lerp(0.88f, 1f, s);
					thickMul = MathHelper.Lerp(0.66f, 1.12f, s);
				}
				thickMul *= thinOut;
				rotOff = 0f;
			}
			else
			{
				float preScale = 0.64f;
				float burstT;
				if (d.GatherFrames > 0)
				{
					float gT = MathHelper.Clamp(lt / d.GatherFrames, 0f, 1f);
					preScale = MathHelper.Lerp(0.64f, 0.82f, gT);
					burstT = MathHelper.Clamp((lt - d.GatherFrames) / MathF.Max(d.SweepFrames - d.GatherFrames + 2f, 1f), 0f, 1f);
				}
				else
				{
					burstT = MathHelper.Clamp(lt / MathF.Max(d.SweepFrames + 2f, 1f), 0f, 1f);
				}

				scale = MathHelper.Lerp(preScale, 1f, EaseOutBack(burstT)) + 0.02f * SmoothStep01(lifeT / 0.35f);
				rotOff = d.Flip * 0.04f * EaseOutCubic((lt - d.SweepFrames) / 3f);
				float thickIn = EaseOutCubic((lt - d.GatherFrames) / MathF.Max(d.SweepFrames - d.GatherFrames + 2f, 1f));
				thickMul = MathHelper.Lerp(0.68f, 1.12f, thickIn) * thinOut;
			}

			float tail = d.TailErode * SmoothStep01((lt - d.SweepFrames) / MathF.Max(d.Life * 0.72f, 1f));
			float ft = lt - d.SweepFrames;
			float flash = ft < 0f ? 0f : ft <= 1f ? 1f : MathF.Pow(0.52f, ft - 1f);
			if (flash < 0.02f)
				flash = 0f;
			flash *= d.FlashPower;

			float flowPhase = 0.60f * EaseOutCubic(lt / 15f);
			return new NaughtSlashAnim
			{
				ScaleMul = scale,
				RotOffset = rotOff,
				ThickMul = thickMul,
				TailErode = tail,
				Flash = flash,
				FlowPhase = flowPhase
			};
		}

		public static float DepthAmp(in NaughtSlashArcDef d)
			=> d.DepthSign == 0f ? 0f : MathF.Sqrt(MathF.Abs(d.HalfX * d.HalfX - d.HalfY * d.HalfY));

		/// <summary>
		/// Depth along the arc without Flip so Z-layering stays consistent across facing directions.
		/// </summary>
		public static float DepthAt(in NaughtSlashArcDef d, float u)
		{
			float amp = DepthAmp(in d);
			if (amp <= 0f)
				return 0f;

			float phi = (u - 0.5f) * d.Span;
			float c = d.HalfX >= d.HalfY ? MathF.Sin(phi) : MathF.Cos(phi);
			return c * 0.90f * amp * d.DepthSign;
		}

		public static float PerspectiveK(float z) => ViewZ / MathF.Max(ViewZ - z, 220f);

		public static Vector2 StaticPointAt(in NaughtSlashArcDef d, Vector2 center, float u)
		{
			Vector2 ax = d.Rot.ToRotationVector2();
			Vector2 ay = new(-ax.Y, ax.X);
			float env = MathF.Sin(MathF.Pow(u, 1.80f) * MathF.PI);
			float w = d.Thick * MathF.Pow(MathF.Max(env, 0.0001f), 0.72f);
			float rFrac = 0.90f - w * 0.5f;
			float phi = d.Flip * (u - 0.5f) * d.Span;
			return center + ax * MathF.Cos(phi) * rFrac * d.HalfX + ay * MathF.Sin(phi) * rFrac * d.HalfY;
		}

		public static NaughtSlashBandSample SampleBand(in NaughtSlashArcDef d, Vector2 center, float u, float lt)
		{
			NaughtSlashAnim anim = GetAnim(in d, lt);
			Vector2 ax = (d.Rot + anim.RotOffset).ToRotationVector2();
			Vector2 ay = new(-ax.Y, ax.X);
			float hx = d.HalfX * anim.ScaleMul;
			float hy = d.HalfY * anim.ScaleMul;
			float env = MathF.Sin(MathF.Pow(u, 1.80f) * MathF.PI);
			float w = d.Thick * anim.ThickMul * MathF.Pow(MathF.Max(env, 0.0001f), 0.72f);
			float rFrac = 0.90f - w * 0.5f;
			float phi = d.Flip * (u - 0.5f) * d.Span;
			float cos = MathF.Cos(phi);
			float sin = MathF.Sin(phi);
			Vector2 point = center + ax * cos * rFrac * hx + ay * sin * rFrac * hy;
			float radialScale = MathF.Sqrt(hx * hx * cos * cos + hy * hy * sin * sin);
			return new NaughtSlashBandSample(point, w * radialScale);
		}

		public static Vector2 OuterPointAt(in NaughtSlashArcDef d, Vector2 center, float u, float lt)
		{
			NaughtSlashAnim anim = GetAnim(in d, lt);
			Vector2 ax = (d.Rot + anim.RotOffset).ToRotationVector2();
			Vector2 ay = new(-ax.Y, ax.X);
			float phi = d.Flip * (u - 0.5f) * d.Span;
			return center + ax * MathF.Cos(phi) * 0.90f * d.HalfX * anim.ScaleMul
				+ ay * MathF.Sin(phi) * 0.90f * d.HalfY * anim.ScaleMul;
		}
	}
}
