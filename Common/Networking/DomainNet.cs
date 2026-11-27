using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Networking
{
	internal static class DomainNet
	{
		internal const float MaxRadius = 2800f;
		private const float RangeSquared = MaxRadius * MaxRadius;

		internal sealed class Field
		{
			internal uint Session, Revision, Start, WaveStart;
			internal byte Phase, Wave;
			internal Vector2 Origin, CloseCenter, WaveOrigin;
			internal float StartRadius, WaveStartRadius;

			internal Vector2 AudienceOrigin(int slot) => Phase == 3 && Main.player[slot] is { active: true } player
				? player.Center : Phase == 3 ? CloseCenter : Origin;
			internal float Progress => Phase == 3
				? Math.Max(0f, MathF.Sqrt(StartRadius / MaxRadius) - Elapsed(Start, 150))
				: Phase == 1 ? Elapsed(Start, 300) : 1f;

			internal float Radius => Phase switch
			{
				1 => Expand(Progress) * MaxRadius,
				2 => MaxRadius,
				3 => Progress * Progress * MaxRadius,
				_ => 0f,
			};

			internal float WaveProgress => Wave == 3 ? 1f - Elapsed(WaveStart, 154) : Wave == 1 ? Elapsed(WaveStart, 180) : 1f;
			internal float WaveRadius => Wave switch
			{
				1 => Expand(WaveProgress) * MaxRadius,
				2 => MaxRadius,
				3 => WaveStartRadius * WaveProgress * WaveProgress,
				_ => 0f,
			};
		}

		private static readonly Field[] fields = new Field[Main.maxPlayers];
		private static uint eventId, lastCue;
		internal static int SelectedCaster { get; private set; } = -1;
		internal static Field Selected => SelectedCaster < 0 ? null : fields[SelectedCaster];

		private static float Elapsed(uint start, int duration) => MathHelper.Clamp(unchecked(WeepNet.Tick - start) / (float)duration, 0f, 1f);
		private static float Expand(float t) => 1f - (1f - t) * (1f - t);
		private static bool Eligible(Field field) => field != null && field.Phase != 0 && (field.Phase != 3 || field.Radius > 0f);
		internal static bool IsActive(int slot) => Eligible(fields[slot]);
		internal static bool CanCast(int slot) => fields[slot]?.Phase is 1 or 2;
		internal static bool Contains(int slot, Vector2 position) => fields[slot] is { } field && Eligible(field)
			&& Vector2.DistanceSquared(position, field.AudienceOrigin(slot)) <= field.Radius * field.Radius;

		internal static bool IsNearby(Vector2 listener, Vector2 origin) => Vector2.DistanceSquared(listener, origin) <= RangeSquared;

		internal static bool CanPresent(Player caster) => !Main.dedServ && caster != null
			&& (Main.netMode == NetmodeID.SinglePlayer || SelectedCaster == caster.whoAmI);

		internal static bool ViewportInside(Vector2 origin)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				return true;

			Matrix inverse = Matrix.Invert(Main.GameViewMatrix.TransformationMatrix);
			return IsNearby(Main.screenPosition + Vector2.Transform(Vector2.Zero, inverse), origin)
				&& IsNearby(Main.screenPosition + Vector2.Transform(new Vector2(Main.screenWidth, 0), inverse), origin)
				&& IsNearby(Main.screenPosition + Vector2.Transform(new Vector2(0, Main.screenHeight), inverse), origin)
				&& IsNearby(Main.screenPosition + Vector2.Transform(new Vector2(Main.screenWidth, Main.screenHeight), inverse), origin);
		}

		internal static void Toggle(NaughtPlayer caster)
		{
			int slot = caster.Player.whoAmI;
			caster.EnsureSession();
			Field field = fields[slot];
			if (field == null || !caster.MatchesSession(field.Session))
				fields[slot] = field = new Field { Session = caster.NetworkSession };

			if (field.Phase is 1 or 2)
			{
				field.StartRadius = field.Radius;
				field.Phase = 3;
				field.CloseCenter = caster.Player.Center;
				SendCue(caster, 2, field.CloseCenter);
			}
			else
			{
				field.Phase = 1;
				field.StartRadius = 0f;
				field.Origin = caster.Player.Center;
				field.CloseCenter = field.Origin;
				SendCue(caster, 1, field.Origin);
			}

			field.Start = WeepNet.Tick;
			Send(slot);
		}

		internal static void SetWave(NaughtPlayer caster, byte phase, Vector2 origin)
		{
			if (Main.netMode != NetmodeID.Server || fields[caster.Player.whoAmI] is not { } field)
				return;

			field.WaveStartRadius = phase == 3 ? field.WaveRadius : 0f;
			field.WaveStart = WeepNet.Tick;
			field.WaveOrigin = origin;
			field.Wave = phase;
			Send(caster.Player.whoAmI);
		}

		internal static void Remove(NaughtPlayer caster)
		{
			int slot = caster.Player.whoAmI;
			if (fields[slot] is not { Phase: > 0 } field || !caster.MatchesSession(field.Session))
				return;

			field.Phase = field.Wave = 0;
			field.Start = field.WaveStart = WeepNet.Tick;
			Send(slot);
		}

		internal static void Clear()
		{
			Array.Clear(fields);
			SelectedCaster = -1;
			eventId = lastCue = 0;
		}

		internal static void Select()
		{
			SelectedCaster = -1;
			if (Main.dedServ || Main.LocalPlayer is not { active: true } listener)
				return;

			bool bestUltimate = false;
			float bestDistance = float.PositiveInfinity;
			for (int i = 0; i < fields.Length; i++)
			{
				Field field = fields[i];
				Player caster = Main.player[i];
				if (!Eligible(field) || caster is not { active: true, dead: false })
					continue;

				var naught = caster.GetModPlayer<NaughtPlayer>();
				float distance = Vector2.DistanceSquared(listener.Center, field.AudienceOrigin(i));
				if (distance > RangeSquared || (naught.NetworkSession != 0 && !naught.MatchesSession(field.Session)))
					continue;

				if (i == Main.myPlayer)
				{
					SelectedCaster = i;
					return;
				}

				bool ultimate = naught.IsInUltimate;
				if ((ultimate && !bestUltimate) || (ultimate == bestUltimate && distance < bestDistance))
				{
					SelectedCaster = i;
					bestUltimate = ultimate;
					bestDistance = distance;
				}
			}
		}

		internal static void Update()
		{
			if (Main.netMode != NetmodeID.Server)
				return;

			for (int i = 0; i < fields.Length; i++)
			{
				if (fields[i] is not { Phase: > 0 } field)
					continue;

				var caster = Main.player[i].GetModPlayer<NaughtPlayer>();
				if (caster.Player is not { active: true, dead: false } || !caster.MatchesSession(field.Session))
				{
					field.Phase = field.Wave = 0;
					Send(i);
					continue;
				}

				bool changed = false;
				if (field.Phase == 1 && field.Progress >= 1f)
				{
					field.Phase = 2;
					changed = true;
				}
				else if (field.Phase == 3)
				{
					field.CloseCenter = caster.Player.Center;
					if (field.Progress <= 0f)
					{
						field.Phase = field.Wave = 0;
						SendCue(caster, 3, field.CloseCenter);
						changed = true;
					}
					changed |= WeepNet.Tick % 15 == 0;
				}

				if (field.Wave == 1 && field.WaveProgress >= 1f)
				{
					field.Wave = 2;
					changed = true;
				}
				else if (field.Wave == 3 && field.WaveProgress <= 0f)
				{
					field.Wave = 0;
					changed = true;
				}

				if (changed) Send(i);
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
			packet.Write(field.Phase);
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
			Field field = new()
			{
				Session = session,
				Revision = revision,
				Phase = reader.ReadByte(),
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
	}
}
