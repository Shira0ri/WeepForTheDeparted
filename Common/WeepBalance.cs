using System.Collections.Immutable;

namespace WeepForTheDeparted.Common
{
	/// <summary>
	/// Immutable balance profile holding all mode-dependent ratios for Naught,
	/// basekit combat, all 18 Nihility Charms, and Eidolons (E1-E6 + EX).
	/// </summary>
	public sealed class NaughtBalanceProfile
	{
		// Weapon Scaling
		public int BaseSwordDamage { get; init; }

		// Basekit Combat & Ability Scaling
		public ImmutableArray<float> ComboBaseReachPx { get; init; }
		public int DashCooldownTicks { get; init; }
		public int DashLingerIFrames { get; init; }
		public float DashMinDistPx { get; init; }
		public float DashMaxDistPx { get; init; }
		public int BasekitMaxClones { get; init; }
		public int UltimateRecastCooldownTicks { get; init; }
		public float AbilityAttackSpeedFactor { get; init; }
		public float MultiplayerLiveUltMult { get; init; }
		public float MultiplayerBladeUltWeight { get; init; }
		public float BladeE6UltScale { get; init; }
		public int SelfDebuffCooldownTicks { get; init; }
		public int AlliedDebuffCooldownTicks { get; init; }
		public float CycleSlashDamageMult { get; init; }
		public float E5CycleSlashDamageMult { get; init; }
		public float RainbladeBaseMult { get; init; }
		public float RainbladeKnotMult { get; init; }
		public float ResurgeBaseMult { get; init; }
		public float ResurgeKnotMult { get; init; }

		// Soul Charms (Slot 0)
		public int RedOniOpenerFloor { get; init; }
		public int RedOniMilestoneDream { get; init; }
		public int NamelessDecoyBonusSlashCap { get; init; }
		public float FleetingStepDashCdMult { get; init; }
		public int FleetingStepSlowTicks { get; init; }
		public int FleetingStepCooldownTicks { get; init; }
		public float MirageWeftDashCdMult { get; init; }
		public float MirageWeftDamageMult { get; init; }
		public int MirageWeftHitCooldownTicks { get; init; }
		public float RainleafLethalHpRatio { get; init; }
		public int RainleafInvulnTicks { get; init; }
		public float RainleafSpeedMult { get; init; }
		public int RainleafDreamGrant { get; init; }
		public int RainleafCooldownTicks { get; init; }
		public float StillWaterCritChance { get; init; }
		public float StillWaterCritDamage { get; init; }

		// Tide Charms (Slot 1)
		public float AbyssGripPerDebuff { get; init; }
		public int AbyssGripMaxDebuffs { get; init; }
		public float BloodLotusBaseMult { get; init; }
		public float BloodLotusKnotMult { get; init; }
		public float BloodLotusMaxRadiusPx { get; init; }
		public int BloodLotusGlobalHitCooldownTicks { get; init; }
		public float SiphonHealPerKnot { get; init; }
		public float WitheredRiverBossDurationMult { get; init; }
		public float WitheredRiverDrPeel { get; init; }
		public float WitheredRiverVanillaDamageMult { get; init; }
		public float MarionetteSharePerClone { get; init; }
		public float MarionetteShareCap { get; init; }
		public float MarionetteUltShareScale { get; init; }
		public ImmutableArray<float> CrucibleDotAmps { get; init; }
		public float CruciblePopRatio { get; init; }
		public float CrucibleWeaponCapMult { get; init; }
		public float CrucibleBossHpCapRatio { get; init; }
		public float CrucibleFloorPerDebuff { get; init; }

		// Ruin Charms (Slot 2)
		public float ThunderCoreBoltMult { get; init; }
		public float ThunderCoreBuffDamage { get; init; }
		public int ThunderCoreBuffTicks { get; init; }
		public float BladesongNeedleMult { get; init; }
		public int BladesongMaxHitsPerNpc { get; init; }
		public int BladesongHitCooldownUpdates { get; init; }
		public int BladesongFlightUpdates { get; init; }
		public float VoidHorizonDamageMult { get; init; }
		public float VoidHorizonRadiusPx { get; init; }
		public float VoidHorizonFallbackDriftSpeed { get; init; }
		public float KarmaSeverUltDefPen { get; init; }
		public float KarmaSeverBossDrPeel { get; init; }
		public float KarmaSeverVanillaBossMult { get; init; }
		public float KarmaSeverResurgeBonusMult { get; init; }
		public float KarmaSeverE6Scale { get; init; }
		public int EmancipatorMaxDreamRefund { get; init; }
		public float EmancipatorCritBonus { get; init; }
		public float SyncMirrorRainbladeMult { get; init; }
		public float SyncCrossSlashMult { get; init; }
		public float SyncSoftCapClones { get; init; }

