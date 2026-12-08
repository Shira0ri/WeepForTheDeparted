using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals
{
	public partial class NihilityDomainSystem : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;

			IL_Main.UpdateAudio += ScaleWorldAudio;
			IL_ActiveSound.Update += ScaleAmbientSound;

			try
			{
				On_FilterManager.EndCapture += Hook_FilterManager_EndCapture;

				SkyManager.Instance[BlackHoleSky.Name] = new BlackHoleSky();
				skyRegistered = true;
				Filters.Scene[BlackHoleSky.Name] = new Filter(new ScreenShaderData("FilterMiniTower").UseColor(0.03f, 0.03f, 0.06f).UseOpacity(0f), EffectPriority.High);

				Effect domainShader = ShaderLoader.NihilityDomainShader;
				if (domainShader != null)
				{
					domainFilter = new Filter(new NihilityDomainShaderData(new Ref<Effect>(domainShader), "P0"), EffectPriority.VeryHigh);
				}
				else if (WeepCompatibility.HasNotQuiteNitrate)
				{
					domainFilter = new Filter(new ScreenShaderData("FilterMiniTower")
						.UseColor(0.08f, 0.02f, 0.05f)
						.UseOpacity(0f), EffectPriority.VeryHigh);
				}

				if (domainFilter != null)
					Filters.Scene[FilterName] = domainFilter;
			}
			catch (Exception ex)
			{
				domainFilter = null;
				ModContent.GetInstance<WeepForTheDeparted>()?.Logger.Warn("Failed to register NihilityDomain filter: " + ex.Message);
			}
		}

		public override void OnWorldUnload()
		{
			if (Main.dedServ)
				return;

			foreach (Projectile projectile in Main.ActiveProjectiles)
				if (projectile.ModProjectile is SlashedDreamUltimate ultimate)
					ultimate.StopUltMusic();
			DeactivateDomain();
			ResetPurpleResonance();
			UpdateDomainFilter(0f);
			NegativeFlash = AnomalyPulse = MusicSilenceFactor = 0f;
			visibleCaster = -1;
			DomainStarSystem.Clear();
		}

		private static float ScaleVolume(float volume) => Main.netMode == NetmodeID.MultiplayerClient
			? volume * (1f - MusicSilenceFactor) : volume;

		private static void ScaleWorldAudio(ILContext il)
		{
			var cursor = new ILCursor(il);
			if (cursor.TryGotoNext(MoveType.After, i => i.MatchLdsfld<Main>(nameof(Main.musicVolume)),
				i => i.OpCode == OpCodes.Mul))
				cursor.EmitDelegate<Func<float, float>>(ScaleVolume);
			ScaleAmbientSound(il);
		}

		private static void ScaleAmbientSound(ILContext il)
		{
			var cursor = new ILCursor(il);
			while (cursor.TryGotoNext(MoveType.After, i => i.MatchLdsfld<Main>(nameof(Main.ambientVolume))))
				cursor.EmitDelegate<Func<float, float>>(ScaleVolume);
		}

		public override void Unload()
		{
			TargetMusicSilence = 0f;
			MusicSilenceFactor = 0f;

			if (!Main.dedServ)
			{
				OnWorldUnload();
				IL_Main.UpdateAudio -= ScaleWorldAudio;
				IL_ActiveSound.Update -= ScaleAmbientSound;
				domainFilter = null;
				skyRegistered = false;
				On_FilterManager.EndCapture -= Hook_FilterManager_EndCapture;
			}
		}

		private static void UpdateDomainFilter(float opacity)
		{
			if (Main.dedServ || domainFilter == null)
				return;
			if (Main.netMode == NetmodeID.MultiplayerClient && domainFilter.GetShader() is not NihilityDomainShaderData
				&& !DomainNet.ViewportInside(DomainRevealOrigin))
				opacity = 0f;

			if (opacity > 0.01f)
			{
				if (!domainFilter.IsActive())
					Filters.Scene.Activate(FilterName, Main.LocalPlayer.Center);

				domainFilter.GetShader().UseOpacity(opacity);
			}
			else if (domainFilter.IsActive())
			{
				Filters.Scene.Deactivate(FilterName);
			}
		}

		private static void Hook_FilterManager_EndCapture(On_FilterManager.orig_EndCapture orig, FilterManager self, RenderTarget2D finalTexture, RenderTarget2D screenTarget1, RenderTarget2D screenTarget2, Color clearColor)
		{
			orig(self, finalTexture, screenTarget1, screenTarget2, clearColor);

			// The legacy grade restores NPC colors after capture. The fallback grades NPCs with the world.
			if (WeepCompatibility.HasNotQuiteNitrate && IsDomainActive && DomainIntensity > 0.05f && !Main.gameMenu)
			{
				SpriteBatch sb = Main.spriteBatch;
				sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

				Rectangle screenRect = new Rectangle((int)Main.screenPosition.X - 100, (int)Main.screenPosition.Y - 100, Main.screenWidth + 200, Main.screenHeight + 200);

				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC npc = Main.npc[i];
					if (npc.active && !npc.friendly && !npc.isLikeATownNPC && npc.Hitbox.Intersects(screenRect)
						&& (Main.netMode == NetmodeID.SinglePlayer || DomainNet.IsNearby(npc.Center, DomainRevealOrigin)))
					{
						// Do not redraw whole intact NPC over active dismemberment slices!
						if (NihilityDismemberNPC.CanTakeOverDraw(npc))
							continue;

						if (IsPartialDomain && !IsPositionInsideDomain(npc.Center))
							continue;

						Main.instance.DrawNPCDirect(sb, npc, false, Main.screenPosition);
					}
				}

				sb.End();
			}
		}

		public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
		{
			if (Main.dedServ || IsPartialDomain || (!IsDomainActive && !DomainClosingActive) || DomainIntensity <= 0.005f
				|| !DomainNet.ViewportInside(DomainRevealOrigin))
				return;

			// Dim ambient lighting with the reveal and closing waves.
			float waveDim = (DomainRevealActive || DomainClosingActive)
				? MathHelper.Clamp(DomainRevealRadius / 1200f, 0f, 1f)
				: 1f;

			float effectIntensity = DomainIntensity * waveDim;
			if (effectIntensity <= 0.005f)
				return;

			bool hasNotQuiteNitrate = WeepCompatibility.HasNotQuiteNitrate;
			float tileDim = hasNotQuiteNitrate ? 0.92f : 0.56f;
			float backgroundDim = hasNotQuiteNitrate ? 0.98f : 0.72f;
			tileColor = Color.Lerp(tileColor, Color.Black, effectIntensity * tileDim);
			backgroundColor = Color.Lerp(backgroundColor, Color.Black, effectIntensity * backgroundDim);
		}

		public override void PostUpdateEverything()
		{
			if (Main.dedServ)
				return;

			if (Main.netMode == NetmodeID.MultiplayerClient)
				ApplySpectatorField();

			// Smooth transition for domain intensity
			DomainIntensity = MathHelper.Lerp(DomainIntensity, TargetIntensity, 0.12f);
			if (Math.Abs(DomainIntensity - TargetIntensity) < 0.005f)
				DomainIntensity = TargetIntensity;

			UpdateDomainWaves();
			UpdatePurpleResonance();
			UpdateMusicAndFlashes();

			// Handle Filter activation & ambient rain/collapse dust
			float filterOpacity = (IsDomainActive || DomainClosingActive) ? DomainIntensity : 0f;
			UpdateDomainFilter(filterOpacity);
			if (filterOpacity > 0.01f)
				SpawnDomainAmbientDust();
		}

		private static void UpdateDomainWaves()
		{
			// Advance domain reveal wave expansion (Wave 1 Opening: 5.0s)
			if (Main.netMode == NetmodeID.SinglePlayer && DomainRevealActive)
			{
				DomainRevealProgress = Math.Min(DomainRevealProgress + DomainRevealStep, 1f);
				float t = 1f - DomainRevealProgress;
				DomainRevealRadius = (1f - t * t) * DomainRevealMaxRadius;

				if (DomainRevealProgress >= 1f)
					DomainRevealActive = false;
			}

			// Full Domain 9s open hold countdown (paused while Ultimate is active)
			if (Main.netMode == NetmodeID.SinglePlayer && IsFullDomainActive && !DomainRevealActive && !DomainClosingActive
				&& Main.LocalPlayer is { active: true } localPlayer
				&& localPlayer.TryGetModPlayer<Players.NaughtPlayer>(out var naughtLocal)
				&& !naughtLocal.IsInUltimate && !Systems.NihilityTimeStopSystem.IsFrozen)
			{
				if (naughtLocal.DomainHoldTimer > 0)
					naughtLocal.DomainHoldTimer--;
				if (naughtLocal.DomainHoldTimer <= 0)
					StartDomainClosing(localPlayer.Center);
			}

			// Advance domain reverse closing wave contraction (Wave 1 Reverse: 2.5s)
			if (Main.netMode == NetmodeID.SinglePlayer && DomainClosingActive)
			{
				DomainRevealProgress = Math.Max(0f, DomainRevealProgress - DomainCloseStep);

				if (Main.LocalPlayer != null && Main.LocalPlayer.active)
					DomainRevealOrigin = Main.LocalPlayer.Center;

				float t = DomainRevealProgress;
				DomainRevealRadius = t * t * DomainRevealMaxRadius;

				if (DomainRevealProgress <= 0f)
				{
					DeactivateDomain();
					UpdateDomainFilter(0f);

					SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.1f, Volume = 0.7f }, DomainRevealOrigin);
					SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.35f, Volume = 0.65f }, DomainRevealOrigin);

					if (Main.LocalPlayer is { active: true } lp && lp.TryGetModPlayer<Players.NaughtPlayer>(out var np))
						np.DetonateDomainEchoAndStartCooldown();
				}
			}

			// Advance ultimate terrain darkening wave expansion (Wave 2: 3.0s)
			if (Main.netMode == NetmodeID.SinglePlayer && UltWaveActive)
			{
				UltWaveProgress = Math.Min(UltWaveProgress + UltWaveStep, 1f);
				float t = 1f - UltWaveProgress;
				UltWaveRadius = (1f - t * t) * UltWaveMaxRadius;

				if (UltWaveProgress >= 1f)
					UltWaveActive = false;
			}

			// Advance ultimate reverse wave contraction during sheathing to restore terrain rendering
			if (Main.netMode == NetmodeID.SinglePlayer && UltWaveClosingActive)
			{
				UltWaveProgress = Math.Max(0f, UltWaveProgress - UltWaveCloseStep);
				float t = UltWaveProgress;
				UltWaveRadius = t * t * UltWaveMaxRadius;

				if (UltWaveProgress <= 0.0001f)
					ResetReflectionRipple();
			}

			if (Main.netMode == NetmodeID.SinglePlayer && IsPartialDomain)
			{
				DomainRevealRadius = UltWaveRadius;
				TargetIntensity = DomainIntensity = UltWaveRadius > 1f ? 1f : 0f;
			}

			WorldDarkenAmount = MathHelper.Lerp(WorldDarkenAmount, TargetWorldDarken, 0.14f);
			if (Math.Abs(WorldDarkenAmount - TargetWorldDarken) < 0.005f)
				WorldDarkenAmount = TargetWorldDarken;
		}

		private static void UpdateMusicAndFlashes()
		{
			MusicSilenceFactor = MathHelper.Lerp(MusicSilenceFactor, TargetMusicSilence, 0.10f);
			if (Math.Abs(MusicSilenceFactor - TargetMusicSilence) < 0.005f)
				MusicSilenceFactor = TargetMusicSilence;

			if (Main.netMode == NetmodeID.SinglePlayer && MusicSilenceFactor > 0.001f && Main.musicFade != null)
			{
				float maxMusicVol = 1f - MusicSilenceFactor;
				for (int i = 0; i < Main.musicFade.Length; i++)
				{
					if (Main.musicFade[i] > maxMusicVol)
						Main.musicFade[i] = maxMusicVol;
				}
			}

			if (DomainIntensity > 0.01f)
				DomainStarSystem.Update();

			NegativeFlash = NegativeFlash > 0.01f ? MathHelper.Lerp(NegativeFlash, 0f, 0.22f) : 0f;
			AnomalyPulse = AnomalyPulse > 0.01f ? MathHelper.Lerp(AnomalyPulse, 0f, 0.15f) : 0f;
		}

		private static void SpawnDomainAmbientDust()
		{
			// Spawn atmospheric falling red/silver rain and ash particles when fully open or opening
			if (!DomainClosingActive && (!DomainRevealActive || DomainRevealProgress > 0.35f) && Main.rand.NextBool(2))
			{
				Vector2 spawnPos = Main.screenPosition + new Vector2(Main.rand.NextFloat(Main.screenWidth), -20f);
				if (Main.netMode != NetmodeID.MultiplayerClient || DomainNet.IsNearby(spawnPos, DomainRevealOrigin))
				{
					Dust d = Dust.NewDustPerfect(spawnPos, DustID.CrimsonTorch, new Vector2(Main.rand.NextFloat(-2f, -1f), Main.rand.NextFloat(8f, 16f)), 0, Color.Lerp(Color.Crimson, Color.White, Main.rand.NextFloat(0.3f)), Main.rand.NextFloat(0.8f, 1.4f));
					d.noGravity = true;
				}
			}

			// Spawn suction convergence particles collapsing into the player during the reverse closing wave
			if (DomainClosingActive && Main.rand.NextBool(2) && DomainRevealRadius > 20f)
			{
				Vector2 dustOffset = Main.rand.NextVector2CircularEdge(Math.Min(DomainRevealRadius * 0.85f, 900f), Math.Min(DomainRevealRadius * 0.85f, 900f));
				Vector2 dustPos = DomainRevealOrigin + dustOffset;
				Vector2 dustVel = (DomainRevealOrigin - dustPos).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(8f, 16f);
				Dust d = Dust.NewDustPerfect(dustPos, DustID.CrimsonTorch, dustVel, 0, Color.Lerp(Color.Crimson, Color.White, 0.35f), Main.rand.NextFloat(0.9f, 1.4f));
				d.noGravity = true;
			}
		}
	}
}
