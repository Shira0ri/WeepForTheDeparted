using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// Client ModSystem rendering 2.5D perspective layers for SlashedDreamUltimate in two passes
	/// bracketing Terraria's native player draw via ChrysosWorldRenderSystem:
	/// - DrawBeforePlayers: water ripples, far (-Z) SlashShader ribbons, Z-sorted NihilityAfterimageRenderer afterimages, and far 3D blade.
	/// - DrawAfterPlayers: front 3D blade/sheath, near (+Z) SlashShader ribbons, cleaved reality seams, crimson vignette, and gleam flashes.
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public sealed partial class Ult3DRenderHandle : ModSystem
	{
		private static readonly List<SlashedDreamUltimate> activeUltsScratch = new();
		private static readonly List<UltAfterimage3D> sortedAfterimagesScratch = new();
		private static readonly List<ChrysosVertex2D> farRibbonVertsScratch = new();
		private static readonly List<ChrysosVertex2D> nearRibbonVertsScratch = new();
		private static ChrysosVertex2D[] ribbonDrawBuffer = new ChrysosVertex2D[256];
		private static readonly List<VertexPositionColorTexture> rippleVertsScratch = new();

		private static Texture2D cachedUltBladeTex;
		private static Texture2D cachedSheathTex;
		private static Texture2D cachedHiltTex;
		private static Texture2D cachedBrushTex;
		private static Texture2D cachedNoiseTex;

		public static bool IsUltShaderAndRenderHealthy { get; private set; } = true;
		private static int consecutiveRenderFailures = 0;

		public override void Load()
		{
			if (Main.dedServ)
				return;

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.BeforePlayers,
				DrawBeforePlayers,
				isActive: static () => !Main.gameMenu && !Main.dedServ && HasAnyActiveUltimate(),
				weight: 1.2f);

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.AfterPlayers,
				DrawAfterPlayers,
				isActive: static () => !Main.gameMenu && !Main.dedServ && HasAnyActiveUltimate(),
				weight: 1.2f);
		}

		public override void OnWorldUnload()
		{
			ResetSessionHealth();
		}

		public override void Unload()
		{
			DisposeAllResources();
		}

		internal static void ResetSessionHealth()
		{
			IsUltShaderAndRenderHealthy = true;
			consecutiveRenderFailures = 0;
		}

		internal static void DisposeAllResources()
		{
			ResetSessionHealth();
			cachedUltBladeTex = null;
			cachedSheathTex = null;
			cachedHiltTex = null;
			cachedBrushTex = null;
			cachedNoiseTex = null;
			farRibbonVertsScratch.Clear();
			nearRibbonVertsScratch.Clear();
			rippleVertsScratch.Clear();
			sortedAfterimagesScratch.Clear();
			activeUltsScratch.Clear();
		}

		private static bool HasAnyActiveUltimate()
		{
			int ultType = ModContent.ProjectileType<SlashedDreamUltimate>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == ultType && p.ModProjectile is SlashedDreamUltimate ult && DomainNet.CanPresent(ult.Owner))
					return true;
			}
			return false;
		}

		private static void CollectActiveUltimates()
		{
			activeUltsScratch.Clear();
			int ultType = ModContent.ProjectileType<SlashedDreamUltimate>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == ultType && p.ModProjectile is SlashedDreamUltimate ult
					&& DomainNet.CanPresent(ult.Owner) && ult.Owner.active && !ult.Owner.dead && !ult.Owner.ghost)
				{
					activeUltsScratch.Add(ult);
				}
			}
		}

		private static void EnsureAssets()
		{
			if (cachedUltBladeTex == null)
			{
				try { cachedUltBladeTex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade", AssetRequestMode.ImmediateLoad).Value; } catch { }
			}
			if (cachedSheathTex == null)
			{
				try { cachedSheathTex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtSheathBody", AssetRequestMode.ImmediateLoad).Value; }
				catch
				{
					try { cachedSheathTex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtSheath", AssetRequestMode.ImmediateLoad).Value; } catch { }
				}
			}
			if (cachedHiltTex == null)
			{
				try { cachedHiltTex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtUnsheathHilt", AssetRequestMode.ImmediateLoad).Value; } catch { }
			}
			if (cachedBrushTex == null)
				cachedBrushTex = ChrysosShaderLoader.SlashBrush01?.Value;
			if (cachedNoiseTex == null)
				cachedNoiseTex = ChrysosShaderLoader.RiftNoise?.Value;
		}

		private static void ApplyUltQuadPass(
			Effect ultQuad,
			string techniqueName,
			Matrix transformMatrix,
			Texture2D texture,
			Color silhouetteColor,
			float silhouetteStrength)
		{
			EffectTechnique tech = ultQuad.Techniques[techniqueName];
			if (tech != null)
				ultQuad.CurrentTechnique = tech;

			ultQuad.Parameters["transformMatrix"]?.SetValue(transformMatrix);
			ultQuad.Parameters["uQuadTex"]?.SetValue(texture ?? TextureAssets.MagicPixel.Value);
			ultQuad.Parameters["uSilhouetteColor"]?.SetValue(new Vector4(
				silhouetteColor.R / 255f,
				silhouetteColor.G / 255f,
				silhouetteColor.B / 255f,
				silhouetteColor.A / 255f));
			ultQuad.Parameters["uSilhouetteStrength"]?.SetValue(silhouetteStrength);
			ultQuad.CurrentTechnique.Passes[0].Apply();
		}

		private static Matrix BuildWorldProjectionMatrix()
		{
			Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth, Main.screenHeight, 0f, -4000f, 4000f);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0f)) * Main.GameViewMatrix.TransformationMatrix;
			return view * projection;
		}

		private static void DrawBeforePlayers(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			if (Main.gameMenu || Main.dedServ)
				return;

			CollectActiveUltimates();
			if (activeUltsScratch.Count == 0)
				return;

			Effect ultQuad = ShaderLoader.UltQuadShader;
			if (!IsUltShaderAndRenderHealthy || ultQuad == null || ultQuad.IsDisposed)
				return;

			EnsureAssets();
			Matrix transformMatrix = BuildWorldProjectionMatrix();

			BlendState origBlend = graphicsDevice.BlendState;
			RasterizerState origRaster = graphicsDevice.RasterizerState;
			DepthStencilState origDepth = graphicsDevice.DepthStencilState;
			SamplerState origSampler = graphicsDevice.SamplerStates[0];
			Texture origTexture0 = graphicsDevice.Textures[0];

			try
			{
				for (int i = 0; i < activeUltsScratch.Count; i++)
				{
					RenderUltimateBehindPlayer(spriteBatch, graphicsDevice, ultQuad, transformMatrix, activeUltsScratch[i]);
				}
			}
			catch (Exception ex)
			{
				consecutiveRenderFailures++;
				IsUltShaderAndRenderHealthy = false;
				ModContent.GetInstance<WeepForTheDeparted>()?.Logger.Warn($"[Ult3DRenderHandle] DrawBeforePlayers fallback triggered (#{consecutiveRenderFailures}): {ex}");
			}
			finally
			{
				graphicsDevice.Textures[0] = origTexture0;
				graphicsDevice.BlendState = origBlend;
				graphicsDevice.RasterizerState = origRaster;
				graphicsDevice.DepthStencilState = origDepth;
				graphicsDevice.SamplerStates[0] = origSampler;
			}
		}

		private static void DrawAfterPlayers(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			if (Main.gameMenu || Main.dedServ)
				return;

			CollectActiveUltimates();
			if (activeUltsScratch.Count == 0)
				return;

			Effect ultQuad = ShaderLoader.UltQuadShader;
			if (!IsUltShaderAndRenderHealthy || ultQuad == null || ultQuad.IsDisposed)
				return;

			EnsureAssets();
			Matrix transformMatrix = BuildWorldProjectionMatrix();

			BlendState origBlend = graphicsDevice.BlendState;
			RasterizerState origRaster = graphicsDevice.RasterizerState;
			DepthStencilState origDepth = graphicsDevice.DepthStencilState;
			SamplerState origSampler = graphicsDevice.SamplerStates[0];
			Texture origTexture0 = graphicsDevice.Textures[0];

			try
			{
				for (int i = 0; i < activeUltsScratch.Count; i++)
				{
					RenderUltimateFrontOfPlayer(spriteBatch, graphicsDevice, ultQuad, transformMatrix, activeUltsScratch[i]);
				}
				consecutiveRenderFailures = 0;
			}
			catch (Exception ex)
			{
				consecutiveRenderFailures++;
				IsUltShaderAndRenderHealthy = false;
				ModContent.GetInstance<WeepForTheDeparted>()?.Logger.Warn($"[Ult3DRenderHandle] DrawAfterPlayers fallback triggered (#{consecutiveRenderFailures}): {ex}");
			}
			finally
			{
				graphicsDevice.Textures[0] = origTexture0;
				graphicsDevice.BlendState = origBlend;
				graphicsDevice.RasterizerState = origRaster;
				graphicsDevice.DepthStencilState = origDepth;
				graphicsDevice.SamplerStates[0] = origSampler;
			}
		}

		private static void RenderUltimateBehindPlayer(
			SpriteBatch sb,
			GraphicsDevice gd,
			Effect ultQuad,
			Matrix transformMatrix,
			SlashedDreamUltimate ult)
		{
			Vector2 origin = ult.SafeFrameOrigin;
			int facing = ult.LockedFacingDir;
			float playerZ = ult.PlayerPos3D.Z;

			Vector2 cameraDrift = ult.Owner.TryGetModPlayer<NaughtPlayer>(out var np) && np.UltCameraLocked
				? (Main.screenPosition - np.UltBaseAnchorScreenPos)
				: Vector2.Zero;

			gd.RasterizerState = RasterizerState.CullNone;
			gd.DepthStencilState = DepthStencilState.None;

			// 1. Reflective Water Surface Ripples (projected on water plane with subtle depth parallax)
			DrawWaterRipples(gd, ultQuad, transformMatrix, ult, origin, facing, cameraDrift);

			// 2. Far Layer of 3D Slash Ribbons (behind player in Z)
			DrawSlashRibbonsSplit(gd, transformMatrix, ult, origin, facing, playerZ, drawNearHalf: false);

			// 3. Z-sorted 3D Afterimage Ghosts via native NihilityAfterimageRenderer directly onto screenTarget
			DrawAfterimages(sb, ult, origin, facing);

			// 4a. Blade behind player when mid-Z sits further back than player Z
			if (!ult.IsSheathPoseActive && ult.BladeMidZ < playerZ - 6f)
			{
				DrawBladeGhostsAndSword(gd, ultQuad, transformMatrix, ult, origin, facing);
			}
		}

		private static void RenderUltimateFrontOfPlayer(
			SpriteBatch sb,
			GraphicsDevice gd,
			Effect ultQuad,
			Matrix transformMatrix,
			SlashedDreamUltimate ult)
		{
			Vector2 origin = ult.SafeFrameOrigin;
			int facing = ult.LockedFacingDir;
			float playerZ = ult.PlayerPos3D.Z;

			gd.RasterizerState = RasterizerState.CullNone;
			gd.DepthStencilState = DepthStencilState.None;

			// 4b. Blade / Sheath in front of native player
			bool drawBladeBehind = !ult.IsSheathPoseActive && ult.BladeMidZ < playerZ - 6f;
			if (!drawBladeBehind)
			{
				if (ult.IsSheathPoseActive)
				{
					DrawSheathAndHilt3D(sb, ult, origin, facing);
				}
				else
				{
					DrawBladeGhostsAndSword(gd, ultQuad, transformMatrix, ult, origin, facing);
				}
			}

			// 5. Near Layer of 3D Slash Ribbons (in front of player in Z)
			DrawSlashRibbonsSplit(gd, transformMatrix, ult, origin, facing, playerZ, drawNearHalf: true);

			// 6. Monumental Cleaved Reality Seams (Stygian Resurge & dimensional scars)
			DrawCleavedSeams(gd, transformMatrix, ult);

			// 7. Subtle Dark-Crimson Edge Vignette Anchoring Smooth Camera Glides
			if (ult.Owner.whoAmI == Main.myPlayer && ult.Owner.TryGetModPlayer<NaughtPlayer>(out var np) && np.UltCameraVignetteIntensity > 0.01f)
			{
				DrawFramingVignette(gd, ultQuad, np.UltCameraVignetteIntensity);
			}

			// 8. Scabbard Mouth / Blade Condensation Anamorphic Gleam Flashes
			DrawGleamFlashes(sb, ult);
		}
	}
}
