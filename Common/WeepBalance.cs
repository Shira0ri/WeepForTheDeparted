using System.Collections.Immutable;

namespace WeepForTheDeparted.Common
{
	/// <summary>
	/// Single source of truth for Vanilla and Calamity balance profiles and ChrysosLib stage tables.
	/// </summary>
	public static class WeepBalance
	{
		// Stage-indexed base damage tables matching ChrysosVanillaStage (0..13) & ChrysosCalamityStage (0..21)
		public static readonly int[] VanillaBaseDamageTable =
		{
			19, 21, 24, 27, 36, 58, 62, 68, 70, 72, 112, 116, 138, 142
		};

		public static readonly int[] VanillaBonusCritTable =
		{
			0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 4, 5, 6, 7
		};

		public static readonly int[] CalamityBaseDamageTable =
		{
			16, 20, 26, 26, 26, 27, 65, 73, 74, 79, 100, 122, 124, 128, 150, 434, 785, 790, 895, 1010, 1135, 1290
		};

		public static readonly int[] CalamityBonusCritTable =
		{
			0, 0, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6, 6, 6, 7, 7, 7
		};

		public static readonly NaughtBalanceProfile Vanilla = new()
		{
			BaseSwordDamage = 19,

			// Basekit Combat & Ability Scaling
			ComboBaseReachPx = ImmutableArray.Create(102f, 109f, 113f, 129f),
			DashCooldownTicks = 1080,
			DashMaxCharges = 3,
			DashRecastCooldownTicks = 15,
			DashRecastWindowTicks = 315,
			CloneExpiryDelayTicks = 120,
			DashSlashDamageMults = ImmutableArray.Create(0.75f, 1.00f, 1.35f),
			DashLingerIFrames = 2,
			DashMinDistPx = 96f,
			DashMaxDistPx = 208f,
			BasekitMaxClones = 3,
			DomainHoldDurationTicks = 540,
			DomainCooldownTicks = 1080,
			DomainEchoRatio = 0.12f,
			PartialDomainRadiusPx = 540f,
			UltimateRecastCooldownTicks = 0,
			AbilityAttackSpeedFactor = 0.80f,
			MultiplayerLiveUltMult = 2.20f,
			MultiplayerBladeUltWeight = 0.40f,
			BladeE6UltScale = 0.35f,
			SelfDebuffCooldownTicks = 540,
			AlliedDebuffCooldownTicks = 1080,
			CycleSlashDamageMult = 0.75f,
			E5CycleSlashDamageMult = 0.85f,
			OctoboltRiftSplashRatio = 0.50f,
			OctoboltRiftRadiiPx = ImmutableArray.Create(135f, 175f, 225f),
			RainbladeBaseMult = 1.65f,
			RainbladeKnotMult = 0.50f,
			ResurgeBaseMult = 5.20f,
			ResurgeKnotMult = 0.42f,

			// Soul Charms
			RedOniOpenerFloor = 3,
			RedOniMilestoneDream = 1,
			NamelessDecoyBonusSlashCap = 3,
			FleetingStepDashCdMult = 0.85f,
			FleetingStepSlowTicks = 180,
			FleetingStepCooldownTicks = 1800,
			MirageWeftDashCdMult = 0.80f,
			MirageWeftDamageMult = 0.28f,
			MirageWeftHitCooldownTicks = 54,
			RainleafLethalHpRatio = 0f,
			RainleafInvulnTicks = 105,
			RainleafSpeedMult = 1.30f,
			RainleafDreamGrant = 1,
			RainleafCooldownTicks = 7200,
			StillWaterCritChance = 4f,
			StillWaterCritDamage = 0.06f,

			// Tide Charms
			AbyssGripPerDebuff = 0.03f,
			AbyssGripMaxDebuffs = 3,
			BloodLotusBaseMult = 0.85f,
			BloodLotusKnotMult = 0.10f,
			BloodLotusMaxRadiusPx = 184f,
			BloodLotusGlobalHitCooldownTicks = 24,
			SiphonHealPerKnot = 0.015f,
			WitheredRiverBossDurationMult = 1.50f,
			WitheredRiverDrPeel = 0.06f,
			WitheredRiverVanillaDamageMult = 1.06f,
			MarionetteSharePerClone = 0.10f,
			MarionetteShareCap = 0.35f,
			MarionetteUltShareScale = 0.50f,
			CrucibleDotAmps = ImmutableArray.Create(1.75f, 2.00f, 2.25f),
			CruciblePopRatio = 0.50f,
			CrucibleWeaponCapMult = 6.0f,
			CrucibleBossHpCapRatio = 0.05f,
			CrucibleFloorPerDebuff = 0.40f,

			// Ruin Charms
			ThunderCoreBoltMult = 0.26f,
			ThunderCoreBuffDamage = 0.06f,
			ThunderCoreBuffTicks = 600,
			BladesongNeedleMult = 0.36f,
			BladesongMaxHitsPerNpc = 2,
			BladesongHitCooldownUpdates = 42,
			BladesongFlightUpdates = 180,
			VoidHorizonDamageMult = 0.36f,
			VoidHorizonRadiusPx = 120f,
			VoidHorizonFallbackDriftSpeed = 0f,
			KarmaSeverUltDefPen = 0.30f,
			KarmaSeverBossDrPeel = 0.08f,
			KarmaSeverVanillaBossMult = 1.08f,
			KarmaSeverResurgeBonusMult = 1.10f,
			KarmaSeverE6Scale = 0.20f,
			EmancipatorMaxDreamRefund = 2,
			EmancipatorCritBonus = 6f,
			SyncMirrorRainbladeMult = 0.38f,
			SyncCrossSlashMult = 1.05f,
			SyncSoftCapClones = 4.5f,

			// Eidolons
			E1CritBonus = 4f,
			E2PassiveDreamIntervalTicks = 1200,
			E3RainbladeBaseMult = 1.75f,
			E3RainbladeKnotMult = 0.55f,
			E5ResurgeBaseMult = 5.50f,
			E5ResurgeKnotMult = 0.46f,
			ExWaveDamageMult = 0.40f
		};

