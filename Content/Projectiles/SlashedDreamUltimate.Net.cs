using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate
	{
		internal uint CastId { get; private set; }
		private uint netRevision, replicaRevision, lastPublishTick;
		private (byte Phase, int Stage, bool Hitstop, byte Flags) lastPublished;
		private bool replicaReady;
		private bool musicStartedForAudience;

		private byte NetPhase => isSheathing ? (byte)4 : isSwinging ? (byte)3 : Timer >= UnsheathDuration ? (byte)2 : (byte)1;
		private byte NetFlags => (byte)((sheathClickDone ? 1 : 0) | (sheathDamageDone ? 2 : 0));

		internal override void WriteState(BinaryWriter writer) => writer.Write(CastId == 0 ? CasterProjectile.Generation(Projectile) : CastId);

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			uint cast = reader.ReadUInt32();
			if (accepted && CastId == 0 && cast != 0)
				CastId = cast;
		}

		internal void Publish(int toWho = -1, bool ended = false)
		{
			if (Main.netMode != NetmodeID.Server || Owner?.GetModPlayer<NaughtPlayer>() is not { } caster)
				return;

			CastId = CasterProjectile.Generation(Projectile);
			byte phase = ended ? (byte)0 : NetPhase;
			var transition = (phase, SlashStage, hitstopFrames > 0, NetFlags);
			if (toWho < 0 && !ended && transition == lastPublished && unchecked(WeepNet.Tick - lastPublishTick) < 15)
				return;

			using ModPacket packet = WeepNet.Packet(WeepPacketType.UltimateState);
			caster.WritePlayerRef(packet);
			packet.Write(CastId);
			packet.Write(++netRevision);
			packet.Write(WeepNet.Tick);
			packet.Write(ended ? (byte)0 : (byte)Projectile.owner);
			packet.Write(ended ? -1 : Projectile.identity);
			packet.Write(ended ? 0 : Projectile.type);
			packet.Write(ended ? 0u : CasterProjectile.Generation(Projectile));
			packet.Write(phase);
			packet.Write((byte)SlashStage);
			packet.Write((sbyte)LockedFacingDir);
			packet.WriteVector(freezePosition);
			packet.WriteVector(UltOrigin);
			packet.Write((ushort)Timer);
			packet.Write((ushort)swingTimer);
			packet.Write((ushort)swingDuration);
			packet.Write((ushort)sheathTimer);
			packet.Write((ushort)Math.Max(0, remainingSlashingTime));
			packet.Write((ushort)hitstopFrames);
			packet.Write((byte)swingType);
			packet.Write(NetFlags);
			packet.WriteVector(new(stageStartPos3D.F, stageStartPos3D.U));
			packet.Write(stageStartPos3D.Z);
			packet.Write(stageStartLean);
			packet.WriteVector(new(sheathStartPos3D.F, sheathStartPos3D.U));
			packet.Write(sheathStartPos3D.Z);
			packet.Write(sheathStartLean);
			packet.Send(toWho);
			if (toWho < 0)
			{
				lastPublished = transition;
				lastPublishTick = WeepNet.Tick;
			}
		}

		private void SampleReplica(NaughtPlayer naught)
		{
			bool seedPose = !playerPose.HasValue;
			if (UltimateNet.TryGet(this, replicaRevision, out var state, out int elapsed))
			{
				replicaRevision = state.Revision;
				if (state.Phase == 0)
				{
					Projectile.Kill();
					return;
				}

				bool newSwing = state.Phase == 3 && (!isSwinging || swingType != state.SwingType);
				seedPose |= newSwing || (state.Phase == 4 && !isSheathing);
				bool startCamera = !replicaReady && Owner.whoAmI == Main.myPlayer;
				if (!replicaReady)
					VisualDrawDirection = state.Facing;
				replicaReady = hasSetFreezePos = true;
				UltOrigin = state.Origin;
				freezePosition = state.FreezePosition;
				LockedFacingDir = state.Facing;
				Timer = state.Timer + elapsed;
				SlashStage = state.Stage;
				isSwinging = state.Phase == 3;
				isSheathing = state.Phase == 4;
				swingType = state.SwingType;
				swingDuration = state.SwingDuration;
				hitstopFrames = Math.Max(0, state.Hitstop - elapsed);
				swingTimer = state.SwingTimer + Math.Max(0, elapsed - state.Hitstop);
				sheathTimer = state.SheathTimer + Math.Max(0, elapsed - state.Hitstop);
				remainingSlashingTime = state.SlashingRemaining;
				sheathClickDone = (state.Flags & 1) != 0;
				sheathDamageDone = (state.Flags & 2) != 0;
				stageStartPos3D = new(state.StageXY.X, state.StageXY.Y, state.StageZ);
				stageStartLean = state.StageLean;
				sheathStartPos3D = new(state.SheathXY.X, state.SheathXY.Y, state.SheathZ);
				sheathStartLean = state.SheathLean;
				SetReplicaChoreography();

				if (newSwing)
				{
					preRibbonSpawned = false;
					windupAudioPlayed = true;
					realRibbonSpawned = false;
					resurgeWindupFlashSpawned = false;
				}

				Vector2 screenAnchor = ComputeCombatAnchorScreenPos();
				SafeFrameOrigin = Ult3DProjection.ComputeSafeFrameOrigin(UltOrigin, screenAnchor);
				if (startCamera)
					naught.BeginUltCamera(Main.screenPosition, screenAnchor);
			}
			else if (replicaReady)
			{
				Timer++;
				if (hitstopFrames > 0)
					hitstopFrames--;
				else if (isSwinging && swingTimer < swingDuration)
					swingTimer++;
				else if (isSheathing)
					sheathTimer++;
			}

			if (!replicaReady || !Projectile.active)
				return;

			LockCaster(naught);
			UpdateUltMusic();
			TrackLiveSeam();
			bool inHitstop = hitstopFrames > 0;
			if (inHitstop && !seedPose)
				return;

			if (DomainNet.CanPresent(Owner))
			{
				if (!inHitstop)
					UpdateVisualBuffers();
				UpdateChoreographyAndPlayerPose();
			}
			Owner.direction = VisualDrawDirection >= 0 ? 1 : -1;
			UpdateUltCameraDirector(naught);
		}

		private void SetReplicaChoreography()
		{
			if (swingType < 2)
			{
				PartitionPreemptiveStageTiming(swingDuration, out prePhaseEndTick, out coilEndTick, out blurEndTick);
			}
			else
			{
				prePhaseEndTick = 0;
				coilEndTick = swingType == 2 ? Math.Max(3, (int)MathF.Round(swingDuration * 0.24f))
					: swingDuration == 28 ? 11 : 19;
				blurEndTick = swingType == 2 ? Math.Max(coilEndTick + 2, Math.Min(swingDuration - 5, (int)MathF.Round(swingDuration * 0.34f)))
					: coilEndTick + 2;
			}
		}

		private void Cue(byte cue, byte variant = 0)
		{
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(Owner.GetModPlayer<NaughtPlayer>(), cue, Owner.Center, CastId, variant);
			else if (Main.netMode == NetmodeID.SinglePlayer)
				PlayNetworkCue(cue, Owner.Center, variant);
		}

		internal static void PlayNetworkCue(byte cue, Vector2 position, byte variant)
		{
			if (Main.dedServ)
				return;

			switch (cue)
			{
				case 4:
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.3f, Volume = 0.95f }, position);
					SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -0.2f, Volume = 0.9f }, position);
					break;
				case 5:
					SoundEngine.PlaySound(WeepSound.AcheronUnsheath, position);
					SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.35f, Volume = 1f }, position);
					break;
				case 6:
					SoundEngine.PlaySound(SoundID.Item30 with { Pitch = 0.35f, Volume = 1f }, position);
					break;
				case 7:
					SoundEngine.PlaySound(WeepSound.AcheronWindup, position);
					SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.65f }, position);
					break;
				case 8:
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Volume = 0.72f, Pitch = 0.22f + variant * 0.08f }, position);
					SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.5f, Volume = 0.55f }, position);
					break;
				case 9:
					SoundEngine.PlaySound(variant == 1 ? WeepSound.AcheronSlash1 : variant == 2 ? WeepSound.AcheronSlash2 : WeepSound.AcheronSlash3, position);
					SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.18f * variant, Volume = 0.85f }, position);
					break;
				case 10:
					SoundEngine.PlaySound(WeepSound.AcheronResurge, position);
					SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.5f, Volume = 1f }, position);
					break;
				case 11:
					SoundEngine.PlaySound(WeepSound.AcheronSheath, position);
					break;
				case 12:
					SoundEngine.PlaySound(SoundID.Unlock with { Pitch = 0.2f, Volume = 0.85f }, position);
					SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.45f, Volume = 1f }, position);
					break;
				case 13:
					SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.15f, Volume = 1f }, position);
					SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = -0.2f, Volume = 1f }, position);
					break;
				case 14:
					SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.75f }, position);
					break;
				case 15:
					SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = 0.1f, Volume = 0.95f }, position);
					break;
				case 19:
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.7f }, position);
					break;
				case 20:
					SoundEngine.PlaySound(WeepSound.KatanaSprint with { Volume = 0.85f, Pitch = 0.05f }, position);
					break;
				case 22:
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f }, position);
					break;
				case 24:
					SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.80f }, position);
					SoundEngine.PlaySound(SoundID.Thunder with { Pitch = 0.35f, Volume = 0.42f }, position);
					break;
				case 25:
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.5f, Volume = 0.95f }, position);
					break;
				case 31:
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.3f, Volume = 0.35f }, position);
					break;
				case 32:
					SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.05f + 0.014f * variant, Volume = 0.55f }, position);
					break;
				case 23:
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = 0.02f, Volume = 0.5f }, position);
					break;
				case 29:
					SoundEngine.PlaySound(variant == 0 ? WeepSound.KatanaA : variant == 1 ? WeepSound.KatanaB : SoundID.Item29,
						position);
					break;
			}
		}

		private ushort seamTarget = ushort.MaxValue;
		private uint seamGeneration;

		private void SendImpact(byte cue, byte variant, Vector2 position, NPC target)
		{
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(Owner.GetModPlayer<NaughtPlayer>(), cue, position, CastId, variant,
					target: target == null ? ushort.MaxValue : (ushort)target.whoAmI,
					targetGeneration: target?.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration ?? 0);
		}

		private void TrackLiveSeam()
		{
			NPC target = seamTarget < Main.maxNPCs ? Main.npc[seamTarget] : null;
			if (target is not { active: true, life: > 0 } || target.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration != seamGeneration)
			{
				target = FindPrimaryTarget();
				seamTarget = target == null ? ushort.MaxValue : (ushort)target.whoAmI;
				seamGeneration = target?.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration ?? 0;
			}
			for (int i = 0; i < ActiveSeams.Count; i++)
			{
				var seam = ActiveSeams[i];
				if (!seam.PersistUntilSnap)
					continue;
				seam.WorldCenter = target?.Center ?? UltOrigin + new Vector2(LockedFacingDir * 160f, 0f);
				ActiveSeams[i] = seam;
			}
		}

		internal void PresentImpact(byte cue, byte variant, Vector2 position, ushort target, uint generation)
		{
			if (!(DomainNet.CanPresent(Owner) || Owner?.whoAmI == Main.myPlayer))
				return;

			float angle = (cue, variant) switch
			{
				(8, 1) => MathHelper.ToRadians(LockedFacingDir > 0 ? 8f : 172f),
				(8, 2) => MathHelper.ToRadians(LockedFacingDir > 0 ? 26f : 154f),
				(9, 1) => LockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f,
				(9, 2) => MathHelper.ToRadians(-146f),
				(9, 3) => MathHelper.ToRadians(34f),
				(10, _) => MathHelper.Pi,
				_ => 0f,
			};

			if (cue == 13)
			{
				ActiveSeams.Clear();
				SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 220f, 26, 0.85f, true);
			}
			else if (cue is 8 or 9 or 10)
			{
				if (cue == 10)
				{
					seamTarget = target;
					seamGeneration = generation;
				}
				ActiveSeams.Add(new UltCleaveSeam3D
				{
					WorldCenter = position,
					Angle = angle,
					HalfLength = Main.screenWidth * (cue == 8 ? 0.42f : cue == 9 ? 0.72f : 0.95f),
					HalfWidth = cue == 8 ? 8.5f : cue == 9 ? (variant == 3 ? 28f : 18f) : 52f,
					Seed = variant * 0.23f,
					MaxAge = cue == 8 ? 20 : cue == 9 ? 44 : 240,
					PersistUntilSnap = cue == 10,
				});
				if (cue == 8)
					SpawnPreemptiveImpactVisuals(position, angle);
				else
					SpawnImpactVisuals(position, cue == 10);
			}

			NihilityDomainSystem.AnomalyPulse = cue == 8 ? 0.36f : cue == 13 ? 0.85f : 1f;
			NihilityDomainSystem.NegativeFlash = cue == 10 ? 1f : cue == 9 ? (variant == 3 ? 0.50f : 0.38f) : 0f;
			if (Owner.whoAmI == Main.myPlayer)
			{
				NaughtPlayer naught = Owner.GetModPlayer<NaughtPlayer>();
				naught.AddUltCameraRecoil(new Vector2(LockedFacingDir * (cue == 8 ? 4.5f : 14f), 2f));
				naught.PunchUltCameraZoom(cue == 10 ? -0.56f : cue == 8 ? -0.08f : -0.28f);
			}
		}
	}
}
