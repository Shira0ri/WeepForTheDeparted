using System;
using System.IO;
using InnoVault;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer
	{
		private static readonly string[][] CharmOrder =
		[
			["", "RedOni", "NamelessDecoy", "FleetingStep", "MirageWeft", "Rainleaf", "StillWater"],
			["", "AbyssGrip", "BloodLotus", "ShadowMarionette", "WitheredRiver", "ShadowCrucible", "DepartedSiphon"],
			["", "ThunderCore", "KarmaSever", "VoidHorizon", "BladesongRain", "SynchronizedExecution", "EmancipatorWill"],
		];

		private readonly record struct Loadout(byte Soul, byte Tide, byte Ruin, byte Eidolons)
		{
			internal bool Valid => Soul <= 6 && Tide <= 6 && Ruin <= 6 && Eidolons <= 127;
			internal void Write(BinaryWriter w) { w.Write(Soul); w.Write(Tide); w.Write(Ruin); w.Write(Eidolons); }
			internal static Loadout Read(BinaryReader r) => new(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
		}

		private static uint nextSession;
		internal uint NetworkSession { get; private set; }
		private uint stateRevision;
		private uint inputSequence, loadoutSequence, acceptedInput, acceptedLoadout, vitalsRevision;
		private uint lastInputTick, lastLoadoutTick, lastSentTick, lastStateTick, lastLoadoutSend, loadoutAcknowledgement;
		private byte edgesThisTick;
		private byte remoteButtons, localHeld;
		private Vector2 acceptedAim;
		private Loadout? preferredLoadout;
		private Loadout copiedPreference;
		private byte[] lastState;
		private ushort[] lastTimers;
		private bool replicaUltimate;
		private (uint Sequence, uint Tick, Vector2 Start, Vector2 End, Vector2 Direction)? dashPreview;

		internal static void ResetNetworkSessions()
		{
			nextSession = 0;
			foreach (Player player in Main.player)
				if (player != null && player.TryGetModPlayer<NaughtPlayer>(out var naught))
					naught.ResetNetworkState();
		}
		internal void EnsureSession()
		{
			if (NetworkSession == 0 && WeepNet.Authority)
				NetworkSession = ++nextSession;
		}

		internal bool MatchesSession(uint session) => session != 0 && NetworkSession == session;
		internal void WritePlayerRef(BinaryWriter writer)
		{
			writer.Write((byte)Player.whoAmI);
			writer.Write(NetworkSession);
		}

		private void ResetNetworkState()
		{
			NetworkSession = stateRevision = inputSequence = loadoutSequence = acceptedInput = acceptedLoadout = vitalsRevision = 0;
			lastInputTick = lastLoadoutTick = lastSentTick = lastStateTick = lastLoadoutSend = loadoutAcknowledgement = 0;
			edgesThisTick = 0;
			remoteButtons = localHeld = 0;
			lastState = null;
			lastTimers = null;
			replicaUltimate = false;
			dashPreview = null;
		}

		private Loadout CaptureLoadout()
		{
			byte mask = 0;
			for (int i = 0; i < EidolonCount; i++)
				if (EnabledEidolons[i])
					mask |= (byte)(1 << i);

			return new((byte)Math.Max(0, Array.IndexOf(CharmOrder[0], EquippedCharms[0])),
				(byte)Math.Max(0, Array.IndexOf(CharmOrder[1], EquippedCharms[1])),
				(byte)Math.Max(0, Array.IndexOf(CharmOrder[2], EquippedCharms[2])), mask);
		}

		private void ApplyLoadout(Loadout loadout)
		{
			EquippedCharms[0] = CharmOrder[0][loadout.Soul];
			EquippedCharms[1] = CharmOrder[1][loadout.Tide];
			EquippedCharms[2] = CharmOrder[2][loadout.Ruin];
			for (int i = 0; i < EidolonCount; i++)
				EnabledEidolons[i] = (loadout.Eidolons & (1 << i)) != 0;
		}

		internal void SetCharmPreference(int slot, string key)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
			{
				EquippedCharms[slot] = key;
				preferredLoadout = null;
				return;
			}

			Loadout value = preferredLoadout ?? CaptureLoadout();
			byte index = (byte)Math.Max(0, Array.IndexOf(CharmOrder[slot], key));
			preferredLoadout = slot switch
			{
				0 => value with { Soul = index },
				1 => value with { Tide = index },
				_ => value with { Ruin = index },
			};
			SendLoadout();
		}

		internal void SetEidolonPreference(int index, bool enabled)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
			{
				EnabledEidolons[index] = enabled;
				preferredLoadout = null;
				return;
			}

			Loadout value = preferredLoadout ?? CaptureLoadout();
			int bit = 1 << index;
			preferredLoadout = value with { Eidolons = (byte)(enabled ? value.Eidolons | bit : value.Eidolons & ~bit) };
			SendLoadout();
		}

		private void SendLoadout()
		{
			if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer)
				return;

			using ModPacket packet = WeepNet.Packet(WeepPacketType.LoadoutRequest);
			packet.Write(++loadoutSequence);
			lastLoadoutSend = WeepNet.Tick;
			(preferredLoadout ??= CaptureLoadout()).Write(packet);
			packet.Send();
		}

		internal void ReceiveLoadout(BinaryReader r)
		{
			uint sequence = r.ReadUInt32();
			Loadout value = Loadout.Read(r);
			if (!WeepNet.Complete(r) || !value.Valid || !WeepNet.Newer(sequence, acceptedLoadout))
				return;

			if (acceptedLoadout != 0 && lastLoadoutTick == WeepNet.Tick)
				return;

			lastLoadoutTick = WeepNet.Tick;
			acceptedLoadout = sequence;
			if (!IsInUltimate)
			{
				byte Unlocked(int slot, byte index) =>
					index == 0 || Systems.BossTrackerSystem.IsCharmUnlocked(CharmOrder[slot][index]) ? index : (byte)0;
				ApplyLoadout(new(Unlocked(0, value.Soul), Unlocked(1, value.Tide), Unlocked(2, value.Ruin), value.Eidolons));
				OverflowDream = Math.Min(OverflowDream, CurrentMaxOverflowDream);
			}

			PublishState(force: true);
		}

		public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient)
			{
				SendLoadout();
				return;
			}

			if (Main.netMode != NetmodeID.Server)
				return;

			PublishState(toWho, force: true);
			DomainNet.Send(Player.whoAmI, toWho);
			CasterProjectile.Find<SlashedDreamUltimate>(Player.whoAmI)?.Publish(toWho);

		}

		public override void CopyClientState(ModPlayer targetCopy) =>
			((NaughtPlayer)targetCopy).copiedPreference = preferredLoadout ?? CaptureLoadout();

		public override void SendClientChanges(ModPlayer clientPlayer)
		{
			if (loadoutSequence == 0 || (loadoutAcknowledgement != loadoutSequence && unchecked(WeepNet.Tick - lastLoadoutSend) >= 45)
				|| (preferredLoadout ?? CaptureLoadout()) != ((NaughtPlayer)clientPlayer).copiedPreference)
				SendLoadout();
		}

		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer)
				return;

			bool domain = WeepKeybinds.DomainKeybind?.JustPressed == true;
			bool ultimate = WeepKeybinds.UltimateKeybind?.JustPressed == true;
			if (WeepKeybinds.LedgerKeybind?.JustPressed == true)
				ToggleLedgerUI();

			if (Main.netMode == NetmodeID.SinglePlayer)
			{
				if (domain) ToggleDomain();
				if (ultimate && !IsInUltimate) TryActivateUltimate();
				return;
			}

			if (!IsNaughtEquipped && !IsInUltimate && localHeld == 0)
				return;

			byte held = (byte)((Main.mouseLeft && !Player.mouseInterface ? 1 : 0) | (WeepKeybinds.UltimateKeybind?.Current == true ? 2 : 0));
			byte edges = (byte)((domain ? 16 : 0) | (ultimate ? 32 : 0));
			if (Main.mouseRight && Main.mouseRightRelease && !Main.playerInventory && !Player.mouseInterface
				&& CasterProjectile.Find<NaughtHeldSwing>(Player.whoAmI) != null)
				edges |= 8;

			bool changed = localHeld != held;
			localHeld = held;
			if (changed || edges != 0 || unchecked(WeepNet.Tick - lastSentTick) >= 10)
				SendInput(edges);
		}

		internal void SendWeaponInput(bool dash) => SendInput(dash ? (byte)8 : (byte)4);

		private void SendInput(byte edges)
		{
			if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || Player.whoAmI != Main.myPlayer)
				return;

			using ModPacket packet = WeepNet.Packet(WeepPacketType.ActionInput);
			packet.Write(++inputSequence);
			packet.Write((byte)(localHeld | edges));
			Vector2 aim = Main.MouseWorld;
			packet.WriteVector(aim);
			packet.Send();
			lastSentTick = WeepNet.Tick;
			if ((edges & 8) != 0 && DashCooldown <= 0 && dashPreview == null && !IsInUltimate && !Player.noItems && !Player.CCed
				&& IsNaughtEquipped && CasterProjectile.Find<NaughtDash>(Player.whoAmI) == null)
			{
				var path = NaughtDash.FindPath(Player, aim);
				dashPreview = (inputSequence, WeepNet.Tick, Player.position, path.End, path.Direction);
			}
		}

		internal void ConfirmDashController() => dashPreview = null;

		private void PredictDash()
		{
			if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer || dashPreview is not { } preview)
				return;

			int age = (int)unchecked(WeepNet.Tick - preview.Tick);
			if (age > 20 || Player.dead || IsInUltimate)
			{
				dashPreview = null;
				return;
			}

			if (age <= NaughtDash.DashDuration)
			{
				float progress = Math.Clamp(age / (float)NaughtDash.DashDuration, 0f, 1f);
				Player.position = Vector2.Lerp(preview.Start, preview.End, VaultUtils.EaseInOutQuad(progress));
				Player.velocity = preview.Direction * 3f;
				Player.direction = preview.Direction.X < 0f ? -1 : 1;
			}
		}

		internal void ReceiveInput(BinaryReader r)
		{
			uint sequence = r.ReadUInt32();
			byte buttons = r.ReadByte();
			Vector2 aim = r.ReadFiniteVector();
			if (!WeepNet.Complete(r) || buttons > 63 || !WeepNet.Newer(sequence, acceptedInput)
				|| (acceptedInput != 0 && unchecked(sequence - acceptedInput) > 120)
				|| (lastInputTick == WeepNet.Tick && acceptedInput != 0 && (buttons & 60) == 0))
				return;

			if (lastInputTick != WeepNet.Tick)
				edgesThisTick = 0;
			byte edges = (byte)(buttons & 60 & ~edgesThisTick);
			edgesThisTick |= edges;
			buttons = (byte)((buttons & 3) | edges);
			acceptedInput = sequence;
			lastInputTick = WeepNet.Tick;
			remoteButtons = (byte)((remoteButtons & 32) | (buttons & 35));
			Vector2 delta = Vector2.Clamp(aim - Player.MountedCenter, new Vector2(-5600f), new Vector2(5600f));
			acceptedAim = Player.MountedCenter + delta;
			if (Player.dead || Player.ghost || Player.CCed || !IsNaughtEquipped)
			{
				if ((edges & 8) != 0) PublishState(Player.whoAmI, force: true);
				return;
			}

			if ((buttons & 16) != 0) ToggleDomain();
			if ((buttons & 32) != 0 && !IsInUltimate)
			{
				remoteButtons &= 3;
				TryActivateUltimate();
			}

			if (IsInUltimate || Player.noItems || CasterProjectile.Find<NaughtDash>(Player.whoAmI) != null)
			{
				if ((edges & 8) != 0) PublishState(Player.whoAmI, force: true);
				return;
			}

			NaughtHeldSwing swing = CasterProjectile.Find<NaughtHeldSwing>(Player.whoAmI);
			Vector2 direction = (acceptedAim - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
			if ((buttons & 8) != 0 && DashCooldown <= 0)
			{
				swing?.Projectile.Kill();
				int spawn = CasterProjectile.Spawn(Player.GetSource_ItemUse(Player.HeldItem), Player.MountedCenter, direction,
					ModContent.ProjectileType<NaughtDash>(), 0, 0f, Player.whoAmI);
				if (spawn < Main.maxProjectiles) DashCooldown = 1;
				else PublishState(Player.whoAmI, force: true);
			}
			else if ((buttons & 4) != 0 && swing == null)
			{
				CasterProjectile.Spawn(Player.GetSource_ItemUse(Player.HeldItem), Player.MountedCenter, direction,
					ModContent.ProjectileType<NaughtHeldSwing>(), GetNaughtDamage(), Player.HeldItem.knockBack, Player.whoAmI);
			}
		}

		private bool HasFreshInput => unchecked(WeepNet.Tick - lastInputTick) <= 30 && acceptedInput != 0;
		internal bool SwingHeld => Main.netMode == NetmodeID.SinglePlayer ? Player.channel : HasFreshInput && (remoteButtons & 1) != 0;
		internal bool UltimateHeld => Main.netMode == NetmodeID.SinglePlayer ? WeepKeybinds.UltimateKeybind?.Current == true : HasFreshInput && (remoteButtons & 2) != 0;
		internal bool ConsumeUltimatePress()
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				return WeepKeybinds.UltimateKeybind?.JustPressed == true;

			bool pressed = HasFreshInput && (remoteButtons & 32) != 0;
			remoteButtons &= 3;
			return pressed;
		}

		internal Vector2 AimWorld => Main.netMode == NetmodeID.SinglePlayer && !Main.dedServ ? Main.MouseWorld
			: HasFreshInput ? acceptedAim : Player.MountedCenter + Vector2.UnitX * Player.direction * 160f;

		private ushort[] CaptureTimers() =>
		[
			Timer(DashCooldown), Timer(UltimateRecastCooldown), Timer(FleetingStepDreamCooldown),
			Timer(VoidPhasingTimer), Timer(VoidPhasingCooldown), Timer(StillWaterFocusTimer), Timer(ThunderCoreBuffTimer),
			Timer(EmancipatorCritBuffTimer), Timer(SiphonMoveSpeedTimer), Timer(e2CombatActivityTimer), Timer(e2PassiveDreamTimer),
		];

		private static ushort Timer(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

		internal void PublishState(int toWho = -1, bool force = false)
		{
			EnsureSession();
			uint tick = WeepNet.Tick;
			Loadout loadout = CaptureLoadout();
			byte[] state = [(byte)((Player.active ? 1 : 0) | (IsInUltimate ? 2 : 0) | (DomainNet.IsActive(Player.whoAmI) ? 4 : 0)),
				loadout.Soul, loadout.Tide, loadout.Ruin, loadout.Eidolons, (byte)SlashedDream, (byte)OverflowDream];
			ushort[] timers = CaptureTimers();
			bool dirty = lastState == null || !state.AsSpan().SequenceEqual(lastState);
			bool ticking = false;
			for (int i = 0; i < timers.Length; i++)
			{
				ticking |= timers[i] != 0;
				dirty |= lastTimers == null || (timers[i] == 0) != (lastTimers[i] == 0)
					|| (i == 5 || i == 10 ? timers[i] < lastTimers[i] : timers[i] > lastTimers[i] + 1);
			}

			if (toWho < 0)
				lastTimers = timers;
			if (!force && !dirty && (!ticking || unchecked(tick - lastStateTick) < 60))
				return;

			using ModPacket packet = WeepNet.Packet(WeepPacketType.PlayerState);
			WritePlayerRef(packet);
			packet.Write(++stateRevision);
			packet.Write(tick);
			packet.Write(acceptedLoadout);
			packet.Write(acceptedInput);
			packet.Write(state);
			foreach (ushort timer in timers) packet.Write(timer);
			packet.Send(toWho);
			if (toWho < 0)
			{
				lastState = state;
				lastStateTick = tick;
			}
		}

		internal static void ReceivePlayerState(BinaryReader r)
		{
			NaughtPlayer naught = WeepNet.ReadPlayer(r, out uint session);
			uint revision = r.ReadUInt32();
			_ = r.ReadUInt32();
			uint loadoutAck = r.ReadUInt32();
			uint inputAck = r.ReadUInt32();
			byte flags = r.ReadByte();
			Loadout loadout = Loadout.Read(r);
			byte dream = r.ReadByte(), overflow = r.ReadByte();
			Span<ushort> timers = stackalloc ushort[11];
			for (int i = 0; i < timers.Length; i++) timers[i] = r.ReadUInt16();

			if (!WeepNet.Complete(r) || naught == null || flags > 7 || !loadout.Valid || dream > 9 || overflow > 5
				|| (naught.NetworkSession == session ? !WeepNet.Newer(revision, naught.stateRevision)
					: naught.NetworkSession != 0 && !WeepNet.Newer(session, naught.NetworkSession)))
				return;

			bool justFilled = naught.MatchesSession(session) && naught.SlashedDream < MaxSlashedDream && dream == MaxSlashedDream;
			naught.NetworkSession = session;
			naught.stateRevision = revision;
			if (naught.Player.whoAmI == Main.myPlayer)
				naught.loadoutAcknowledgement = loadoutAck;
			naught.replicaUltimate = (flags & 2) != 0;
			naught.ApplyLoadout(loadout);
			naught.SlashedDream = dream;
			naught.OverflowDream = overflow;
			naught.DashCooldown = timers[0];
			if (naught.dashPreview is { } preview && timers[0] == 0
				&& (inputAck == preview.Sequence || WeepNet.Newer(inputAck, preview.Sequence)))
			{
				naught.Player.position = preview.Start;
				naught.Player.velocity = Vector2.Zero;
				naught.dashPreview = null;
			}
			naught.UltimateRecastCooldown = timers[1];
			naught.FleetingStepDreamCooldown = timers[2];
			naught.VoidPhasingTimer = timers[3];
			naught.VoidPhasingCooldown = timers[4];
			naught.StillWaterFocusTimer = timers[5];
			naught.ThunderCoreBuffTimer = timers[6];
			naught.EmancipatorCritBuffTimer = timers[7];
			naught.SiphonMoveSpeedTimer = timers[8];
			naught.e2CombatActivityTimer = timers[9];
			naught.e2PassiveDreamTimer = timers[10];
			if (!Main.dedServ && justFilled && naught.Player.whoAmI == Main.myPlayer)
				Terraria.Audio.SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.85f, Pitch = 0.15f }, naught.Player.Center);
		}

		private void TickReplicaTimers()
		{
			if (DashCooldown > 0) DashCooldown--;
			if (UltimateRecastCooldown > 0) UltimateRecastCooldown--;
			if (FleetingStepDreamCooldown > 0) FleetingStepDreamCooldown--;
			if (VoidPhasingTimer > 0) VoidPhasingTimer--;
			if (VoidPhasingCooldown > 0) VoidPhasingCooldown--;
			if (ThunderCoreBuffTimer > 0) ThunderCoreBuffTimer--;
			if (EmancipatorCritBuffTimer > 0 && !IsInUltimate) EmancipatorCritBuffTimer--;
			if (SiphonMoveSpeedTimer > 0) SiphonMoveSpeedTimer--;
			if (e2CombatActivityTimer > 0) e2CombatActivityTimer--;
			StillWaterFocusTimer = HasStillWater && IsNaughtEquipped ? Math.Min(StillWaterFocusTimer + 1, StillWaterFocusDuration) : 0;
		}

		internal void SendVitals(byte cause, int healAmount)
		{
			if (Main.netMode != NetmodeID.Server)
				return;

			EnsureSession();
			using ModPacket packet = WeepNet.Packet(WeepPacketType.PlayerVitals);
			WritePlayerRef(packet);
			packet.Write(++vitalsRevision);
			packet.Write(WeepNet.Tick);
			packet.Write(Player.statLife);
			packet.Write(cause);
			packet.Write(healAmount);
			packet.Send(Player.whoAmI);
		}

		internal static void ReceiveVitals(BinaryReader r)
		{
			NaughtPlayer naught = WeepNet.ReadPlayer(r, out uint session);
			uint revision = r.ReadUInt32();
			_ = r.ReadUInt32();
			int life = r.ReadInt32();
			byte cause = r.ReadByte();
			int heal = r.ReadInt32();
			if (!WeepNet.Complete(r) || naught?.Player.whoAmI != Main.myPlayer || !naught.MatchesSession(session)
				|| !WeepNet.Newer(revision, naught.vitalsRevision) || life <= 0 || cause is < 1 or > 3 || heal < 0)
				return;

			naught.vitalsRevision = revision;
			naught.Player.statLife = Math.Min(life, naught.Player.statLifeMax2);
			if (heal > 0 && !Main.dedServ)
				naught.Player.HealEffect(heal, broadcast: false);
		}
	}
}
