using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer
	{
		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer)
				return;

			bool domain = ChrysosKeybindSystem.SkillKeybind?.JustPressed == true;
			bool ultimate = ChrysosKeybindSystem.UltKeybind?.JustPressed == true;

			if (Main.netMode == NetmodeID.SinglePlayer)
			{
				if (domain) ToggleDomain();
				if (ultimate && (ChrysosDebug.BypassActiveLocks || !IsInUltimate)) TryActivateUltimate();
				return;
			}

			if (!IsNaughtActive && !IsInUltimate && localHeld == 0)
				return;

			if (ultimate && (ChrysosDebug.BypassActiveLocks || !IsInUltimate) && IsNaughtActive && !IsNaughtHeld
				&& SlashedDream >= MaxSlashedDream && (ChrysosDebug.NoAbilityCooldowns || UltimateRecastCooldown <= 0))
			{
				ultLockedSlot = TrySelectNaughtHotbarSlot();
			}

			byte held = (byte)((Main.mouseLeft && !Player.mouseInterface ? 1 : 0) | (ChrysosKeybindSystem.UltKeybind?.Current == true ? 2 : 0));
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
			if ((edges & 8) != 0 && CanCastFlashStep() && dashPreview == null && !Player.noItems && !Player.CCed && IsNaughtHeld)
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
				Player.position = Vector2.Lerp(preview.Start, preview.End, ChrysosEasing.QuadInOut(progress));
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
			if (Player.dead || Player.ghost || Player.CCed || !IsNaughtActive)
			{
				if ((edges & 8) != 0) PublishState(Player.whoAmI, force: true);
				return;
			}

			if ((buttons & 16) != 0) ToggleDomain();
			if ((buttons & 32) != 0 && (ChrysosDebug.BypassActiveLocks || !IsInUltimate))
			{
				remoteButtons &= 3;
				TryActivateUltimate();
			}

			if (!IsNaughtHeld || (!ChrysosDebug.BypassActiveLocks && (IsInUltimate || CasterProjectile.Find<NaughtDash>(Player.whoAmI) != null)) || Player.noItems)
			{
				if ((edges & 8) != 0) PublishState(Player.whoAmI, force: true);
				return;
			}

			NaughtHeldSwing swing = CasterProjectile.Find<NaughtHeldSwing>(Player.whoAmI);
			Vector2 direction = (acceptedAim - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
			if ((buttons & 8) != 0 && CanCastFlashStep())
			{
				swing?.Projectile.Kill();
				int spawn = CasterProjectile.Spawn(Player.GetSource_ItemUse(Player.HeldItem), Player.MountedCenter, direction,
					ModContent.ProjectileType<NaughtDash>(), 0, 0f, Player.whoAmI);
				if (spawn < Main.maxProjectiles)
				{
					if (!ChrysosDebug.NoRecastDebounce) DashRecastCooldown = Math.Max(DashRecastCooldown, 1);
				}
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
		internal bool UltimateHeld => Main.netMode == NetmodeID.SinglePlayer ? ChrysosKeybindSystem.UltKeybind?.Current == true : HasFreshInput && (remoteButtons & 2) != 0;

		internal bool ConsumeUltimatePress()
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				return ChrysosKeybindSystem.UltKeybind?.JustPressed == true;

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
			Timer(DashRecastCooldown), Timer(DashRecastWindow), Timer(DomainCooldown), Timer(DomainHoldTimer),
		];

		private static ushort Timer(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

		internal void PublishState(int toWho = -1, bool force = false)
		{
			EnsureSession();
			uint tick = WeepNet.Tick;
			Loadout loadout = CaptureLoadout();
			byte[] state = [(byte)((Player.active ? 1 : 0) | (IsInUltimate ? 2 : 0) | (DomainNet.IsActive(Player.whoAmI) ? 4 : 0)),
				loadout.Soul, loadout.Tide, loadout.Ruin, (byte)SlashedDream, (byte)OverflowDream, (byte)Math.Clamp(DashCharges, 0, 10)];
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
			byte dream = r.ReadByte(), overflow = r.ReadByte(), dashCharges = r.ReadByte();
			Span<ushort> timers = stackalloc ushort[15];
			for (int i = 0; i < timers.Length; i++) timers[i] = r.ReadUInt16();

			if (!WeepNet.Complete(r) || naught == null || flags > 7 || !loadout.Valid || dream > 9 || overflow > 5 || dashCharges > 10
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
			naught.DashCharges = dashCharges;
			naught.DashCooldown = timers[0];
			if (naught.dashPreview is { } preview && timers[0] == 0 && !ChrysosDebug.NoAbilityCooldowns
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
			naught.DashRecastCooldown = timers[11];
			naught.DashRecastWindow = timers[12];
			naught.DomainCooldown = timers[13];
			naught.DomainHoldTimer = timers[14];
			if (!Main.dedServ && justFilled && naught.Player.whoAmI == Main.myPlayer)
				Terraria.Audio.SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.85f, Pitch = 0.15f }, naught.Player.Center);
		}

		private void TickReplicaTimers()
		{
			ChrysosDebug.TickRecastDebounce(ref DashRecastCooldown);
			if (DashRecastWindow > 0) DashRecastWindow--;
			ChrysosDebug.TickAbilityCooldown(ref DashCooldown);
			if (ChrysosDebug.NoAbilityCooldowns) DomainCooldown = 0;
			else if (DomainCooldown > 0 && !IsInUltimate && !DomainNet.IsFullActive(Player.whoAmI)) DomainCooldown--;
			if (DomainHoldTimer > 0 && !IsInUltimate) DomainHoldTimer--;
			if (ChrysosDebug.NoAbilityCooldowns) UltimateRecastCooldown = 0;
			else if (UltimateRecastCooldown > 0) UltimateRecastCooldown--;
			ChrysosDebug.TickPassiveCooldown(ref FleetingStepDreamCooldown);
			if (VoidPhasingTimer > 0) VoidPhasingTimer--;
			ChrysosDebug.TickPassiveCooldown(ref VoidPhasingCooldown);
			if (ThunderCoreBuffTimer > 0) ThunderCoreBuffTimer--;
			if (EmancipatorCritBuffTimer > 0 && !IsInUltimate) EmancipatorCritBuffTimer--;
			if (SiphonMoveSpeedTimer > 0) SiphonMoveSpeedTimer--;
			if (e2CombatActivityTimer > 0) e2CombatActivityTimer--;
			StillWaterFocusTimer = HasStillWater && IsNaughtActive ? Math.Min(StillWaterFocusTimer + 1, StillWaterFocusDuration) : 0;
		}
	}
}
