using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	/// <summary>
	/// Chained clone-collector razor cut vector anchored relative to the target enemy.
	/// Streaks a violet phantom runner across the segment while holding the cut line
	/// taut until the Octobolt Cross-Rift finale pops.
	/// </summary>
	public partial class NaughtCycleSlash : WeepProjectile
	{
		public const int DefaultLinger = 24;
		private const int RunnerFrames = WeepOctoboltTuning.CollectorRunnerFrames;

		public override string Texture => "ChrysosLib/Assets/Textures/SlashBrush01";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		public int TargetWhoAmI
		{
			get => (int)Projectile.ai[0];
			set => Projectile.ai[0] = value;
		}

		public float Escalate => MathHelper.Clamp(MathF.Abs(Projectile.ai[2]) - 0.01f, 0f, 1f);

		private WeepNpcRef targetRef;
		private Vector2 anchorWorld;
		private Vector2 startOffset;
		private Vector2 endOffset;
		private int lingerDuration = DefaultLinger;
		private bool isFinalCollectorPass;
		private bool initialized;
		private int timer;
		private float seed;

		public static NaughtCycleSlash Spawn(
			IEntitySource source,
			NPC target,
			Vector2 startWorld,
			Vector2 endWorld,
			float escalate,
			bool isFinalCollectorPass,
			int lingerDuration,
			int damage,
			float knockBack,
			int owner,
			int critChance = 0)
		{
			if (target == null || !target.active)
				return null;

			float angle = (endWorld - startWorld).ToRotation();
			float packedAi2 = 0.01f + MathHelper.Clamp(escalate, 0f, 1f);
			int clampedLinger = Math.Clamp(lingerDuration, 12, 120);

			int idx = CasterProjectile.Spawn(
				source,
				target.Center,
				Vector2.Zero,
				ModContent.ProjectileType<NaughtCycleSlash>(),
				Math.Max(1, damage),
				knockBack,
				owner,
				target.whoAmI,
				MathHelper.WrapAngle(angle),
				packedAi2);

			if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is NaughtCycleSlash slash)
			{
				Projectile proj = Main.projectile[idx];
				if (critChance > 0)
					proj.CritChance = critChance;

				slash.ConfigureSegment(target, startWorld, endWorld, isFinalCollectorPass, clampedLinger);
				if (Main.netMode == NetmodeID.Server)
					proj.netUpdate = true;
				return slash;
			}

			return null;
		}

		private void ConfigureSegment(NPC target, Vector2 startWorld, Vector2 endWorld, bool finalPass, int linger)
		{
			initialized = true;
			targetRef = WeepNpcRef.Of(target.whoAmI);
			anchorWorld = target.Center;
			startOffset = startWorld - anchorWorld;
			endOffset = endWorld - anchorWorld;
			isFinalCollectorPass = finalPass;
			lingerDuration = linger;
			seed = (Projectile.identity * 0.6180339887f) % 1f;
			if (seed < 0f) seed += 1f;
			Projectile.timeLeft = lingerDuration + 2;
		}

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
			Projectile.timeLeft = DefaultLinger + 2;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = -1;
		}

		public override bool? CanDamage() => false;
		public override bool ShouldUpdatePosition() => false;

		internal override void WriteState(BinaryWriter writer)
		{
			targetRef.Write(writer);
			writer.WriteVector(anchorWorld);
			writer.WriteVector(startOffset);
			writer.WriteVector(endOffset);
			writer.Write((ushort)timer);
			writer.Write((ushort)lingerDuration);
			writer.Write((byte)(isFinalCollectorPass ? 1 : 0));
			writer.Write(seed);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			WeepNpcRef target = WeepNpcRef.Read(reader);
			Vector2 anchor = reader.ReadFiniteVector();
			Vector2 sOff = reader.ReadFiniteVector();
			Vector2 eOff = reader.ReadFiniteVector();
			ushort elapsed = reader.ReadUInt16();
			ushort linger = reader.ReadUInt16();
			byte flags = reader.ReadByte();
			float suppliedSeed = reader.ReadSingle();

			if (!accepted || linger is < 1 or > 180 || elapsed > linger || flags > 1 || !float.IsFinite(suppliedSeed))
				return;

			targetRef = target;
			anchorWorld = anchor;
			startOffset = sOff;
			endOffset = eOff;
			timer = elapsed;
			lingerDuration = linger;
			isFinalCollectorPass = (flags & 1) != 0;
			seed = suppliedSeed;
			initialized = true;
			Projectile.Center = anchor;
			Projectile.timeLeft = Math.Max(1, linger - elapsed + 2);
		}

		private NPC ResolveTarget()
		{
			if (Main.netMode != NetmodeID.SinglePlayer)
				return targetRef.Resolve();

			if (TargetWhoAmI >= 0 && TargetWhoAmI < Main.maxNPCs)
			{
				NPC npc = Main.npc[TargetWhoAmI];
				if (IsValidTarget(npc))
					return npc;
			}
			return null;
		}

		private static bool IsValidTarget(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.life <= 0)
				return false;

			return npc.type == NPCID.TargetDummy || !npc.dontTakeDamage;
		}

		public override void AI()
		{
			if (Owner == null || !Owner.active)
			{
				Projectile.Kill();
				return;
			}

			if (WeepNet.Authority && !initialized)
			{
				NPC fallback = ResolveTarget();
				Vector2 fallbackCenter = fallback?.Center ?? Projectile.Center;
				anchorWorld = fallbackCenter;
				startOffset = new Vector2(-180f, -60f);
				endOffset = new Vector2(180f, 60f);
				seed = (Projectile.identity * 0.6180339887f) % 1f;
				if (seed < 0f) seed += 1f;
				initialized = true;
			}

			NPC target = ResolveTarget();
			if (target != null && target.active)
			{
				anchorWorld = target.Center;
				Projectile.Center = anchorWorld;
			}

			timer++;

			if (timer == 1)
				ExecuteStrikeAndAudio(ref target);

			if (!Main.dedServ && timer <= RunnerFrames)
				SpawnRunnerSparks();

			if (!Main.dedServ)
			{
				float lightFade = 1f - MathHelper.Clamp(timer / (float)Math.Max(1, lingerDuration), 0f, 1f);
				Lighting.AddLight(anchorWorld, new Vector3(0.65f, 0.22f, 1.15f) * lightFade * 0.55f);
			}

			if (timer >= lingerDuration)
				Projectile.Kill();
		}

		private void ExecuteStrikeAndAudio(ref NPC target)
		{
			float escalate = Escalate;
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(Owner.GetModPlayer<NaughtPlayer>(), 32, Projectile.Center, variant: (byte)Math.Clamp(escalate * 10f, 0, 255));
			else if (Main.netMode == NetmodeID.SinglePlayer)
				SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.05f + 0.16f * escalate, Volume = 0.55f }, Projectile.Center);

			if (!Main.dedServ)
			{
				Vector2 cutDir = (endOffset - startOffset).SafeNormalize(Vector2.UnitX);
				for (int i = 0; i < 6; i++)
				{
					Vector2 vel = cutDir * Main.rand.NextFloat(3.5f, 7.5f) * (i % 2 == 0 ? 1f : -1f) + Main.rand.NextVector2Circular(2f, 2f);
					Color col = i < 2 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
					WeepParticles.Spawn<VoidSparkPRT>(anchorWorld, vel, col, 0.88f);
				}
			}

			if (!WeepNet.Authority)
				return;

			if (target == null)
			{
				target = NaughtPlayer.FindHighestHpEnemy(Owner.MountedCenter, 1800f, ignoreMaxedKnots: false, ignoreInvulnerable: true);
				if (target != null)
				{
					TargetWhoAmI = target.whoAmI;
					targetRef = WeepNpcRef.Of(target.whoAmI);
					anchorWorld = target.Center;
					Projectile.Center = anchorWorld;
					Projectile.netUpdate = Main.netMode == NetmodeID.Server;
				}
			}

			if (target == null)
				return;

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer == null)
				return;

			Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			int hitDir = (endOffset.X - startOffset.X) >= 0f ? 1 : -1;

			int damageDone = naughtPlayer.StrikeNPC(
				target,
				Projectile.damage,
				hitDir,
				crit: null,
				knockBack: Projectile.knockBack,
				sourceProj: Projectile,
				isUltimate: false);

			if (damageDone > 0)
			{
				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(naughtPlayer, 23, target.Center);
				else if (!Main.dedServ)
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = 0.05f + 0.10f * escalate, Volume = 0.48f }, target.Center);
			}
		}
	}
}
