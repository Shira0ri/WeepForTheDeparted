using System;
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

	public struct NaughtSlashAnim
	{
		public float ScaleMul;
		public float RotOffset;
		public float ThickMul;
		public float TailErode;
		public float Flash;
		public float FlowPhase;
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
	/// Clean-room 2-layer polar crescent slash renderer and shared 3D-ellipse geometry source.
	/// Blade pose, shader quads, and hitboxes all sample from the same parametric arc.
	/// </summary>
	public static partial class NaughtSlashArcRenderer
	{
		public const float ViewZ = 900f;
		private static readonly VertexPositionColorTexture[] quadVerts = new VertexPositionColorTexture[4];

		private static readonly Vector3 ComboCore = new(1.35f, 1.18f, 1.40f);
		private static readonly Vector3 ComboMid = new(0.92f, 0.22f, 1.25f);
		private static readonly Vector3 ComboDeep = new(0.44f, 0.04f, 0.72f);
		private static readonly Vector3 ComboEdge = new(0.10f, 0.015f, 0.18f);

		private static readonly Vector3 FinisherCore = new(1.48f, 1.28f, 1.36f);
		private static readonly Vector3 FinisherMid = new(1.18f, 0.16f, 0.72f);
		private static readonly Vector3 FinisherDeep = new(0.50f, 0.03f, 0.52f);
		private static readonly Vector3 FinisherEdge = new(0.12f, 0.012f, 0.16f);

		public static NaughtSlashArcDef BuildBeatDef(int beat, float aim, int facing, float reachPx, float seed)
		{
			NaughtSlashArcDef d = beat switch
			{
				0 => new NaughtSlashArcDef
				{
					SweepFrames = 4, GatherFrames = 2, BurstTaut = 0.28f, LandPop = 0.04f,
					Life = 22, ErodeStart = 7, ErodeFrames = 13, ColorShiftDelay = 6, ColorShiftFrames = 11,
					DamageStart = 2, DamageEnd = 7,
					Rot = aim + facing * 0.12f, Span = 3.25f, Thick = 0.31f,
					HalfX = reachPx * 1.00f, HalfY = reachPx * 0.68f, Flip = facing, DepthSign = -1f,
					OffsetAlongAim = reachPx * 0.10f,
					Opacity = 0.95f, FrontGlow = 2.1f, TailErode = 0.50f, FlashPower = 0.62f,
					RazorTailWiden = 0.42f, FarDim = 0.74f,
					BrushInk = 0.22f, DryBrush = 0.35f, SplitTail = 0.45f,
					ColCore = ComboCore, ColMid = ComboMid, ColDeep = ComboDeep, ColEdge = ComboEdge
				},
				1 => new NaughtSlashArcDef
				{
					SweepFrames = 4, GatherFrames = 2, BurstTaut = 0.28f, LandPop = 0.04f,
					Life = 23, ErodeStart = 7, ErodeFrames = 14, ColorShiftDelay = 6, ColorShiftFrames = 11,
					DamageStart = 2, DamageEnd = 7,
					Rot = aim - facing * 0.18f, Span = 3.35f, Thick = 0.33f,
					HalfX = reachPx * 0.88f, HalfY = reachPx * 1.12f, Flip = facing, DepthSign = 1f,
					OffsetAlongAim = reachPx * 0.20f,
					Opacity = 0.97f, FrontGlow = 2.3f, TailErode = 0.46f, FlashPower = 0.68f,
					RazorTailWiden = 0.45f, FarDim = 0.74f,
					BrushInk = 0.26f, DryBrush = 0.38f, SplitTail = 0.48f,
					ColCore = ComboCore, ColMid = ComboMid, ColDeep = ComboDeep, ColEdge = ComboEdge
				},
				2 => new NaughtSlashArcDef
				{
					SweepFrames = 5, GatherFrames = 3, CreepAmt = 0.10f, BurstTaut = 0.28f, LandPop = 0.04f,
					Life = 26, ErodeStart = 8, ErodeFrames = 15, ColorShiftDelay = 6, ColorShiftFrames = 12,
					DamageStart = 3, DamageEnd = 8,
					Rot = aim + facing * 0.10f, Span = 3.45f, Thick = 0.35f,
					HalfX = reachPx * 1.04f, HalfY = reachPx * 0.96f, Flip = -facing, DepthSign = -1f,
					OffsetAlongAim = reachPx * 0.06f,
					Opacity = 1.00f, FrontGlow = 2.5f, TailErode = 0.42f, FlashPower = 0.72f,
					RazorTailWiden = 0.55f, FarDim = 0.72f,
					BrushInk = 0.32f, DryBrush = 0.36f, SplitTail = 0.55f,
					ColCore = ComboCore, ColMid = ComboMid, ColDeep = ComboDeep, ColEdge = ComboEdge
				},
				_ => new NaughtSlashArcDef
				{
					SweepFrames = 8, GatherFrames = 5, CreepAmt = 0.24f, BurstTaut = 0f, LandPop = 0.05f,
					Life = 36, ErodeStart = 11, ErodeFrames = 21, ColorShiftDelay = 7, ColorShiftFrames = 16,
					DamageStart = 5, DamageEnd = 12,
					Rot = aim - facing * 0.14f, Span = 3.80f, Thick = 0.41f,
					HalfX = reachPx * 1.12f, HalfY = reachPx * 0.92f, Flip = facing, DepthSign = 1f,
					OffsetAlongAim = 0f,
					Opacity = 1.00f, FrontGlow = 2.8f, TailErode = 0.34f, FlashPower = 0.92f,
					RazorTailWiden = 0.78f, FarDim = 0.68f,
					BrushInk = 0.48f, DryBrush = 0.30f, SplitTail = 0.72f,
					ColCore = FinisherCore, ColMid = FinisherMid, ColDeep = FinisherDeep, ColEdge = FinisherEdge
				}
			};
			d.Seed = seed;
			return d;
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

			Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth, Main.screenHeight, 0f, 0f, 1f);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0f))
				* Main.GameViewMatrix.TransformationMatrix;

			fx.Parameters["uTransform"]?.SetValue(view * projection);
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

		public static void DrawTwoLayers(GraphicsDevice device, Effect fx, in NaughtSlashArcDef d,
			Vector2 center, float lt, float depthPass)
		{
			DrawLayer(device, fx, in d, center, lt, depthPass,
				opacityMul: 1f, thickMul: 1f, frontMul: 1f, forceCore: false);

			float coreLt = MathF.Min(lt + 1f, d.Life - 0.01f);
			DrawLayer(device, fx, in d, center, coreLt, depthPass,
				opacityMul: 0.90f, thickMul: 0.42f, frontMul: 1.25f, forceCore: true);
		}

		private static void DrawLayer(GraphicsDevice device, Effect fx, in NaughtSlashArcDef d,
			Vector2 center, float lt, float depthPass,
			float opacityMul, float thickMul, float frontMul, bool forceCore)
		{
			if (lt < 0f || lt >= d.Life)
				return;

			float opacity = Opacity(in d, lt) * opacityMul;
			if (opacity <= 0.012f)
				return;

			NaughtSlashAnim anim = GetAnim(in d, lt);
			Vector2 axisX = (d.Rot + anim.RotOffset).ToRotationVector2();
			Vector2 axisY = new(-axisX.Y, axisX.X);
			float hx = d.HalfX * anim.ScaleMul;
			float hy = d.HalfY * anim.ScaleMul;

			Vector2 farAxis = Vector2.Zero;
			if (d.FarDim > 0f && depthPass != 0f)
			{
				if (d.DepthSign != 0f)
				{
					float flipSign = d.Flip < 0f ? -1f : 1f;
					farAxis = d.HalfX >= d.HalfY
						? new Vector2(0f, -d.DepthSign * flipSign)
						: new Vector2(-d.DepthSign, 0f);
				}
				else
				{
					Vector2 worldUp = new(0f, -1f);
					farAxis = new Vector2(
						Vector2.Dot(worldUp, axisX) / MathF.Max(hx, 1f),
						Vector2.Dot(worldUp, axisY) / MathF.Max(hy, 1f));
					if (farAxis.LengthSquared() > 1e-8f)
						farAxis.Normalize();
				}
			}

			fx.Parameters["uArcSpan"]?.SetValue(d.Span > 0f ? d.Span : 1f);
			fx.Parameters["uBandThick"]?.SetValue(d.Thick * anim.ThickMul * thickMul);
			fx.Parameters["uSweep"]?.SetValue(Sweep(in d, lt));
			fx.Parameters["uErode"]?.SetValue(Erode(in d, lt));
			fx.Parameters["uTailErode"]?.SetValue(anim.TailErode);
			fx.Parameters["uFlash"]?.SetValue(anim.Flash);
			fx.Parameters["uFrontGlow"]?.SetValue(FrontGlow(in d, lt) * frontMul);
			fx.Parameters["uFlowPhase"]?.SetValue(anim.FlowPhase);
			fx.Parameters["uColorShift"]?.SetValue(forceCore ? 0f : ColorShift(in d, lt));
			fx.Parameters["uOpacity"]?.SetValue(opacity);
			fx.Parameters["uFlip"]?.SetValue(d.Flip);
			fx.Parameters["uSeed"]?.SetValue(d.Seed);
			fx.Parameters["uDepthPass"]?.SetValue(d.FarDim > 0f ? depthPass : 0f);
			fx.Parameters["uFarDim"]?.SetValue(d.FarDim);
			fx.Parameters["uFarAxis"]?.SetValue(farAxis);
			fx.Parameters["uRazorTailWiden"]?.SetValue(d.RazorTailWiden);
			fx.Parameters["uBrushInk"]?.SetValue(forceCore ? 0f : d.BrushInk);
			fx.Parameters["uDryBrush"]?.SetValue(forceCore ? 0f : d.DryBrush);
			fx.Parameters["uSplitTail"]?.SetValue(d.SplitTail);
			fx.Parameters["uColCore"]?.SetValue(d.ColCore);
			fx.Parameters["uColMid"]?.SetValue(d.ColMid);
			fx.Parameters["uColDeep"]?.SetValue(d.ColDeep);
			fx.Parameters["uColEdge"]?.SetValue(d.ColEdge);

			quadVerts[0] = new VertexPositionColorTexture(new Vector3(center - axisX * hx - axisY * hy, 0f), Color.White, new Vector2(0f, 0f));
			quadVerts[1] = new VertexPositionColorTexture(new Vector3(center + axisX * hx - axisY * hy, 0f), Color.White, new Vector2(1f, 0f));
			quadVerts[2] = new VertexPositionColorTexture(new Vector3(center - axisX * hx + axisY * hy, 0f), Color.White, new Vector2(0f, 1f));
			quadVerts[3] = new VertexPositionColorTexture(new Vector3(center + axisX * hx + axisY * hy, 0f), Color.White, new Vector2(1f, 1f));

			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, quadVerts, 0, 2);
			}
		}
	}
}