		public static readonly NaughtBalanceProfile Calamity = new()
		{
			BaseSwordDamage = 16,

			// Basekit Combat & Ability Scaling
			ComboBaseReachPx = ImmutableArray.Create(113f, 120f, 124f, 142f),
			DashCooldownTicks = 1080,
			DashMaxCharges = 3,
			DashRecastCooldownTicks = 15,
			DashRecastWindowTicks = 315,
			CloneExpiryDelayTicks = 120,
			DashSlashDamageMults = ImmutableArray.Create(0.75f, 1.00f, 1.35f),
			DashLingerIFrames = 5,
			DashMinDistPx = 120f,
			DashMaxDistPx = 256f,
			BasekitMaxClones = 3,
			DomainHoldDurationTicks = 540,
			DomainCooldownTicks = 1080,
			DomainEchoRatio = 0.12f,
			PartialDomainRadiusPx = 540f,
			UltimateRecastCooldownTicks = 0,
			AbilityAttackSpeedFactor = 0.80f,
			MultiplayerLiveUltMult = 2.20f,
			MultiplayerBladeUltWeight = 0.40f,
			BladeE6UltScale = 0.35f,
			SelfDebuffCooldownTicks = 540,
			AlliedDebuffCooldownTicks = 1080,
			CycleSlashDamageMult = 0.75f,
			E5CycleSlashDamageMult = 0.85f,
			OctoboltRiftSplashRatio = 0.50f,
			OctoboltRiftRadiiPx = ImmutableArray.Create(150f, 195f, 250f),
			RainbladeBaseMult = 1.65f,
			RainbladeKnotMult = 0.50f,
			ResurgeBaseMult = 5.20f,
			ResurgeKnotMult = 0.42f,

			// Soul Charms
			RedOniOpenerFloor = 4,
			RedOniMilestoneDream = 1,
			NamelessDecoyBonusSlashCap = 3,
			FleetingStepDashCdMult = 0.80f,
			FleetingStepSlowTicks = 180,
			FleetingStepCooldownTicks = 2100,
			MirageWeftDashCdMult = 0.75f,
			MirageWeftDamageMult = 0.30f,
			MirageWeftHitCooldownTicks = 51,
			RainleafLethalHpRatio = 0.10f,
			RainleafInvulnTicks = 120,
			RainleafSpeedMult = 1.35f,
			RainleafDreamGrant = 2,
			RainleafCooldownTicks = 6300,
			StillWaterCritChance = 4f,
			StillWaterCritDamage = 0.08f,

			// Tide Charms
			AbyssGripPerDebuff = 0.03f,
			AbyssGripMaxDebuffs = 3,
			BloodLotusBaseMult = 1.00f,
			BloodLotusKnotMult = 0.12f,
			BloodLotusMaxRadiusPx = 208f,
			BloodLotusGlobalHitCooldownTicks = 24,
			SiphonHealPerKnot = 0.015f,
			WitheredRiverBossDurationMult = 1.40f,
			WitheredRiverDrPeel = 0.06f,
			WitheredRiverVanillaDamageMult = 1.06f,
			MarionetteSharePerClone = 0.10f,
			MarionetteShareCap = 0.40f,
			MarionetteUltShareScale = 0.50f,
			CrucibleDotAmps = ImmutableArray.Create(1.25f, 1.40f, 1.55f),
			CruciblePopRatio = 0.40f,
			CrucibleWeaponCapMult = 7.0f,
			CrucibleBossHpCapRatio = 0.04f,
			CrucibleFloorPerDebuff = 0.45f,

			// Ruin Charms
			ThunderCoreBoltMult = 0.26f,
			ThunderCoreBuffDamage = 0.06f,
			ThunderCoreBuffTicks = 720,
			BladesongNeedleMult = 0.36f,
			BladesongMaxHitsPerNpc = 2,
			BladesongHitCooldownUpdates = 42,
			BladesongFlightUpdates = 180,
			VoidHorizonDamageMult = 0.36f,
			VoidHorizonRadiusPx = 136f,
			VoidHorizonFallbackDriftSpeed = 0.80f,
			KarmaSeverUltDefPen = 0.35f,
			KarmaSeverBossDrPeel = 0.07f,
			KarmaSeverVanillaBossMult = 1.07f,
			KarmaSeverResurgeBonusMult = 1.10f,
			KarmaSeverE6Scale = 0.20f,
			EmancipatorMaxDreamRefund = 2,
			EmancipatorCritBonus = 8f,
			SyncMirrorRainbladeMult = 0.38f,
			SyncCrossSlashMult = 1.05f,
			SyncSoftCapClones = 5.0f,

			// Eidolons
			E1CritBonus = 5f,
			E2PassiveDreamIntervalTicks = 1080,
			E3RainbladeBaseMult = 1.75f,
			E3RainbladeKnotMult = 0.55f,
			E5ResurgeBaseMult = 5.50f,
			E5ResurgeKnotMult = 0.46f,
			ExWaveDamageMult = 0.50f
		};

		public static NaughtBalanceProfile Active => WeepCompatibility.IsCalamityBalanceActive ? Calamity : Vanilla;
	}
}
