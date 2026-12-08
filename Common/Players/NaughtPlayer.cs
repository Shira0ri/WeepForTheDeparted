using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		public int DashCooldown = 0;
		public int DashCharges = 3;
		public int DashRecastCooldown = 0;
		public int DashRecastWindow = 0;
		public int DomainCooldown = 0;
		public int DomainHoldTimer = 0;

		// Slashed Dream Resource (0 to 9, max 9)
		public int SlashedDream = 0;
		public const int MaxSlashedDream = 9;

		// Basekit Overflow Dream points (up to 3 base, 5 with E5, refunded after Ultimate concludes)
		public int OverflowDream = 0;
		public const int BaseMaxOverflowDream = 3;
		public const int E5MaxOverflowDream = 5;
		public int CurrentMaxOverflowDream => HasEidolon5 ? E5MaxOverflowDream : BaseMaxOverflowDream;

		// Nihility Ledger: 3 Charm Sockets (0: Soul, 1: Tide, 2: Ruin)
		public string[] EquippedCharms = new string[3] { "RedOni", "AbyssGrip", "ThunderCore" };

		// Nihility Ledger: 7 Eidolons (E1..E6 + EX), always active when unlocked via ChrysosLib progression
		public const int EidolonCount = 7;

		public bool IsEidolonUnlocked(int index) =>
			index >= 0 && index < EidolonCount && NihilityProgression.IsEidolonUnlocked(index);

		public bool IsEidolonActive(int index) => IsEidolonUnlocked(index);

		public bool HasEidolon1 => IsEidolonActive(0);
		public bool HasEidolon2 => IsEidolonActive(1);
		public bool HasEidolon3 => IsEidolonActive(2);
		public bool HasEidolon4 => IsEidolonActive(3);
		public bool HasEidolon5 => IsEidolonActive(4);
		public bool HasEidolon6 => IsEidolonActive(5);
		public bool HasEidolonEx => IsEidolonActive(6);

		public float GetOdachiReachMultiplier()
		{
			float mult = 1f;
			if (HasEidolon3) mult += 0.15f;
			if (HasEidolonEx) mult += 0.15f;
			return mult;
		}

		// Charm helper accessors (world-gated non-destructively via NihilityProgression)
		public bool IsCharmSlotActive(int slot, string key) =>
			EquippedCharms != null && slot >= 0 && slot < EquippedCharms.Length
			&& EquippedCharms[slot] == key && NihilityProgression.IsCharmUnlocked(key);

		public bool HasCharm(string key)
		{
			if (EquippedCharms == null || string.IsNullOrEmpty(key)) return false;
			for (int i = 0; i < EquippedCharms.Length; i++)
			{
				if (EquippedCharms[i] == key && NihilityProgression.IsCharmUnlocked(key)) return true;
			}
			return false;
		}

		public bool HasSoulCharm(string key) => IsCharmSlotActive(0, key);
		public bool HasTideCharm(string key) => IsCharmSlotActive(1, key);
		public bool HasRuinCharm(string key) => IsCharmSlotActive(2, key);

		// Slot 0 (Soul) Charms
		public bool HasRedOniTrace => HasSoulCharm("RedOni");
		public bool HasNamelessDecoy => HasSoulCharm("NamelessDecoy");
		public bool HasFleetingStep => HasSoulCharm("FleetingStep");
		public bool HasMirageWeft => HasSoulCharm("MirageWeft");
		public bool HasRainleafPhasing => HasSoulCharm("Rainleaf");
		public bool HasStillWater => HasSoulCharm("StillWater");

		// Slot 1 (Tide) Charms
		public bool HasAbyssGrip => HasTideCharm("AbyssGrip");
		public bool HasBloodLotus => HasTideCharm("BloodLotus");
		public bool HasShadowMarionette => HasTideCharm("ShadowMarionette");
		public bool HasWitheredRiver => HasTideCharm("WitheredRiver");
		public bool HasShadowCrucible => HasTideCharm("ShadowCrucible");
		public bool HasDepartedSiphon => HasTideCharm("DepartedSiphon");

		// Slot 2 (Ruin) Charms
		public bool HasThunderCore => HasRuinCharm("ThunderCore");
		public bool HasKarmaSever => HasRuinCharm("KarmaSever");
		public bool HasVoidHorizon => HasRuinCharm("VoidHorizon");
		public bool HasBladesongRain => HasRuinCharm("BladesongRain");
		public bool HasSynchronizedExecution => HasRuinCharm("SynchronizedExecution");
		public bool HasEmancipatorWill => HasRuinCharm("EmancipatorWill");

		// Charm Dynamic Buff Timers & States
		public int VoidPhasingTimer = 0;
		public int VoidPhasingCooldown = 0;
		public static int VoidPhasingDuration => WeepBalance.Active.RainleafInvulnTicks;
		public static int VoidPhasingCooldownDuration => WeepBalance.Active.RainleafCooldownTicks;
		private int prevStatLife = -1;
		public const int StillWaterFocusDuration = 900; // 15.0 seconds
		public int StillWaterFocusTimer = 0;
		public bool IsStillWaterActive => HasStillWater && IsNaughtActive && StillWaterFocusTimer >= StillWaterFocusDuration;
		public int ThunderCoreBuffTimer = 0;
		public bool IsThunderCoreActive => ThunderCoreBuffTimer > 0;
		public const int ThunderBoltTotalCount = 9;
		public const int ThunderBoltIntervalTicks = 18; // 0.3s
		private int pendingThunderBolts = 0;
		private int thunderBoltCooldown = 0;
		private int thunderPrimaryTargetWhoAmI = -1;
		private Vector2 thunderFallbackOrigin = Vector2.Zero;
		private int thunderBarrageId;
		internal int LastRewardedThunderBarrage { get; set; }
		public int EmancipatorCritBuffTimer = 0;
		public bool IsEmancipatorCritActive => EmancipatorCritBuffTimer > 0;
		public int SiphonMoveSpeedTimer = 0;
		public bool IsSiphonMoveSpeedActive => SiphonMoveSpeedTimer > 0;
		public int FleetingStepDreamCooldown = 0;
		public int FleetingStepSlowTimer = 0;
		public bool IsFleetingStepSlowActive => HasFleetingStep && FleetingStepSlowTimer > 0;

		public int UltimateRecastCooldown { get; set; } = 0;

		// Mark of the Red Oni per-encounter boss opener guard
		private bool redOniBossEncounterTriggered = false;
		private int noBossAliveTicks = 0;
		public const int RedOniEncounterResetTicks = 300; // 5.0s with no alive boss

		private uint nextCloneSequence = 0;
		public uint AllocateCloneSequence() => ++nextCloneSequence;

		public delegate void HitModifierCallback(ref NPC.HitModifiers modifiers);

		public bool IsNaughtHeld => Player.HeldItem?.type == ModContent.ItemType<Naught>();
		public bool IsNaughtActive => IsNaughtHeld || ChrysosAuthoritySystem.IsPlayerInStowWindow(Player.whoAmI, NihilityProgression.AcheronHeirKey);
		public bool IsNaughtEquipped => IsNaughtActive;
		private int ultLockedSlot = -1;
		private int bladeUltimateCastId;

		public int CountActiveClones()
		{
			int count = 0;
			int cloneType = ModContent.ProjectileType<NaughtClone>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == cloneType && CasterProjectile.Slot(p) == Player.whoAmI)
					count++;
			}
			return count;
		}

		public int ActiveCloneCount => CountActiveClones();

		private Item lastKnownNaughtItem;
		private Item fallbackNaughtItem;
		private bool suppressNaughtHitModifiers = false;
		private bool activeStrikeIsUltimate = false;
		private bool isInsideStrikeNPC = false;
		private bool isPropagatingMarionette = false;
		public bool IsPropagatingMarionette => isPropagatingMarionette;

		// E2 (Mute Thunder): passive +1 Slashed Dream while wielding Naught in combat
		public const int E2CombatTimeoutTicks = 360;   // 6.0s
		public static int E2SlashedDreamInterval => WeepBalance.Active.E2PassiveDreamIntervalTicks;
		private int e2CombatActivityTimer = 0;
		private int e2PassiveDreamTimer = 0;

		public const int MarionetteCycleIntervalTicks = 900; // 15 seconds while ShadowMarionette is active
		private int marionetteCycleTimer = 0;

		private readonly Dictionary<int, ulong> selfDebuffCooldowns = new();
		private readonly Dictionary<int, ulong> alliedDebuffCooldowns = new();
		public static int SelfDebuffCooldownTicks => WeepBalance.Active.SelfDebuffCooldownTicks;
		public static int AlliedDebuffCooldownTicks => WeepBalance.Active.AlliedDebuffCooldownTicks;
		public const int BalefireBindCooldownTicks = 540;
		internal uint DebuffSession { get; private set; }
		internal ulong MirageWeftDebuffReadyAt { get; set; }
		public const int AbyssGripDebuffDuration = 360;
		public const int WitheredRiverDebuffDuration = 360;

		public const int BaseCycleSlashCount = 4;
		public const int CycleSlashIntervalTicks = 4;

		public int LastCloneCycleFrame = -1;

		private int pendingCycleSlashes = 0;
		private int totalCycleSlashes = 0;
		private int issuedCycleSlashes = 0;
		private int cycleSlashCooldown = 0;
		private int cycleSlashTargetWhoAmI = -1;
		private float lastCycleSlashAngle = -999f;
		private int cycleSlashFlip = 1;

		public override void SaveData(TagCompound tag)
		{
			if (preferredLoadout is { } preferences)
			{
				tag["EquippedCharms"] = new List<string> { CharmOrder[0][preferences.Soul], CharmOrder[1][preferences.Tide], CharmOrder[2][preferences.Ruin] };
				return;
			}

			if (EquippedCharms != null)
			{
				tag["EquippedCharms"] = new List<string>(EquippedCharms);
			}
		}

		public override void LoadData(TagCompound tag)
		{
			if (tag.ContainsKey("EquippedCharms"))
			{
				var list = tag.Get<List<string>>("EquippedCharms");
				for (int i = 0; i < 3 && i < list.Count; i++)
				{
					EquippedCharms[i] = list[i];
				}
			}
			// Legacy "EnabledEidolons" and "UnlockedEidolons" tags are intentionally ignored:
			// Eidolons are now always active when unlocked via ChrysosLib world progression.
		}

		public override void PostUpdateRunSpeeds()
		{
			if (VoidPhasingTimer > 0)
			{
				float rainleafMult = WeepBalance.Active.RainleafSpeedMult;
				Player.runAcceleration *= rainleafMult;
				Player.maxRunSpeed *= rainleafMult;
			}
			else if (IsSiphonMoveSpeedActive)
			{
				Player.runAcceleration *= 1.15f;
				Player.maxRunSpeed *= 1.15f;
			}
		}
	}
}
