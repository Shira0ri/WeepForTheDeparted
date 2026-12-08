using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals
{
#pragma warning disable CS0618
	public class NihilityDomainShaderData : ScreenShaderData
	{
		public NihilityDomainShaderData(Ref<Effect> shader, string passName) : base(shader, passName)
		{
		}
#pragma warning restore CS0618

		public override void Apply()
		{
			Effect effect = Shader;
			if (effect != null)
			{
				Vector2 screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
				effect.Parameters["uScreenSize"]?.SetValue(screenSize);
				effect.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
				float currentOpacity = (NihilityDomainSystem.IsDomainActive || NihilityDomainSystem.DomainClosingActive) ? NihilityDomainSystem.DomainIntensity : 0f;
				effect.Parameters["uOpacity"]?.SetValue(currentOpacity);
				effect.Parameters["uNegativeFlash"]?.SetValue(NihilityDomainSystem.NegativeFlash);
				effect.Parameters["uAnomalyPulse"]?.SetValue(NihilityDomainSystem.AnomalyPulse);
				effect.Parameters["uFallbackGrade"]?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);

				bool waveActive = NihilityDomainSystem.DomainRevealActive || NihilityDomainSystem.DomainClosingActive || NihilityDomainSystem.IsPartialDomain;

				Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
				var (rippleUV, rippleRadiusNorm) = NihilityDomainSystem.ProjectMask(NihilityDomainSystem.DomainRevealOrigin,
					NihilityDomainSystem.DomainRevealRadius, Main.screenPosition, screenSize, matrix);
				var (audienceUV, audienceRadius) = NihilityDomainSystem.ProjectMask(NihilityDomainSystem.DomainRevealOrigin,
					NihilityDomainSystem.ActiveAudienceMaxRadius, Main.screenPosition, screenSize, matrix);
				bool multiplayer = Main.netMode == NetmodeID.MultiplayerClient;
				effect.Parameters["uAudienceActive"]?.SetValue(multiplayer ? 1f : 0f);
				effect.Parameters["uAudienceCenter"]?.SetValue(audienceUV);
				effect.Parameters["uAudienceRadius"]?.SetValue(audienceRadius);
				effect.Parameters["uMaskAmbient"]?.SetValue(multiplayer && !DomainNet.ViewportInside(NihilityDomainSystem.DomainRevealOrigin)
					? (WeepCompatibility.HasNotQuiteNitrate ? 0.50f : 0.28f) : 0f);

				effect.Parameters["uRippleCenter"]?.SetValue(rippleUV);
				effect.Parameters["uRippleRadius"]?.SetValue(rippleRadiusNorm);
				effect.Parameters["uRippleActive"]?.SetValue(waveActive ? 1.0f : 0.0f);

				float resIntensity = NihilityDomainSystem.ResonanceIntensity;
				var (resUV, resRadiusNorm) = NihilityDomainSystem.ProjectResonanceMask(NihilityDomainSystem.ResonanceOrigin,
					NihilityDomainSystem.ResonanceWaveRadius, Main.screenPosition, screenSize, matrix);
				effect.Parameters["uPurpleResonance"]?.SetValue(resIntensity);
				effect.Parameters["uResWaveCenter"]?.SetValue(resUV);
				effect.Parameters["uResWaveRadius"]?.SetValue(resRadiusNorm);
				effect.Parameters["uResWaveActive"]?.SetValue(NihilityDomainSystem.ResonanceWaveActive ? 1.0f : 0.0f);
			}

			base.Apply();
		}
	}

	public partial class NihilityDomainSystem : ModSystem
	{
		public const string FilterName = "WeepForTheDeparted:NihilityDomain";
		private static Filter domainFilter;
		private static bool skyRegistered;

		public static bool IsDomainActive { get; private set; }
		public static bool IsPartialDomain { get; private set; }
		public static bool IsFullDomainActive => IsDomainActive && !IsPartialDomain;
		public static float ActiveAudienceMaxRadius => Main.netMode == NetmodeID.MultiplayerClient
			? (DomainNet.Selected?.ActiveMaxRadius ?? DomainNet.MaxRadius)
			: (IsPartialDomain ? WeepBalance.Active.PartialDomainRadiusPx : DomainRevealMaxRadius);
		public static float DomainIntensity { get; set; } = 0f;
		public static float TargetIntensity { get; set; } = 0f;
		public static float NegativeFlash { get; set; } = 0f;
		public static float AnomalyPulse { get; set; } = 0f;
		public static float TimeStopFactor { get; set; } = 1f;
		public static float MusicSilenceFactor { get; set; } = 0f;
		public static float TargetMusicSilence { get; set; } = 0f;

		// Wave 1: Domain Activation Reveal & Reverse Closing Wave
		public static bool DomainRevealActive { get; set; } = false;
		public static bool DomainClosingActive { get; set; } = false;
		public static Vector2 DomainRevealOrigin { get; set; }
		public static float DomainRevealRadius { get; set; } = 0f;
		public static float DomainRevealMaxRadius { get; set; } = 2800f;
		public static float DomainRevealProgress { get; set; } = 0f;
		public static float DomainRevealStep { get; set; } = 1f / 300f; // 5.0s for opening
		public static float DomainCloseStep { get; set; } = 1f / 150f;  // 2.5s for reverse wave

		// Wave 2: Ultimate Terrain Darkening (3.0s expand on unsheath, reverse contraction during sheathing to restore terrain)
		public static bool UltWaveActive { get; set; } = false;
		public static bool UltWaveClosingActive { get; set; } = false;
		public static Vector2 UltWaveOrigin { get; set; }
		public static float UltWaveRadius { get; set; } = 0f;
		public static float UltWaveMaxRadius { get; set; } = 2800f;
		public static float UltWaveProgress { get; set; } = 0f;
		public static float UltWaveStep { get; set; } = 1f / 180f;
		public static float UltWaveCloseStep { get; set; } = 1f / 154f;
		internal static Vector3 FallbackRed => Vector3.Lerp(Vector3.One, new Vector3(1.18f, 1f, 1.04f),
			WeepCompatibility.HasNotQuiteNitrate ? 0f : DomainIntensity * MathHelper.Clamp(DomainRevealRadius / 1200f, 0f, 1f));
		public static float WorldDarkenAmount { get; set; } = 0f;
		public static float TargetWorldDarken { get; set; } = 0f;

		internal static (Vector2 Center, float Radius) ProjectMask(Vector2 worldCenter, float radius,
			Vector2 viewOrigin, Vector2 targetSize, Matrix matrix)
		{
			Vector2 center = worldCenter - viewOrigin;
			if (Main.netMode == NetmodeID.MultiplayerClient)
			{
				center = Vector2.Transform(center, matrix);
				radius *= Vector2.TransformNormal(Vector2.UnitY, matrix).Length();
			}
			return (center / targetSize, radius / targetSize.Y);
		}

		private static int visibleCaster = -1;

		private static void ApplySpectatorField()
		{
			DomainNet.Select();
			bool changed = visibleCaster != DomainNet.SelectedCaster;
			visibleCaster = DomainNet.SelectedCaster;
			if (changed)
				NegativeFlash = AnomalyPulse = 0f;

			if (DomainNet.Selected is not { } field)
			{
				if (IsDomainActive) DeactivateDomain();
				TargetMusicSilence = 0f;
				return;
			}

			if (!IsDomainActive && skyRegistered)
				SkyManager.Instance.Activate(BlackHoleSky.Name);
			IsDomainActive = true;
			IsPartialDomain = field.IsPartial;
			UltWaveMaxRadius = field.ActiveMaxRadius;
			DomainIntensity = TargetIntensity = field.IsPartial && field.Wave == 0 && field.WaveRadius <= 1f ? 0f : 1f;
			DomainRevealActive = field.Phase == 1;
			DomainClosingActive = field.Phase == 3;
			DomainRevealOrigin = field.AudienceOrigin(visibleCaster);
			DomainRevealRadius = field.IsPartial ? field.WaveRadius : field.Radius;
			DomainRevealProgress = field.Progress;
			UltWaveActive = field.Wave == 1;
			UltWaveClosingActive = field.Wave == 3;
			UltWaveOrigin = field.WaveOrigin;
			UltWaveRadius = field.WaveRadius;
			UltWaveProgress = field.WaveProgress;
			WorldDarkenAmount = TargetWorldDarken = field.Wave > 0 ? 1f : 0f;
			TargetMusicSilence = CasterProjectile.Find<SlashedDreamUltimate>(visibleCaster) is { Timer: >= 60 } ? 1f : 0f;
		}

		public static void StartDomainReveal(Vector2 origin, float durationTicks = 300f)
		{
			DomainRevealActive = true;
			DomainClosingActive = false;
			DomainRevealOrigin = origin;
			DomainRevealRadius = 0f;
			DomainRevealProgress = 0f;
			DomainRevealStep = 1f / Math.Max(1f, durationTicks);
		}

		public static void StartDomainClosing(Vector2? origin = null)
		{
			if (Main.dedServ || !IsDomainActive || DomainClosingActive)
				return;

			DomainClosingActive = true;
			DomainRevealActive = false;

			// If opening wave was still running, contract smoothly from its current radius!
			// Otherwise start contracting from max radius!
			if (DomainRevealProgress >= 1f || DomainRevealRadius <= 0f)
			{
				DomainRevealProgress = 1f;
				DomainRevealRadius = DomainRevealMaxRadius;
			}

			DomainRevealOrigin = origin ?? (Main.LocalPlayer?.Center ?? Vector2.Zero);
			DomainCloseStep = 1f / 150f; // 2.5s closing reverse wave

			// Play domain collapse audio cue: reversing gong / resonant chime
			SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.40f, Volume = 0.85f }, DomainRevealOrigin);
		}

		public static void StartReflectionRipple(Vector2 origin, float? maxRadius = null)
		{
			// Ultimate unsheath wave: 3.0 seconds (180 ticks), darkens mundane terrain into domain reflection
			UltWaveMaxRadius = maxRadius ?? DomainRevealMaxRadius;
			UltWaveActive = true;
			UltWaveClosingActive = false;
			UltWaveOrigin = origin;
			UltWaveRadius = 0f;
			UltWaveProgress = 0f;
			UltWaveStep = 1f / 180f;
			TargetWorldDarken = 1f;
			WorldDarkenAmount = 1f;

			if (!IsPartialDomain)
			{
				// Ensure full domain background reveal is complete so the background sky is 100% visible
				DomainRevealActive = false;
				DomainClosingActive = false;
				DomainRevealProgress = 1f;
				DomainRevealRadius = DomainRevealMaxRadius;
			}
		}

		public static bool IsPositionInsideDomain(Vector2 worldPos)
		{
			if (!IsDomainActive || DomainRevealRadius <= 16f)
				return false;

			return Vector2.DistanceSquared(worldPos, DomainRevealOrigin) <= DomainRevealRadius * DomainRevealRadius;
		}

		public static bool IsPositionInsideFullDomain(Vector2 worldPos) =>
			IsFullDomainActive && IsPositionInsideDomain(worldPos);

		public static bool IsPositionInActiveDomain(Vector2 worldPos) =>
			(Main.netMode == NetmodeID.SinglePlayer && IsFullDomainActive && !DomainRevealActive && !DomainClosingActive)
			|| IsPositionInsideDomain(worldPos);

		public static void HoldFullDomainForUlt(Vector2 origin)
		{
			if (Main.dedServ || !IsFullDomainActive)
				return;

			DomainClosingActive = false;
			DomainRevealActive = false;
			DomainRevealProgress = 1f;
			DomainRevealRadius = DomainRevealMaxRadius;
			DomainRevealOrigin = origin;
			TargetIntensity = 1f;
			DomainIntensity = 1f;
		}

		public static void StartPartialDomainUlt(Vector2 origin)
		{
			if (Main.dedServ)
				return;

			IsDomainActive = true;
			IsPartialDomain = true;
			DomainClosingActive = false;
			DomainRevealActive = false;
			DomainRevealOrigin = origin;
			DomainRevealRadius = 0f;
			DomainRevealProgress = 0f;
			UltWaveMaxRadius = WeepBalance.Active.PartialDomainRadiusPx;
			TargetIntensity = 0f;
			DomainIntensity = 0f;
			NegativeFlash = 0f;
			TimeStopFactor = 1f;

			if (skyRegistered)
				SkyManager.Instance.Activate(BlackHoleSky.Name);
		}

		public static void StartReflectionRippleReverse(Vector2 origin, float durationTicks = 154f)
		{
			if (UltWaveClosingActive || (!UltWaveActive && WorldDarkenAmount <= 0.005f))
				return;

			// If the opening wave was still expanding, start seamlessly from its current radius on the quad ease-in curve
			if (!UltWaveActive || UltWaveProgress >= 1f || UltWaveRadius <= 0f)
			{
				UltWaveProgress = 1f;
				UltWaveRadius = UltWaveMaxRadius;
			}
			else
			{
				float currentNorm = MathHelper.Clamp(UltWaveRadius / UltWaveMaxRadius, 0f, 1f);
				UltWaveProgress = (float)Math.Sqrt(currentNorm);
			}

			UltWaveActive = false;
			UltWaveClosingActive = true;
			UltWaveOrigin = origin;
			UltWaveCloseStep = UltWaveProgress / Math.Max(1f, durationTicks);
			TargetWorldDarken = 1f;
			WorldDarkenAmount = 1f;
		}

		public static void ResetReflectionRipple()
		{
			UltWaveActive = false;
			UltWaveClosingActive = false;
			UltWaveProgress = 0f;
			UltWaveRadius = 0f;
			TargetWorldDarken = 0f;
			WorldDarkenAmount = 0f;
		}

		public static void ActivateDomain(Vector2? origin = null)
		{
			// If already active and not closing, do not re-trigger domain activation
			if (Main.dedServ || (IsDomainActive && !DomainClosingActive))
				return;

			IsDomainActive = true;
			IsPartialDomain = false;
			UltWaveMaxRadius = DomainRevealMaxRadius;
			DomainClosingActive = false;
			TargetIntensity = 1f;
			DomainIntensity = 1f; // All domain gameplay effects active immediately on activation!
			NegativeFlash = 0f;   // No jarring screen inversion; world remains normal until wave travels
			TimeStopFactor = 1f;  // Normal speed during domain; time dilation is reserved for the ultimate!

			Vector2 ripplePos = origin ?? (Main.LocalPlayer?.Center ?? Vector2.Zero);
			// Domain activation ripple: 5.0 seconds (300 ticks), gradually reveals background domain without unrendering terrain
			StartDomainReveal(ripplePos, durationTicks: 300f);

			if (skyRegistered)
				SkyManager.Instance.Activate(BlackHoleSky.Name);
		}

		public static void DeactivateDomain()
		{
			IsDomainActive = false;
			IsPartialDomain = false;
			UltWaveMaxRadius = DomainRevealMaxRadius;
			DomainClosingActive = false;
			DomainRevealActive = false;
			DomainRevealProgress = 0f;
			DomainRevealRadius = 0f;
			TargetIntensity = 0f;
			DomainIntensity = 0f;
			TimeStopFactor = 1f;
			TargetMusicSilence = 0f;
			ResetReflectionRipple();
			ResetPurpleResonance();

			if (!Main.dedServ && skyRegistered)
				SkyManager.Instance.Deactivate(BlackHoleSky.Name);
		}
	}
}
