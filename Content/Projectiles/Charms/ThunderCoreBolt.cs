using System;
using System.IO;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms
{
	public class ThunderCoreBolt : WeepProjectile
	{
		public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

		public const int MaxLifetime = 28;
		public const float StrikeRadius = 110f;
		private const float BoltHalfWidth = 90f;
		private const float ScorchHalfWidth = 115f;
		private const float ScorchHalfHeight = 60f;

		public Vector2 TargetPos;
		public Vector2 StrikeStart;
		private bool struck = false;
		private float seed = -1f;

		public override void SetDefaults()
		{
			Projectile.width = 32;
			Projectile.height = 32;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.timeLeft = MaxLifetime;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
		}

		public override bool? CanDamage() => false;
		public override bool ShouldUpdatePosition() => false;

		public void Init(Vector2 targetPos)
		{
			TargetPos = targetPos;
			StrikeStart = targetPos - new Vector2(Main.rand.NextFloat(-52f, 52f), 720f);
			Projectile.Center = targetPos;
			seed = Main.rand.NextFloat();
		}

		internal override void WriteState(BinaryWriter writer)
		{
			writer.WriteVector2(TargetPos);
			writer.WriteVector2(StrikeStart);
			writer.Write(seed);
			writer.Write((ushort)Math.Clamp(MaxLifetime - Projectile.timeLeft, 0, MaxLifetime));
			writer.Write((byte)(struck ? 1 : 0));
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			Vector2 target = reader.ReadFiniteVector(), launch = reader.ReadFiniteVector();
			float visualSeed = reader.ReadSingle();
			ushort age = reader.ReadUInt16();
			byte spent = reader.ReadByte();
			if (!accepted || !float.IsFinite(visualSeed) || age > MaxLifetime || spent > 1)
				return;
			TargetPos = target;
			StrikeStart = launch;
			seed = visualSeed;
			struck = spent == 1;
		}

		public override void AI()
		{
			if (seed < 0f)
			{
				seed = (Projectile.identity * 0.6180339887f) % 1f;
			}

			if (WeepNet.Authority && !struck)
			{
				struck = true;
				ExecuteStrike();
			}

			float age = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)MaxLifetime), 0f, 1f);
			float lightFade = 1f - age;
			if (!Main.dedServ)
				Lighting.AddLight(TargetPos, new Vector3(0.55f, 0.16f, 0.78f) * lightFade);
		}

		private void ExecuteStrike()
		{
			if (!Main.dedServ)
			{
				SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f + Main.rand.NextFloat(-0.10f, 0.15f), Volume = 0.80f }, TargetPos);
				SoundEngine.PlaySound(SoundID.Thunder with { Pitch = 0.35f, Volume = 0.42f }, TargetPos);
			}

			Player owner = CasterProjectile.GetCaster(Projectile);
			NaughtPlayer np = owner != null && owner.active ? owner.GetModPlayer<NaughtPlayer>() : null;

			if (np != null)
			{
				Projectile.CritChance = np.GetNaughtCritChance();
			}

			if (owner != null && owner.whoAmI == Main.myPlayer && !Main.dedServ)
			{
				Main.instance.CameraModifiers.Add(new PunchCameraModifier(TargetPos, Vector2.UnitY, 3.5f, 6f, 8, 1200f, "ThunderCoreBolt"));
			}

			if (Main.netMode == NetmodeID.Server && np != null)
				DomainNet.SendCue(np, 24, TargetPos);

			if (WeepNet.Authority && np != null && !owner.dead && !owner.ghost)
				StrikeTargets(np);

			if (!Main.dedServ)
			{
				for (int i = 0; i < 12; i++)
				{
					float side = Main.rand.NextBool() ? 1f : -1f;
					Vector2 vel = new Vector2(side * Main.rand.NextFloat(2.5f, 7.5f), -Main.rand.NextFloat(0.6f, 3.0f));
					Color col = i % 3 == 0 ? new Color(255, 215, 255) : (i % 2 == 0 ? new Color(185, 45, 255) : new Color(255, 40, 75));
					WeepParticles.Spawn<VoidSparkPRT>(TargetPos + Main.rand.NextVector2Circular(12f, 6f), vel, col, Main.rand.NextFloat(0.75f, 1.05f));
				}
			}
		}

		private void StrikeTargets(NaughtPlayer caster)
		{
			using var debuffSource = AttributedNpcDebuffSystem.EnterSource(caster.Player, DebuffRewardSource.ThunderCore, (int)Projectile.ai[0]);
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || (npc.dontTakeDamage && npc.type != NPCID.TargetDummy))
					continue;

				if (Vector2.DistanceSquared(TargetPos, npc.Center) > StrikeRadius * StrikeRadius)
					continue;

				int hitDir = npc.Center.X >= caster.Player.Center.X ? 1 : -1;
				int damage = caster.GetNaughtAbilityDamage(WeepBalance.Active.ThunderCoreBoltMult);
				int dealt = caster.StrikeNPC(npc, damage, hitDir, crit: true, knockBack: 6f,
					sourceProj: Projectile, isUltimate: true);
				if (dealt > 0 && npc.active)
					AttributedNpcDebuffSystem.Apply(caster.Player, npc, BuffID.Electrified, 180);
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			if (Main.dedServ)
				return false;

			float age = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)MaxLifetime), 0f, 1f);
			if (DrawShaderLightning(age))
				return false;

			// Fallback if shader fails to load
			float alpha = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
			Color core = new Color(255, 245, 255) * alpha;
			Color glow = new Color(185, 45, 255) * (0.9f * alpha);

			Vector2 p1 = StrikeStart - Main.screenPosition;
			Vector2 p2 = TargetPos - Main.screenPosition;
			NihilityLedgerTheme.DrawGlowLine(Main.spriteBatch, p1, p2, core, glow, 3.5f, 16f);
			return false;
		}

		private bool DrawShaderLightning(float age)
		{
			Effect fx = ShaderLoader.ThunderCoreShader;
			Texture2D noise = null;
			try
			{
				noise = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Projectiles/RiftNoise", AssetRequestMode.ImmediateLoad).Value;
			}
			catch
			{
				noise = null;
			}

			if (fx == null || noise == null)
				return false;

			SpriteBatch sb = Main.spriteBatch;
			GraphicsDevice device = Main.graphics.GraphicsDevice;
			var sbState = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
			sb.End();

			BlendState origBlend = device.BlendState;
			RasterizerState origRaster = device.RasterizerState;
			DepthStencilState origDepth = device.DepthStencilState;

			device.BlendState = BlendState.AlphaBlend;
			device.RasterizerState = RasterizerState.CullNone;
			device.DepthStencilState = DepthStencilState.None;

			Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, -4000f, 4000f);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0)) * Main.GameViewMatrix.TransformationMatrix;
			Matrix transformMatrix = view * projection;

			fx.Parameters["transformMatrix"]?.SetValue(transformMatrix);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uSeed"]?.SetValue(seed);
			fx.Parameters["uAge"]?.SetValue(age);
			fx.Parameters["uJitter"]?.SetValue(0.52f);
			fx.Parameters["uBranch"]?.SetValue(0.90f);
			fx.Parameters["uOpacity"]?.SetValue(1.0f);
			fx.Parameters["uColHot"]?.SetValue(new Vector3(1.85f, 1.45f, 1.75f));
			fx.Parameters["uColCrimson"]?.SetValue(new Vector3(1.45f, 0.10f, 0.28f));
			fx.Parameters["uColViolet"]?.SetValue(new Vector3(0.72f, 0.16f, 1.25f));
			fx.Parameters["uNoiseTex"]?.SetValue(noise);

			Vector2 axis = TargetPos - StrikeStart;
			Vector2 perp = axis.LengthSquared() > 1f
				? Vector2.Normalize(new Vector2(-axis.Y, axis.X)) * BoltHalfWidth
				: new Vector2(BoltHalfWidth, 0f);

			fx.CurrentTechnique = fx.Techniques["BoltTech"];
			DrawQuad(device, fx,
				StrikeStart - perp, StrikeStart + perp,
				TargetPos - perp, TargetPos + perp);

			fx.CurrentTechnique = fx.Techniques["ScorchTech"];
			DrawQuad(device, fx,
				TargetPos + new Vector2(-ScorchHalfWidth, -ScorchHalfHeight),
				TargetPos + new Vector2(ScorchHalfWidth, -ScorchHalfHeight),
				TargetPos + new Vector2(-ScorchHalfWidth, ScorchHalfHeight),
				TargetPos + new Vector2(ScorchHalfWidth, ScorchHalfHeight));

			device.BlendState = origBlend;
			device.RasterizerState = origRaster;
			device.DepthStencilState = origDepth;

			sbState.Restore(sb);
			return true;
		}

		private static void DrawQuad(GraphicsDevice device, Effect fx, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft, Vector2 bottomRight)
		{
			VertexPositionColorTexture[] verts =
			{
				new VertexPositionColorTexture(new Vector3(topLeft.X, topLeft.Y, 0f), Color.White, new Vector2(0f, 0f)),
				new VertexPositionColorTexture(new Vector3(topRight.X, topRight.Y, 0f), Color.White, new Vector2(1f, 0f)),
				new VertexPositionColorTexture(new Vector3(bottomLeft.X, bottomLeft.Y, 0f), Color.White, new Vector2(0f, 1f)),
				new VertexPositionColorTexture(new Vector3(bottomRight.X, bottomRight.Y, 0f), Color.White, new Vector2(1f, 1f))
			};

			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, 2);
			}
		}
	}
}