		// Eidolons (E1-E6 + EX)
		public float E1CritBonus { get; init; }
		public int E2PassiveDreamIntervalTicks { get; init; }
		public float E3RainbladeBaseMult { get; init; }
		public float E3RainbladeKnotMult { get; init; }
		public float E5ResurgeBaseMult { get; init; }
		public float E5ResurgeKnotMult { get; init; }
		public float ExWaveDamageMult { get; init; }

		public static NaughtBalanceProfile Vanilla => WeepBalance.Vanilla;
		public static NaughtBalanceProfile Calamity => WeepBalance.Calamity;
		public static NaughtBalanceProfile Active => WeepBalance.Active;
	}

	/// <summary>
	/// Single source of truth for Vanilla and Calamity balance profiles and ChrysosLib stage tables.
	/// </summary>
	public static class WeepBalance
	{
		// Stage-indexed base damage tables matching ChrysosVanillaStage (0..13) & ChrysosCalamityStage (0..21)
		public static readonly int[] VanillaBaseDamageTable =
		{
			15, 16, 17, 18, 25, 42, 46, 50, 53, 56, 83, 98, 113, 178
		};

		public static readonly int[] VanillaBonusCritTable =
		{
			0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 4, 5, 6, 7
		};

		public static readonly int[] CalamityBaseDamageTable =
		{
			13, 14, 15, 16, 17, 18, 37, 46, 49, 53, 71, 83, 86, 93, 126, 165, 466, 506, 530, 556, 563, 570
		};

		public static readonly int[] CalamityBonusCritTable =
		{
			0, 0, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6, 6, 6, 7, 7, 7
		};

		public static readonly NaughtBalanceProfile Vanilla = new()
		{
			BaseSwordDamage = 15,

			// Basekit Combat & Ability Scaling
			ComboBaseReachPx = ImmutableArray.Create(102f, 109f, 113f, 129f),
			DashCooldownTicks = 120,
			DashLingerIFrames = 2,
			DashMinDistPx = 96f,
			DashMaxDistPx = 208f,
			BasekitMaxClones = 6,
			UltimateRecastCooldownTicks = 0,
			AbilityAttackSpeedFactor = 0.80f,
			MultiplayerLiveUltMult = 2.20f,
			MultiplayerBladeUltWeight = 0.40f,
			BladeE6UltScale = 0.35f,
			SelfDebuffCooldownTicks = 540,
			AlliedDebuffCooldownTicks = 1080,
			CycleSlashDamageMult = 0.75f,
			E5CycleSlashDamageMult = 0.80f,
			RainbladeBaseMult = 2.40f,
			RainbladeKnotMult = 0.80f,
			ResurgeBaseMult = 7.80f,
			ResurgeKnotMult = 0.62f,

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
			ThunderCoreBoltMult = 0.28f,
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
			E3RainbladeBaseMult = 2.50f,
			E3RainbladeKnotMult = 0.84f,
			E5ResurgeBaseMult = 8.10f,
			E5ResurgeKnotMult = 0.66f,
			ExWaveDamageMult = 0.40f
		};

		public static readonly NaughtBalanceProfile Calamity = new()
		{
			BaseSwordDamage = 13,

			// Basekit Combat & Ability Scaling
			ComboBaseReachPx = ImmutableArray.Create(113f, 120f, 124f, 142f),
			DashCooldownTicks = 90,
			DashLingerIFrames = 5,
			DashMinDistPx = 120f,
			DashMaxDistPx = 256f,
			BasekitMaxClones = 6,
			UltimateRecastCooldownTicks = 0,
			AbilityAttackSpeedFactor = 0.80f,
			MultiplayerLiveUltMult = 2.20f,
			MultiplayerBladeUltWeight = 0.40f,
			BladeE6UltScale = 0.35f,
			SelfDebuffCooldownTicks = 540,
			AlliedDebuffCooldownTicks = 1080,
			CycleSlashDamageMult = 0.75f,
			E5CycleSlashDamageMult = 0.80f,
			RainbladeBaseMult = 2.30f,
			RainbladeKnotMult = 0.78f,
			ResurgeBaseMult = 7.50f,
			ResurgeKnotMult = 0.60f,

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
			ThunderCoreBoltMult = 0.28f,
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
			E3RainbladeBaseMult = 2.40f,
			E3RainbladeKnotMult = 0.82f,
			E5ResurgeBaseMult = 7.80f,
			E5ResurgeKnotMult = 0.64f,
			ExWaveDamageMult = 0.50f
		};

		public static NaughtBalanceProfile Active => WeepCompatibility.IsCalamityBalanceActive ? Calamity : Vanilla;
	}
}
