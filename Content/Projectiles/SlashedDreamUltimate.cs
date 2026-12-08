using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate : WeepProjectile
	{
		public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		public int Timer
		{
			get => (int)Projectile.ai[0];
			set => Projectile.ai[0] = value;
		}

		// Slashing stages:
		// 0: Unsheathing stance (240 frames) -> Ready Zanshin stance
		// 1: Rainblade 1 executed
		// 2: Rainblade 2 executed
		// 3: Rainblade 3 executed
		// 4: Stygian Resurge (finale) executed
		public int SlashStage
		{
			get => (int)Projectile.ai[1];
			set => Projectile.ai[1] = value;
		}

		// Unsheath animation duration: 240 frames (4.0 seconds total)
		public const int UnsheathDuration = 240;

		// 9 seconds to slash at leisure (540 ticks) starting AFTER unsheathing finishes
		public const int MaxSlashingTime = 540;
		private int remainingSlashingTime = MaxSlashingTime;

		private int slashCooldown = 0;
		private int holdTimer = 0;

		// Active 3D choreography state
		private bool isSwinging = false;
		private int swingTimer = 0;
		private int swingDuration = 34;
		private int swingType = 0; // 0 = Rainblade 1, 1 = Rainblade 2, 2 = Rainblade 3, 3 = Stygian Resurge
		private int prePhaseEndTick = 12;
		private int coilEndTick = 17;
		private int blurEndTick = 20;
		private bool preRibbonSpawned = false;
		private bool windupAudioPlayed = false;
		private bool realRibbonSpawned = false;
		private bool resurgeWindupFlashSpawned = false;
		private UltCoord3D stageStartPos3D = UltCoord3D.Zero;
		private float stageStartLean = 0f;

		// Pending delayed impact strike state
		private bool hasPendingStrike = false;
		private int pendingStrikeIndex = 0;
		private float pendingStrikeAngle = 0f;
		private float pendingStrikeTilt = 0f;
		private int impactDelayTimer = 0;
		private bool hasPendingPreemptiveStrike = false;
		private int preemptiveStrikeStage = 0;
		private float preemptiveStrikeAngle = 0f;
		private int preemptiveDelayTimer = 0;
		private bool preemptiveHitDone = false;
		private int hitstopFrames = 0;

		// Reverse sheathing animation state after final slash (synced to AcheronSheath.ogg: 3.74s total, middle silence 2.57s..3.10s, climax peak @ 3.57s = 214t)
		private bool isSheathing = false;
		private int sheathTimer = 0;
		public const int SheathSlideDuration = 154;
		public const int SheathGleamDuration = 20;
		public const int SheathPostDelay = 60;
		public const int SheathFinishDelay = 25;
		public const int MaxSiphonKnotsPerUlt = 9;
		private bool sheathClickDone = false;
		private bool sheathDamageDone = false;
		private UltCoord3D sheathStartPos3D = UltCoord3D.Zero;
		private float sheathStartLean = 0f;
		private const int UltMusicFadeOutTicks = 30;
		private SlotId ultMusicSlot = SlotId.Invalid;
		private float ultMusicFade = 1f;

		// Absolute freeze anchor in world space (player never moves physically into tiles)
		private Vector2 freezePosition = Vector2.Zero;
		private bool hasSetFreezePos = false;

		// 3D Coordinate Anchor & Virtual Transform (read by Ult3DRenderHandle)
		public Vector2 UltOrigin { get; private set; }
		public Vector2 SafeFrameOrigin { get; private set; }
		public int LockedFacingDir { get; private set; } = 1;
		public bool IsPartialDomain { get; set; } = false;

		public UltCoord3D PlayerPos3D { get; private set; } = UltCoord3D.Zero;
		public UltCoord3D PlayerVel3D { get; private set; } = UltCoord3D.Zero;
		public float PlayerLeanShear { get; private set; } = 0f;
		public float PlayerBodyTilt { get; private set; } = 0f;
		public float PlayerWidthScale { get; private set; } = 1f;
		public float PlayerSquashY { get; private set; } = 1f;
		public Vector2 PlayerStretchDir2D { get; private set; } = Vector2.UnitX;
		public float PlayerStretchAmount { get; private set; } = 0f;
		public int VisualDrawDirection { get; private set; } = 1;

		public UltCoord3D Hilt3D { get; private set; } = UltCoord3D.Zero;
		public UltCoord3D Tip3D { get; private set; } = new(120f, 0f, 0f);
		public UltCoord3D BladeBroadsideNormal3D { get; private set; } = new(0f, 1f, 0f);
		public float BladeMidZ => (Hilt3D.Z + Tip3D.Z) * 0.5f;
		public float BladeGlowIntensity { get; private set; } = 0.25f;
		public bool IsSheathPoseActive => Timer <= UnsheathDuration || isSheathing;
		public float CurrentSheathSlideDist { get; private set; } = 0f;

		private UltCoord3D prevHilt3D = UltCoord3D.Zero;
		private UltCoord3D prevTip3D = UltCoord3D.Zero;
		private bool hasPrevBladePose = false;
		private int readyStanceTicks = 0;
		private UltPlayerPose? playerPose;

		public readonly List<UltAfterimage3D> Afterimages = new();
		public readonly List<UltBladeGhost3D> BladeGhosts = new();
		public readonly List<UltWaterRipple3D> WaterRipples = new();
		public readonly List<UltSlashRibbon3D> ActiveRibbons = new();
		public readonly List<UltCleaveSeam3D> ActiveSeams = new();
		public readonly List<UltGleamFlash3D> ActiveGleams = new();

		private const float BaseBladeLength3D = 156f;
		private const float WaterPlaneU = -21f;

		private struct PendingResurgeHit
		{
			public int NpcWhoAmI;
			public uint Generation;
			public int Damage;
			public int DetonatedKnots;
		}

		private readonly List<PendingResurgeHit> pendingResurgeHits = new();
		private int totalKnotsDetonatedInUlt = 0;
		private int siphonHealedHpInUlt = 0;

		public override void SetDefaults()
		{
			Projectile.width = 32;
			Projectile.height = 32;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
			Projectile.scale = 1f;
			Projectile.timeLeft = UnsheathDuration + MaxSlashingTime + 400;
		}

		public override bool? CanDamage() => false;

		public override void AI()
		{
			if (Owner is not { active: true, dead: false, ghost: false })
			{
				Projectile.Kill();
				return;
			}

			// Strictly lock projectile scale to 1.0f so external accessories/modifiers cannot scale the ultimate sword
			Projectile.scale = 1f;

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (!WeepNet.Authority)
			{
				SampleReplica(naughtPlayer);
				return;
			}

			CastId = CasterProjectile.Generation(Projectile);
			Timer++;

			// Lock initial freeze position, 3D origin, facing axis, and camera anchor on activation
			if (!hasSetFreezePos)
			{
				InitializeFreezeAnchor(naughtPlayer);
			}

			LockCaster(naughtPlayer);
			UpdateUltMusic();

			// Physical Hitstop Micro-Pause (freezes motion & ribbon erosion on blade impact for weighty bite)
			if (hitstopFrames > 0)
			{
				hitstopFrames--;
				return;
			}

			// Advance persistent 3D visual lifetimes
			UpdateVisualBuffers();

			ProcessUnsheathMilestones(naughtPlayer);
			ProcessPendingStrikes();

			// 9-second slashing window begins after unsheathing finishes
			if (Timer > UnsheathDuration)
			{
				if (SlashStage < 4)
				{
					UpdateSlashingWindow(naughtPlayer);
				}
				else if (UpdateSheathingSequence(naughtPlayer))
				{
					return;
				}
			}

			// Evaluate current frame's 3D choreography pose, blade transform, gleams, ripples, & afterimages
			UpdateChoreographyAndPlayerPose();
			Owner.direction = VisualDrawDirection >= 0 ? 1 : -1;
			UpdateUltCameraDirector(naughtPlayer);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			// 3D Ultimate visuals are rendered in Ult3DRenderHandle (DrawBeforePlayers / DrawAfterPlayers)
			// bracketing Terraria's native player pass with NaughtPlayer.TransformDrawData.
			return false;
		}
	}
}
