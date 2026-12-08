using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Networking
{
	internal static partial class DomainNet
	{
		internal static void SendCue(NaughtPlayer caster, byte cue, Vector2 position, uint cast = 0, byte variant = 0, int value = 0,
			ushort target = ushort.MaxValue, uint targetGeneration = 0)
		{
			caster.EnsureSession();
			using ModPacket packet = WeepNet.Packet(WeepPacketType.PresentationCue);
			caster.WritePlayerRef(packet);
			packet.Write(cast);
			packet.Write(++eventId);
			packet.Write(WeepNet.Tick);
			packet.Write(cue);
			packet.WriteVector(position);
			packet.Write(target);
			packet.Write(targetGeneration);
			packet.Write((byte)0);
			packet.Write(-1);
			packet.Write(0);
			packet.Write(0u);
			packet.Write(variant);
			packet.Write(value);
			packet.Send();
		}

		internal static void ReceiveCue(BinaryReader reader)
		{
			NaughtPlayer caster = WeepNet.ReadPlayer(reader, out uint session);
			uint cast = reader.ReadUInt32();
			uint id = reader.ReadUInt32();
			_ = reader.ReadUInt32();
			byte cue = reader.ReadByte();
			Vector2 position = reader.ReadFiniteVector();
			ushort target = reader.ReadUInt16();
			uint targetGeneration = reader.ReadUInt32();
			byte owner = reader.ReadByte();
			int identity = reader.ReadInt32(), type = reader.ReadInt32();
			uint generation = reader.ReadUInt32();
			byte variant = reader.ReadByte();
			int value = reader.ReadInt32();

			if (!WeepNet.Complete(reader) || Main.dedServ || caster == null || (caster.NetworkSession != 0 && !caster.MatchesSession(session))
				|| !WeepNet.Newer(id, lastCue) || cue is < 1 or > 33 || owner != 0 || identity != -1 || type != 0 || generation != 0)
				return;

			lastCue = id;
			if (cue == 28)
			{
				CritFeedbackSystem.Receive(target, targetGeneration, value);
				return;
			}
			Select();
			if (Main.LocalPlayer is not { active: true } listener)
				return;

			int slot = caster.Player.whoAmI;
			bool ultimateCue = cue is >= 4 and <= 15 or 29;
			Vector2 audience = ultimateCue ? fields[slot]?.AudienceOrigin(slot) ?? position : position;
			if (!IsNearby(listener.Center, audience))
				return;

			switch (cue)
			{
				case 1:
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.3f, Volume = 0.95f }, position);
					SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -0.2f, Volume = 0.9f }, position);
					break;
				case 2:
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.4f, Volume = 0.85f }, position);
					break;
				case 3:
					SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.1f, Volume = 0.7f }, position);
					SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.35f, Volume = 0.65f }, position);
					break;
				case 18:
					if (caster.Player.whoAmI == Main.myPlayer && target < Main.maxNPCs && value > 0)
						GlobalNPCs.CrimsonKnotGlobalNPC.TriggerMilestoneFeedback(caster.Player, Main.npc[target], value);
					break;
				case 16:
					if (target < Main.maxNPCs && Main.npc[target].active
						&& Main.npc[target].GetGlobalNPC<GlobalNPCs.CrimsonKnotGlobalNPC>().SpawnGeneration == targetGeneration)
						CrimsonKnotTransferBeam.SpawnBeam(listener.GetSource_FromThis(), position, target);
					break;
				default:
					SlashedDreamUltimate.PlayNetworkCue(cue, position, variant);
					if (cue is 8 or 9 or 10 or 13 && CasterProjectile.Find<SlashedDreamUltimate>(slot) is { } ultimate
						&& (ultimate.CastId == cast || ultimate.CastId == 0))
						ultimate.PresentImpact(cue, variant, position, target, targetGeneration);
					break;
			}
		}

		internal static void Send(int slot, int toWho = -1)
		{
			if (fields[slot] is not { } field)
				return;

			using ModPacket packet = WeepNet.Packet(WeepPacketType.DomainState);
			packet.Write((byte)slot);
			packet.Write(field.Session);
			packet.Write(++field.Revision);
			packet.Write(WeepNet.Tick);
			packet.Write((byte)(field.Phase | (field.IsPartial ? 128 : 0)));
			packet.Write(field.Start);
			packet.WriteVector(field.Origin);
			packet.WriteVector(field.CloseCenter);
			packet.Write(field.StartRadius);
			packet.Write(field.Wave);
			packet.Write(field.WaveStart);
			packet.WriteVector(field.WaveOrigin);
			packet.Write(field.WaveStartRadius);
			packet.Send(toWho);
		}

		internal static void Receive(BinaryReader reader)
		{
			byte slot = reader.ReadByte();
			uint session = reader.ReadUInt32(), revision = reader.ReadUInt32(), tick = reader.ReadUInt32();
			byte rawPhase = reader.ReadByte();
			Field field = new()
			{
				Session = session,
				Revision = revision,
				IsPartial = (rawPhase & 128) != 0,
				Phase = (byte)(rawPhase & 127),
				Start = LocalStart(reader.ReadUInt32(), tick),
				Origin = reader.ReadFiniteVector(),
				CloseCenter = reader.ReadFiniteVector(),
				StartRadius = reader.ReadSingle(),
				Wave = reader.ReadByte(),
				WaveStart = LocalStart(reader.ReadUInt32(), tick),
				WaveOrigin = reader.ReadFiniteVector(),
				WaveStartRadius = reader.ReadSingle(),
			};

			if (!WeepNet.Complete(reader) || slot >= Main.maxPlayers || session == 0 || field.Phase > 3 || field.Wave > 3
				|| !ValidRadius(field.StartRadius) || !ValidRadius(field.WaveStartRadius))
				return;

			Field previous = fields[slot];
			if (previous != null && (previous.Session == session ? !WeepNet.Newer(revision, previous.Revision)
				: !WeepNet.Newer(session, previous.Session)))
				return;

			fields[slot] = field;
		}

		private static bool ValidRadius(float value) => float.IsFinite(value) && value >= 0f && value <= MaxRadius;
		private static uint LocalStart(uint start, uint tick) => unchecked(WeepNet.Tick - Math.Min(tick - start, 3600u));
	}
}
