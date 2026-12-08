using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtHeldSwing : WeepProjectile
	{
		private const float BladePathStart = 0.06f;
		private const float BladePathEnd = 0.94f;

		private float bladeRotation;
		private float bladePrevRotation;
		private float bladeDepth;
		private float bladeOpacity;
		private int bladeFacing = 1;
		private bool bladeFlipVertically;
		private bool bladePoseInitialized;
		private bool bladeInBurst;
		private bool bladeLanding;
		private float bladeSpeedFade;
		private float bladeScale = 1f;
		private float bladeDepthAmpPx = 150f;
		private Player.CompositeArmStretchAmount bladeArmStretch = Player.CompositeArmStretchAmount.Full;
		private Vector2 bladeHandWorld;

		private float impactRecoil;
		private float impactRecoilSign = 1f;
		private float bladeScalePulse;

		private Vector2 CenterOf(ActiveSlash a) => Owner.MountedCenter + a.Aim.ToRotationVector2() * a.Def.OffsetAlongAim;

		private Vector2 BladeHandPivot(int facing) => Owner.MountedCenter + new Vector2(facing * 3f, -4f * Owner.gravDir);

		private float BladePathRotation(in NaughtSlashArcDef def, float aim, int facing, float u)
		{
			Vector2 center = Owner.MountedCenter + aim.ToRotationVector2() * def.OffsetAlongAim;
			Vector2 edge = NaughtSlashArcRenderer.StaticPointAt(in def, center, MathHelper.Clamp(u, BladePathStart, BladePathEnd));
			Vector2 fromHand = edge - BladeHandPivot(facing);
			return fromHand.LengthSquared() > 1f ? fromHand.ToRotation() : aim;
		}

		private float PathSweepSign(in NaughtSlashArcDef def, float aim, int facing)
		{
			float rotA = BladePathRotation(in def, aim, facing, BladePathStart);
			float rotB = BladePathRotation(in def, aim, facing, BladePathStart + 0.12f);
			return MathHelper.WrapAngle(rotB - rotA) >= 0f ? 1f : -1f;
		}

		private static float LerpAngle(float from, float to, float amount)
			=> from + MathHelper.WrapAngle(to - from) * MathHelper.Clamp(amount, 0f, 1f);

		private static float NearWeight(float depth) => NaughtSlashArcRenderer.SmoothStep01((depth + 0.30f) / 0.30f);

		private static float DepthDim(float depth) => MathHelper.Lerp(1f, 0.72f, MathHelper.Clamp(-depth, 0f, 1f));

		private float DepthScale(float depth)
			=> MathHelper.Clamp(MathHelper.Lerp(1f, NaughtSlashArcRenderer.PerspectiveK(depth * bladeDepthAmpPx), 0.55f), 0.86f, 1.14f);

		private void UpdateBladePose()
		{
			DecaySmears();
			bladeInBurst = false;
			bladeLanding = false;
			bladeSpeedFade *= 0.55f;

			if (ActiveSlashes.Count == 0)
			{
				bladeOpacity = 0f;
				bladePoseInitialized = false;
				return;
			}

			ActiveSlash a = ActiveSlashes[^1];
			float lt = MathF.Max(0f, ComboAge - a.BirthAge);
			bladeFacing = a.Facing;
			bladeOpacity = 1f;

			float depthAmp = NaughtSlashArcRenderer.DepthAmp(in a.Def);
			bladeDepthAmpPx = depthAmp > 0f ? depthAmp * 0.9f : 150f;

			float sweepSign = PathSweepSign(in a.Def, a.Aim, a.Facing);
			bladeFlipVertically = sweepSign < 0f;

			Texture2D bladeTex = GetBladeTexture();
			float texLen = bladeTex != null ? GetTexBladeLength(bladeTex) : 176f;
			bladeScale = a.ReachPx / texLen;

			float startRot = BladePathRotation(in a.Def, a.Aim, a.Facing, BladePathStart);
			float targetRotation;
			float targetDepth;
			var stretch = Player.CompositeArmStretchAmount.Full;

			if (lt < a.Def.GatherFrames)
			{
				float gT = NaughtSlashArcRenderer.EaseOutCubic((lt + 1f) / (a.Def.GatherFrames + 1f));
				float pull = a.Beat == 3 ? 0.62f : 0.52f;
				float chamberRot = startRot - sweepSign * pull;
				float fromRot = a.HasGatherFrom ? a.GatherFromRot : startRot - sweepSign * pull * 0.5f;
				targetRotation = LerpAngle(fromRot, chamberRot, gT);
				targetDepth = MathHelper.Lerp(a.HasGatherFrom ? a.GatherFromDepth : 0f, -0.60f, gT);
				stretch = Player.CompositeArmStretchAmount.ThreeQuarters;
			}
			else if (lt <= a.Def.SweepFrames)
			{
				bladeInBurst = true;
				bladeLanding = lt + speedMult > a.Def.SweepFrames;
				float sweepP = MathHelper.Clamp(NaughtSlashArcRenderer.Sweep(in a.Def, lt), 0f, 1f);
				float edgeU = MathHelper.Clamp(sweepP * 1.04f, BladePathStart, BladePathEnd);
				targetRotation = BladePathRotation(in a.Def, a.Aim, a.Facing, edgeU)
					+ (bladeLanding ? sweepSign * 0.07f : 0f);
				targetDepth = depthAmp > 0f
					? NaughtSlashArcRenderer.DepthAt(in a.Def, edgeU) / depthAmp
					: MathHelper.Lerp(-0.4f, 0.9f, sweepP);
			}
			else
			{
				float endRot = BladePathRotation(in a.Def, a.Aim, a.Facing, BladePathEnd);
				float endDepth = depthAmp > 0f
					? NaughtSlashArcRenderer.DepthAt(in a.Def, BladePathEnd) / depthAmp
					: 0.85f;
				targetRotation = endRot + MathF.Sin(ComboAge * 0.85f) * 0.011f;
				targetDepth = endDepth;
			}

			float recoilOffset = 0f;
			if (impactRecoil > 0.01f)
			{
				recoilOffset = -impactRecoilSign * 0.07f * impactRecoil;
				impactRecoil *= 0.62f;
			}
			else
			{
				impactRecoil = 0f;
			}

			bladeScalePulse *= 0.72f;
			if (bladeScalePulse < 0.002f)
				bladeScalePulse = 0f;

			bladeArmStretch = stretch;

			if (!bladePoseInitialized)
			{
				bladeRotation = targetRotation + recoilOffset;
				bladePrevRotation = bladeRotation;
				bladeDepth = targetDepth;
				bladePoseInitialized = true;
				return;
			}

			bladePrevRotation = bladeRotation;
			bladeRotation = targetRotation + recoilOffset;
			float absDelta = MathF.Abs(MathHelper.WrapAngle(bladeRotation - bladePrevRotation));
			bladeSpeedFade = MathF.Max(bladeSpeedFade, MathHelper.Clamp((absDelta - 0.30f) / 0.55f, 0f, 1f));
			if (bladeLanding)
				bladeSpeedFade = 0f;

			float prevDepth = bladeDepth;
			bladeDepth = bladeLanding
				? targetDepth
				: MathHelper.Lerp(bladeDepth, targetDepth, bladeInBurst ? 0.85f : 0.5f);

			PushSmearSample(prevDepth);
		}

		private void PlayMelodicSlashSound(int beat)
		{
			if (Main.dedServ)
				return;

			(float swingPitch, float volume) = beat switch
			{
				0 => (0.18f, 0.70f),
				1 => (0.38f, 0.68f),
				2 => (0.56f, 0.72f),
				_ => (0.80f, 0.85f)
			};

			SoundEngine.PlaySound(WeepSound.KatanaSwing with { Pitch = swingPitch, Volume = volume }, Owner.MountedCenter);
			if (beat == 3)
				SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.88f, Pitch = -0.50f }, Owner.MountedCenter);
		}

		private void UpdatePlayerPose()
		{
			Owner.heldProj = Projectile.whoAmI;
			Owner.direction = bladeFacing;
			Owner.itemTime = Owner.itemAnimation = 2;
			Owner.itemRotation = (bladeRotation.ToRotationVector2() * Owner.direction).ToRotation();

			float armRotation = bladeRotation - MathHelper.PiOver2;
			bladeHandWorld = Owner.GetFrontHandPosition(bladeArmStretch, armRotation);
			Projectile.Center = Owner.MountedCenter;
			Projectile.timeLeft = 10;
		}
	}
}
