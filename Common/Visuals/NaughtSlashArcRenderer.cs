using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals
{
	public struct NaughtSlashArcDef
	{
		public int SweepFrames;
		public int GatherFrames;
		public float CreepAmt;
		public float BurstTaut;
		public float LandPop;
		public int Life;
		public int ErodeStart;
		public int ErodeFrames;
		public float ColorShiftDelay;
		public float ColorShiftFrames;
		public int DamageStart;
		public int DamageEnd;

		public float Rot;
		public float Span;
		public float Thick;
		public float HalfX;
		public float HalfY;
		public float Flip;
		public float DepthSign;
		public float OffsetAlongAim;

		public float Opacity;
		public float FrontGlow;
		public float TailErode;
		public float FlashPower;
		public float RazorTailWiden;
		public float FarDim;
		public float Seed;

		public float BrushInk;
		public float DryBrush;
		public float SplitTail;

		public Vector3 ColCore;
		public Vector3 ColMid;
		public Vector3 ColDeep;
		public Vector3 ColEdge;
	}

	public readonly struct NaughtSlashBandSample
	{
		public readonly Vector2 Center;
		public readonly float Width;

		public NaughtSlashBandSample(Vector2 center, float width)
		{
			Center = center;
			Width = width;
		}
	}

	/// <summary>
	/// Clean-room 2-layer polar crescent renderer & shared parametric 3D-ellipse source.
	/// </summary>
	public static partial class NaughtSlashArcRenderer
	{
		private readonly record struct BeatPreset(
			int SweepTicks, int ChamberTicks, float ChamberCreep, float SnapFloor, float OverdriveScale,
			int TotalLife, int DissolveStart, int DissolveTicks, float CoolDelay, float CoolTicks,
			int HitStart, int HitEnd, float AimBias, float ArcSpan, float BandThick,
			float StretchX, float StretchY, float DepthPolarity, float AimOffsetFrac,
			float BaseOpacity, float CrestGlow, float TailFade, float PopPower,
			float RazorWiden, float FarShade, float InkMix, float DryMix, float SplitMix,
			bool ReverseFlip, bool UseFinisherPalette);

		private static readonly BeatPreset[] BeatTable =
		[
			new(4, 2, 0.00f, 0.28f, 0.04f, 22, 7, 13, 6f, 11f, 2, 7, +0.12f, 3.25f, 0.31f, 1.00f, 0.68f, -1f, 0.10f, 0.95f, 2.1f, 0.50f, 0.62f, 0.42f, 0.74f, 0.22f, 0.35f, 0.45f, false, false),
			new(4, 2, 0.00f, 0.28f, 0.04f, 23, 7, 14, 6f, 11f, 2, 7, -0.18f, 3.35f, 0.33f, 0.88f, 1.12f, +1f, 0.20f, 0.97f, 2.3f, 0.46f, 0.68f, 0.45f, 0.74f, 0.26f, 0.38f, 0.48f, false, false),
			new(5, 3, 0.10f, 0.28f, 0.04f, 26, 8, 15, 6f, 12f, 3, 8, +0.10f, 3.45f, 0.35f, 1.04f, 0.96f, -1f, 0.06f, 1.00f, 2.5f, 0.42f, 0.72f, 0.55f, 0.72f, 0.32f, 0.36f, 0.55f, true,  false),
			new(8, 5, 0.24f, 0.00f, 0.05f, 36, 11, 21, 7f, 16f, 5, 12, -0.14f, 3.80f, 0.41f, 1.12f, 0.92f, +1f, 0.00f, 1.00f, 2.8f, 0.34f, 0.92f, 0.78f, 0.68f, 0.48f, 0.30f, 0.72f, false, true),
		];

		private static readonly Vector3 VioletCore = new(1.35f, 1.18f, 1.40f);
		private static readonly Vector3 VioletMid = new(0.92f, 0.22f, 1.25f);
		private static readonly Vector3 VioletDeep = new(0.44f, 0.04f, 0.72f);
		private static readonly Vector3 VioletEdge = new(0.10f, 0.015f, 0.18f);

		private static readonly Vector3 CrimsonCore = new(1.48f, 1.28f, 1.36f);
		private static readonly Vector3 CrimsonMid = new(1.18f, 0.16f, 0.72f);
		private static readonly Vector3 CrimsonDeep = new(0.50f, 0.03f, 0.52f);
		private static readonly Vector3 CrimsonEdge = new(0.12f, 0.012f, 0.16f);

		private static readonly VertexPositionColorTexture[] quadBuffer = new VertexPositionColorTexture[4];

		public static NaughtSlashArcDef BuildBeatDef(int beat, float aim, int facing, float reachPx, float seed)
		{
			BeatPreset p = BeatTable[Math.Clamp(beat, 0, BeatTable.Length - 1)];
			return new NaughtSlashArcDef
			{
				SweepFrames = p.SweepTicks,
				GatherFrames = p.ChamberTicks,
				CreepAmt = p.ChamberCreep,
				BurstTaut = p.SnapFloor,
				LandPop = p.OverdriveScale,
				Life = p.TotalLife,
				ErodeStart = p.DissolveStart,
				ErodeFrames = p.DissolveTicks,
				ColorShiftDelay = p.CoolDelay,
				ColorShiftFrames = p.CoolTicks,
				DamageStart = p.HitStart,
				DamageEnd = p.HitEnd,
				Rot = aim + facing * p.AimBias,
				Span = p.ArcSpan,
				Thick = p.BandThick,
				HalfX = reachPx * p.StretchX,
				HalfY = reachPx * p.StretchY,
				Flip = p.ReverseFlip ? -facing : facing,
				DepthSign = p.DepthPolarity,
				OffsetAlongAim = reachPx * p.AimOffsetFrac,
				Opacity = p.BaseOpacity,
				FrontGlow = p.CrestGlow,
				TailErode = p.TailFade,
				FlashPower = p.PopPower,
				RazorTailWiden = p.RazorWiden,
				FarDim = p.FarShade,
				Seed = seed,
				BrushInk = p.InkMix,
				DryBrush = p.DryMix,
				SplitTail = p.SplitMix,
				ColCore = p.UseFinisherPalette ? CrimsonCore : VioletCore,
				ColMid = p.UseFinisherPalette ? CrimsonMid : VioletMid,
				ColDeep = p.UseFinisherPalette ? CrimsonDeep : VioletDeep,
				ColEdge = p.UseFinisherPalette ? CrimsonEdge : VioletEdge
			};
		}

		public static bool BeginDraw(GraphicsDevice device, out Effect fx,
			out BlendState prevBlend, out RasterizerState prevRaster, out DepthStencilState prevDepth)
		{
			fx = ShaderLoader.NaughtSlashArcShader;
			Texture2D brush = ChrysosShaderLoader.SlashBrush01?.Value;
			Texture2D noise = ChrysosShaderLoader.NoiseSoft01?.Value;
			prevBlend = device.BlendState;
			prevRaster = device.RasterizerState;
			prevDepth = device.DepthStencilState;
			if (fx == null || fx.IsDisposed || brush == null || noise == null)
				return false;

			device.BlendState = BlendState.AlphaBlend;
			device.RasterizerState = RasterizerState.CullNone;
			device.DepthStencilState = DepthStencilState.None;

			Matrix proj = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth, Main.screenHeight, 0f, 0f, 1f);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0f))
				* Main.GameViewMatrix.TransformationMatrix;

			fx.Parameters["uTransform"]?.SetValue(view * proj);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uBrushTex"]?.SetValue(brush);
			fx.Parameters["uNoiseTex"]?.SetValue(noise);
			return true;
		}

		public static void EndDraw(GraphicsDevice device,
			BlendState prevBlend, RasterizerState prevRaster, DepthStencilState prevDepth)
		{
			device.BlendState = prevBlend;
			device.RasterizerState = prevRaster;
			device.DepthStencilState = prevDepth;
		}

		public static void DrawTwoLayers(GraphicsDevice device, Effect fx, in NaughtSlashArcDef def,
			Vector2 center, float localTick, float depthPass)
		{
			EmitPass(device, fx, in def, center, localTick, depthPass, 1f, 1f, 1f, coreOnly: false);
			float coreTick = MathF.Min(localTick + 1f, def.Life - 0.01f);
			EmitPass(device, fx, in def, center, coreTick, depthPass, 0.90f, 0.42f, 1.25f, coreOnly: true);
		}

		private static Vector2 ComputeDepthSplitAxis(in NaughtSlashArcDef def, float depthPass,
			Vector2 axisX, Vector2 axisY, float hx, float hy)
		{
			if (def.FarDim <= 0f || depthPass == 0f)
				return Vector2.Zero;

			if (def.DepthSign != 0f)
			{
				float flipSign = def.Flip < 0f ? -1f : 1f;
				return def.HalfX >= def.HalfY
					? new Vector2(0f, -def.DepthSign * flipSign)
					: new Vector2(-def.DepthSign, 0f);
			}

			Vector2 up = new(0f, -1f);
			Vector2 projected = new(
				Vector2.Dot(up, axisX) / MathF.Max(hx, 1f),
				Vector2.Dot(up, axisY) / MathF.Max(hy, 1f));
			return projected.LengthSquared() > 1e-8f ? Vector2.Normalize(projected) : Vector2.Zero;
		}

		private static void EmitPass(GraphicsDevice device, Effect fx, in NaughtSlashArcDef def,
			Vector2 center, float localTick, float depthPass,
			float opacityScale, float thickScale, float frontScale, bool coreOnly)
		{
			if (localTick < 0f || localTick >= def.Life)
				return;

			float alpha = EvaluateAlpha(in def, localTick) * opacityScale;
			if (alpha <= 0.012f)
				return;

			FrameState pose = EvaluateFrameState(in def, localTick);
			Vector2 axisX = (def.Rot + pose.TiltOffset).ToRotationVector2();
			Vector2 axisY = new(-axisX.Y, axisX.X);
			float hx = def.HalfX * pose.RadiusScale;
			float hy = def.HalfY * pose.RadiusScale;
			Vector2 farAxis = ComputeDepthSplitAxis(in def, depthPass, axisX, axisY, hx, hy);

			fx.Parameters["uArcSpan"]?.SetValue(def.Span > 0f ? def.Span : 1f);
			fx.Parameters["uBandThick"]?.SetValue(def.Thick * pose.WidthScale * thickScale);
			fx.Parameters["uSweep"]?.SetValue(Sweep(in def, localTick));
			fx.Parameters["uErode"]?.SetValue(EvaluateDissolve(in def, localTick));
			fx.Parameters["uTailErode"]?.SetValue(pose.TailRetract);
			fx.Parameters["uFlash"]?.SetValue(pose.FlashAmount);
			fx.Parameters["uFrontGlow"]?.SetValue(EvaluateFrontCrest(in def, localTick) * frontScale);
			fx.Parameters["uFlowPhase"]?.SetValue(pose.FlowOffset);
			fx.Parameters["uColorShift"]?.SetValue(coreOnly ? 0f : EvaluateCooling(in def, localTick));
			fx.Parameters["uOpacity"]?.SetValue(alpha);
			fx.Parameters["uFlip"]?.SetValue(def.Flip);
			fx.Parameters["uSeed"]?.SetValue(def.Seed);
			fx.Parameters["uDepthPass"]?.SetValue(def.FarDim > 0f ? depthPass : 0f);
			fx.Parameters["uFarDim"]?.SetValue(def.FarDim);
			fx.Parameters["uFarAxis"]?.SetValue(farAxis);
			fx.Parameters["uRazorTailWiden"]?.SetValue(def.RazorTailWiden);
			fx.Parameters["uBrushInk"]?.SetValue(coreOnly ? 0f : def.BrushInk);
			fx.Parameters["uDryBrush"]?.SetValue(coreOnly ? 0f : def.DryBrush);
			fx.Parameters["uSplitTail"]?.SetValue(def.SplitTail);
			fx.Parameters["uColCore"]?.SetValue(def.ColCore);
			fx.Parameters["uColMid"]?.SetValue(def.ColMid);
			fx.Parameters["uColDeep"]?.SetValue(def.ColDeep);
			fx.Parameters["uColEdge"]?.SetValue(def.ColEdge);

			quadBuffer[0] = new VertexPositionColorTexture(new Vector3(center - axisX * hx - axisY * hy, 0f), Color.White, new Vector2(0f, 0f));
			quadBuffer[1] = new VertexPositionColorTexture(new Vector3(center + axisX * hx - axisY * hy, 0f), Color.White, new Vector2(1f, 0f));
			quadBuffer[2] = new VertexPositionColorTexture(new Vector3(center - axisX * hx + axisY * hy, 0f), Color.White, new Vector2(0f, 1f));
			quadBuffer[3] = new VertexPositionColorTexture(new Vector3(center + axisX * hx + axisY * hy, 0f), Color.White, new Vector2(1f, 1f));

			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, quadBuffer, 0, 2);
			}
		}
	}
}
