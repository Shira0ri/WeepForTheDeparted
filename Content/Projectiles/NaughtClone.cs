using System.IO;
using System;
using System.Collections.Generic;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using ReLogic.Content;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtClone : WeepProjectile
	{
		public const int DefaultLifetime = 540; // 9 seconds @ 60 ticks/sec
		public const int MaxMarionetteClones = 4;
		public const float MarionetteTetherRange = 350f;
		public const float MarionetteSlackRadius = 175f;
		public const int MaxMarionetteTethersPerClone = 3;
		public const float CrucibleRadius = 288f; // 18 blocks
		public const int MaxCrucibleClones = 3;

		public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		public int Age = 0;
		public uint SpawnSequence = 0;
		public bool IsMarionetteIndefinite = false;
		public bool SuppressCycleOnKill = false;
		public bool SyncDissipating = false;
		public bool AwaitingChainEnd = false;
		public byte PoseVariant = 0;

		private int collectionPulseTimer = 0;
		private byte collectionPulseSeq = 0;
		private int syncDissipateTimer = 0;
		private const int SyncDissipateDuration = 18;
		private int syncCrossSlashTimer = 0;
		private const int SyncCrossSlashDuration = 22;
		private Vector2 syncCrossSlashStart;
		private Vector2 syncCrossSlashEnd;
		private Vector2 syncCrossSlashTargetCenter;
		private bool syncEmitRuptureFlash = false;
		private float syncShaderSeed = 0f;

		// Extensible data dictionary for future charms to modify this clone's behavior
		public readonly Dictionary<string, object> CharmData = new Dictionary<string, object>();

		// Shadow Marionette tethered enemy anchor IDs (deduplicated via ResolveKnotAnchor)
		public readonly List<int> MarionetteTetherNPCs = new List<int>();
		private readonly Dictionary<int, float> marionetteCandidateDistSq = new Dictionary<int, float>();
		private readonly List<(int AnchorId, float DistSq)> marionetteSortedCandidates = new List<(int, float)>();

		// Shadow Crucible per-clone furnace heat telemetry (updated by CrimsonKnotSystem)
		public int CrucibleActiveOverlapMax = 0;
		public bool CrucibleHasBurningTarget = false;

		private bool poseCaptured = false;
		private Vector2 snapshotDrawOffset;
		private int snapshotDirection = 1;
		private float snapshotGravDir = 1f;
		private Rectangle snapshotBodyFrame;
		private Rectangle snapshotLegFrame;
		private float snapshotFullRotation;
		private Vector2 snapshotFullRotationOrigin;

		public override void SetDefaults()
		{
			Projectile.width = 36;
			Projectile.height = 52;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = DefaultLifetime;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
			Projectile.netImportant = true;
		}

		public override bool? CanDamage() => false;

		public override bool ShouldUpdatePosition() => false;

		public void CapturePose(Player player)
		{
			poseCaptured = true;
			snapshotDrawOffset = player.position - Projectile.position;
			snapshotDirection = player.direction >= 0 ? 1 : -1;
			snapshotGravDir = player.gravDir >= 0f ? 1f : -1f;
			snapshotBodyFrame = player.bodyFrame;
			snapshotLegFrame = player.legFrame;
			snapshotFullRotation = player.fullRotation;
			snapshotFullRotationOrigin = player.fullRotationOrigin;
		}

		internal uint CycleId;

		internal override void WriteState(BinaryWriter writer)
		{
			writer.Write(SpawnSequence);
			writer.Write(CycleId);
			writer.Write(Age);
			writer.Write((byte)((poseCaptured ? 1 : 0) | (SuppressCycleOnKill ? 2 : 0) | (IsMarionetteIndefinite ? 4 : 0)
				| (SyncDissipating ? 8 : 0) | (CrucibleHasBurningTarget ? 16 : 0) | (AwaitingChainEnd ? 32 : 0)));
			writer.Write((sbyte)snapshotDirection);
			writer.Write((sbyte)snapshotGravDir);
			writer.WriteVector(snapshotDrawOffset);
			writer.WriteVector(snapshotFullRotationOrigin);
			writer.Write(snapshotFullRotation);
			WriteRectangle(writer, snapshotBodyFrame);
			WriteRectangle(writer, snapshotLegFrame);
			writer.Write((byte)Math.Clamp(syncDissipateTimer, 0, SyncDissipateDuration));
			writer.Write((byte)Math.Clamp(syncCrossSlashTimer, 0, SyncCrossSlashDuration));
			writer.Write(PoseVariant);
			writer.Write(collectionPulseSeq);
			writer.WriteVector(syncCrossSlashStart);
			writer.WriteVector(syncCrossSlashEnd);
			writer.WriteVector(syncCrossSlashTargetCenter);
			writer.Write((byte)MarionetteTetherNPCs.Count);
			foreach (int slot in MarionetteTetherNPCs) WeepNpcRef.Of(slot).Write(writer);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			uint sequence = reader.ReadUInt32(), cycle = reader.ReadUInt32();
			int age = reader.ReadInt32();
			byte flags = reader.ReadByte();
			sbyte facing = reader.ReadSByte(), gravity = reader.ReadSByte();
			Vector2 offset = reader.ReadFiniteVector(), origin = reader.ReadFiniteVector();
			float rotation = reader.ReadSingle();
			Rectangle body = ReadRectangle(reader), legs = ReadRectangle(reader);
			byte dissipate = reader.ReadByte(), cross = reader.ReadByte();
			byte poseVar = reader.ReadByte();
			byte pulseSeq = reader.ReadByte();
			Vector2 start = reader.ReadFiniteVector(), end = reader.ReadFiniteVector(), target = reader.ReadFiniteVector();
			byte count = reader.ReadByte();
			if (count > MaxMarionetteTethersPerClone)
				throw new InvalidDataException();
			replicaTethers.Clear();
			for (int i = 0; i < count; i++) replicaTethers.Add(WeepNpcRef.Read(reader));
			if (!accepted || age < 0 || flags > 63 || facing is not (-1 or 1) || gravity is not (-1 or 1)
				|| !float.IsFinite(rotation) || dissipate > SyncDissipateDuration || cross > SyncCrossSlashDuration || poseVar > 2)
				return;

			SpawnSequence = sequence;
			CycleId = cycle;
			Age = age;
			PoseVariant = poseVar;
			if (pulseSeq != collectionPulseSeq)
			{
				collectionPulseSeq = pulseSeq;
				TriggerCollectionPulseLocal();
			}
			poseCaptured = (flags & 1) != 0;
			SuppressCycleOnKill = (flags & 2) != 0;
			IsMarionetteIndefinite = (flags & 4) != 0;
			SyncDissipating = (flags & 8) != 0;
			CrucibleHasBurningTarget = (flags & 16) != 0;
			AwaitingChainEnd = (flags & 32) != 0;
			snapshotDirection = facing;
			snapshotGravDir = gravity;
			snapshotDrawOffset = offset;
			snapshotFullRotationOrigin = origin;
			snapshotFullRotation = rotation;
			snapshotBodyFrame = body;
			snapshotLegFrame = legs;
			syncDissipateTimer = dissipate;
			syncCrossSlashTimer = cross;
			syncCrossSlashStart = start;
			syncCrossSlashEnd = end;
			syncCrossSlashTargetCenter = target;
			syncEmitRuptureFlash = cross > 0 && SpawnSequence % 2 == 1;
			syncShaderSeed = (Projectile.identity % 17) * 0.19f;
		}

		private readonly List<WeepNpcRef> replicaTethers = new(MaxMarionetteTethersPerClone);

		private static void WriteRectangle(BinaryWriter writer, Rectangle value)
		{
			writer.Write(value.X);
			writer.Write(value.Y);
			writer.Write(value.Width);
			writer.Write(value.Height);
		}

		private static Rectangle ReadRectangle(BinaryReader reader) =>
			new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());

		public void TriggerCollectionPulse()
		{
			if (WeepNet.Authority)
			{
				collectionPulseSeq++;
				if (Main.netMode == NetmodeID.Server)
					Projectile.netUpdate = true;
			}
			TriggerCollectionPulseLocal();
		}

		private void TriggerCollectionPulseLocal()
		{
			if (Main.dedServ)
				return;

			collectionPulseTimer = WeepOctoboltTuning.CloneCollectionPulseTicks;
			for (int i = 0; i < 6; i++)
			{
				Vector2 vel = Main.rand.NextVector2Circular(4.2f, 4.2f);
				Color col = i % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
				WeepParticles.Spawn<VoidSparkPRT>(Projectile.Center, vel, col, 0.85f);
			}
		}

		public override void AI()
		{
			if (Owner == null || !Owner.active || Owner.dead || Owner.ghost)
			{
				AwaitingChainEnd = false;
				if (IsMarionetteIndefinite)
				{
					SuppressCycleOnKill = true;
					Projectile.Kill();
					return;
				}
			}
			else if (WeepNet.Authority && !poseCaptured)
			{
				CapturePose(Owner);
			}

			Age++;

			if (collectionPulseTimer > 0)
				collectionPulseTimer--;

			if (syncCrossSlashTimer > 0)
				syncCrossSlashTimer--;

			if (SyncDissipating)
			{
				syncDissipateTimer++;
				if (!Main.dedServ && syncDissipateTimer % 3 == 0)
				{
					Vector2 pVel = Main.rand.NextVector2Circular(2.4f, 2.4f) - Vector2.UnitY * 0.8f;
					WeepParticles.Spawn<CrimsonPetalPRT>(Projectile.Center, pVel, new Color(245, 30, 55, 220), 0.85f);
				}

				if (syncDissipateTimer >= SyncDissipateDuration)
				{
					SuppressCycleOnKill = true;
					Projectile.Kill();
					return;
				}
			}

			// Subtle ambient ethereal Octobolt violet sparks
			if (!Main.dedServ && Age % 18 == 0)
			{
				Vector2 dustPos = Projectile.position + new Vector2(Main.rand.NextFloat(Projectile.width), Main.rand.NextFloat(Projectile.height));
				Vector2 vel = -Vector2.UnitY * Main.rand.NextFloat(0.4f, 1.0f);
				Color col = Main.rand.NextBool() ? WeepOctoboltTuning.ElectricViolet : WeepOctoboltTuning.HotLavender;
				WeepParticles.Spawn<VoidSparkPRT>(dustPos, vel, col, 0.65f);
			}

			// Soft ethereal purple lighting
			if (!Main.dedServ)
				Lighting.AddLight(Projectile.Center, new Vector3(0.25f, 0.08f, 0.35f));

			var naughtPlayer = Owner?.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer != null)
			{
				// Synchronized Execution / Flash Step recast window: hold clone expiry until chain ends or Ult finishes
				if ((naughtPlayer.IsInUltimate || AwaitingChainEnd) && !IsMarionetteIndefinite && !SyncDissipating)
				{
					if (AwaitingChainEnd)
						Projectile.timeLeft = Math.Max(Projectile.timeLeft + 1, WeepBalance.Active.CloneExpiryDelayTicks);
					else
					{
						Projectile.timeLeft++;
						if (Projectile.timeLeft < 2)
							Projectile.timeLeft = 2;
					}
				}

				if (!WeepNet.Authority)
				{
					MarionetteTetherNPCs.Clear();
					foreach (WeepNpcRef tether in replicaTethers)
						if (tether.Resolve() is { } npc) MarionetteTetherNPCs.Add(npc.whoAmI);
					if (IsMarionetteIndefinite) Projectile.timeLeft = DefaultLifetime;
					return;
				}

				// Shadow Marionette: Indefinite lifetime while equipped + deduplicated tethers to up to 3 nearest enemy anchors
				if (naughtPlayer.HasShadowMarionette)
				{
					IsMarionetteIndefinite = true;
					Projectile.timeLeft = DefaultLifetime;

					if (Age == 1 || Age % 12 == 0)
					{
						RefreshMarionetteTethers();
						Projectile.netUpdate = Main.netMode == NetmodeID.Server;
					}
					else
					{
						PruneInactiveMarionetteTethers();
					}
				}
				else
				{
					IsMarionetteIndefinite = false;
					if (MarionetteTetherNPCs.Count > 0)
					{
						MarionetteTetherNPCs.Clear();
					}
				}
			}
			else
			{
				IsMarionetteIndefinite = false;
				if (MarionetteTetherNPCs.Count > 0)
				{
					MarionetteTetherNPCs.Clear();
				}
			}
		}
	}
}
