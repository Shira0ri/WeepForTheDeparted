using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	/// <summary>
	/// Boss-scale Octobolt Black-Hole Cross-Rift finale projectile:
	/// world-anchored at detonation, deals full finale damage to the primary target +
	/// Blast AoE splash on tick 1, then hangs suspended as a shattered purple Nihility rift.
	/// </summary>
	public partial class OctoboltCrossRift : WeepProjectile
	{
		private static readonly HashSet<int> splashAnchorsScratch = new(16);

		public override string Texture => "ChrysosLib/Assets/Textures/NoiseSoft01";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		private WeepNpcRef targetRef;
		private byte tier = 1;
		private float riftRadius = 135f;
		private int splashDamage;
		private float tiltAngle;
		private float seed;
		private int timer;
		private bool initialized;
		private float domainBlend;
		private bool domainBlendInitialized;
		private bool clientDetonated;

		internal int CurrentTimer => timer;
		internal float VisualHalfSize => WeepOctoboltTuning.RiftVisualHalfSizes[Math.Clamp(tier - 1, 0, 2)];
		internal float DomainBlend => domainBlend;
		internal float PortalBackgroundFactor => 1f - domainBlend;
		internal bool IsAnyVisualVisible => initialized && timer > 0 && timer < WeepOctoboltTuning.RiftLifetime;
		internal bool IsPortalVisible => initialized && timer >= WeepOctoboltTuning.RiftPortalStartTick && timer < WeepOctoboltTuning.RiftLifetime;

		public static OctoboltCrossRift Spawn(
			IEntitySource source,
			NPC target,
			Vector2 fallbackCenter,
			byte tier,
			float riftRadius,
			int primaryDamage,
			int splashDamage,
			float knockBack,
			int owner,
			int critChance = 0)
		{
			Vector2 pos = target != null && target.active ? target.Center : fallbackCenter;
			int idx = CasterProjectile.Spawn(
				source,
				pos,
				Vector2.Zero,
				ModContent.ProjectileType<OctoboltCrossRift>(),
				Math.Max(1, primaryDamage),
				knockBack,
				owner);

			if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is OctoboltCrossRift rift)
			{
				Projectile proj = Main.projectile[idx];
				if (critChance > 0)
					proj.CritChance = critChance;

				rift.Configure(target, tier, riftRadius, splashDamage);
				if (Main.netMode == NetmodeID.Server)
					proj.netUpdate = true;
				return rift;
			}

			return null;
		}

		private void Configure(NPC target, byte riftTier, float radius, int splash)
		{
			initialized = true;
			targetRef = target != null ? WeepNpcRef.Of(target.whoAmI) : new WeepNpcRef(ushort.MaxValue, 0);
			tier = (byte)Math.Clamp((int)riftTier, 1, 3);
			riftRadius = Math.Clamp(radius, 80f, 600f);
			splashDamage = Math.Max(0, splash);
			seed = (Projectile.identity * 0.6180339887f) % 1f;
			if (seed < 0f) seed += 1f;
			tiltAngle = (seed - 0.5f) * 0.24f;
		}

		public override void SetDefaults()
		{
			Projectile.width = 48;
			Projectile.height = 48;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.timeLeft = WeepOctoboltTuning.RiftLifetime + 2;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = -1;
		}

		public override bool? CanDamage() => false;
		public override bool ShouldUpdatePosition() => false;

		internal override void WriteState(BinaryWriter writer)
		{
			targetRef.Write(writer);
			writer.Write(tier);
			writer.Write(riftRadius);
			writer.Write(splashDamage);
			writer.Write(tiltAngle);
			writer.Write(seed);
			writer.Write((ushort)timer);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			WeepNpcRef tRef = WeepNpcRef.Read(reader);
			byte t = reader.ReadByte();
			float rad = reader.ReadSingle();
			int splash = reader.ReadInt32();
			float tilt = reader.ReadSingle();
			float s = reader.ReadSingle();
			ushort elapsed = reader.ReadUInt16();

			if (!accepted || t is < 1 or > 3 || !float.IsFinite(rad) || rad <= 0f || rad > 800f
				|| splash < 0 || !float.IsFinite(tilt) || !float.IsFinite(s) || elapsed > WeepOctoboltTuning.RiftLifetime)
				return;

			targetRef = tRef;
			tier = t;
			riftRadius = rad;
			splashDamage = splash;
			tiltAngle = tilt;
			seed = s;
			timer = elapsed;
			initialized = true;
			Projectile.timeLeft = Math.Max(1, WeepOctoboltTuning.RiftLifetime - elapsed + 2);
		}

		public override void AI()
		{
			if (Owner == null || !Owner.active)
			{
				Projectile.Kill();
				return;
			}

			if (!initialized)
			{
				if (!WeepNet.Authority)
					return;
				Configure(null, 1, WeepBalance.Active.OctoboltRiftRadiiPx[0], Math.Max(1, Projectile.damage / 2));
			}

			// World-anchored at detonation point: never glue Projectile.Center to a moving NPC.
			timer++;

			if (timer == 1)
				Detonate(targetRef.Resolve());
			else if (!Main.dedServ && !clientDetonated && timer <= WeepOctoboltTuning.RiftImpactTicks)
				TriggerClientDetonationFx();

			if (!Main.dedServ)
			{
				UpdateDomainBlend();
				UpdateAmbientLightAndEmbers();
			}

			if (timer >= WeepOctoboltTuning.RiftLifetime)
				Projectile.Kill();
		}

		private void UpdateDomainBlend()
		{
			bool inDomain = NihilityDomainSystem.IsDomainActive
				&& NihilityDomainSystem.DomainIntensity > 0.02f
				&& NihilityDomainSystem.IsPositionInActiveDomain(Projectile.Center);
			float targetBlend = inDomain ? MathHelper.Clamp(NihilityDomainSystem.DomainIntensity, 0f, 1f) : 0f;

			if (!domainBlendInitialized)
			{
				domainBlend = targetBlend;
				domainBlendInitialized = true;
				return;
			}

			domainBlend = MathHelper.Lerp(domainBlend, targetBlend, WeepOctoboltTuning.RiftDomainFadeRate);
			if (MathF.Abs(domainBlend - targetBlend) < 0.005f)
				domainBlend = targetBlend;
		}

		private void UpdateAmbientLightAndEmbers()
		{
			float collapseT = MathHelper.Clamp(
				(timer - WeepOctoboltTuning.RiftCollapseStartTick) / (float)Math.Max(1, WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseStartTick),
				0f, 1f);
			float lightEnv = MathHelper.Clamp(timer / 10f, 0.25f, 1f) * (1f - collapseT * collapseT);
			Lighting.AddLight(Projectile.Center, new Vector3(0.86f, 0.36f, 1.48f) * lightEnv * (0.85f + 0.18f * tier));

			float halfSize = VisualHalfSize;

			// Gentle inward-drifting void embers during hold
			if (timer >= 10 && timer < WeepOctoboltTuning.RiftCollapseStartTick)
			{
				int cadence = tier >= 2 ? 2 : 3;
				if (timer % cadence == 0)
				{
					int count = tier >= 3 ? 2 : 1;
					for (int i = 0; i < count; i++)
					{
						float ang = Main.rand.NextFloat(MathHelper.TwoPi);
						float dist = halfSize * Main.rand.NextFloat(0.56f, 1.04f);
						Vector2 dir = ang.ToRotationVector2();
						Vector2 tangent = new(-dir.Y, dir.X);
						Vector2 spawnPos = Projectile.Center + dir * dist;
						Vector2 vel = -dir * Main.rand.NextFloat(1.4f, 2.8f) + tangent * Main.rand.NextFloat(-0.9f, 0.9f);
						Color col = Main.rand.NextBool(3) ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
						WeepParticles.Spawn<VoidSparkPRT>(spawnPos, vel, col, Main.rand.NextFloat(0.45f, 0.78f))
							?.Configure(Main.rand.Next(24, 38), col, 0.85f);
					}
				}
			}
			// Gravity-implosion suction sparks pulling violently into the singularity
			else if (timer >= WeepOctoboltTuning.RiftCollapseStartTick && timer <= WeepOctoboltTuning.RiftCollapseGlintStartTick + 6 && timer % 2 == 0)
			{
				for (int i = 0; i < 2; i++)
				{
					float ang = Main.rand.NextFloat(MathHelper.TwoPi);
					float dist = halfSize * Main.rand.NextFloat(0.42f, 0.88f) * (1f - collapseT * 0.55f);
					Vector2 dir = ang.ToRotationVector2();
					Vector2 spawnPos = Projectile.Center + dir * dist;
					Vector2 vel = -dir * Main.rand.NextFloat(6.5f, 12.5f);
					Color col = i == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
					WeepParticles.Spawn<VoidSparkPRT>(spawnPos, vel, col, Main.rand.NextFloat(0.65f, 1.05f))
						?.Configure(Main.rand.Next(10, 16), col, 1.25f);
				}
			}
		}

		private void Detonate(NPC primary)
		{
			NaughtPlayer naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (Main.netMode == NetmodeID.Server && naughtPlayer != null)
				DomainNet.SendCue(naughtPlayer, 34, Projectile.Center, variant: tier);
			else if (Main.netMode == NetmodeID.SinglePlayer)
				SlashedDreamUltimate.PlayNetworkCue(34, Projectile.Center, tier);

			if (!Main.dedServ && !clientDetonated)
				TriggerClientDetonationFx();

			if (!WeepNet.Authority || naughtPlayer == null)
				return;

			Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			splashAnchorsScratch.Clear();

			if (primary != null && IsValidRiftTarget(primary))
			{
				NPC primaryAnchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(primary);
				if (primaryAnchor != null)
					splashAnchorsScratch.Add(primaryAnchor.whoAmI);
				splashAnchorsScratch.Add(primary.whoAmI);

				int hitDir = primary.Center.X >= Owner.MountedCenter.X ? 1 : -1;
				naughtPlayer.StrikeNPC(primary, Projectile.damage, hitDir, crit: null,
					knockBack: Projectile.knockBack, sourceProj: Projectile, isUltimate: false);
			}

			if (splashDamage <= 0)
				return;

			float radiusSq = riftRadius * riftRadius;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!IsValidRiftTarget(npc))
					continue;

				Vector2 closest = Vector2.Clamp(Projectile.Center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
				if (Vector2.DistanceSquared(Projectile.Center, closest) > radiusSq)
					continue;

				NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(npc);
				int anchorId = anchor != null ? anchor.whoAmI : npc.whoAmI;
				if (!splashAnchorsScratch.Add(anchorId))
					continue;

				int splashDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
				naughtPlayer.StrikeNPC(npc, splashDamage, splashDir, crit: null,
					knockBack: Projectile.knockBack * 0.6f, sourceProj: Projectile, isUltimate: false);
			}
		}

		private void TriggerClientDetonationFx()
		{
			clientDetonated = true;
			if (Main.LocalPlayer != null && Main.LocalPlayer.TryGetModPlayer<NaughtPlayer>(out var localNaught))
			{
				localNaught.AddOctoboltCameraPunch(Projectile.Center, WeepOctoboltTuning.RiftCameraPunches[Math.Clamp(tier - 1, 0, 2)]);
				if (Owner != null && Owner.whoAmI == Main.myPlayer)
					localNaught.TriggerOctoboltImpactVignette();
			}

			int sparkCount = 16 + tier * 8;
			for (int i = 0; i < sparkCount; i++)
			{
				float ang = MathHelper.TwoPi * i / sparkCount + Main.rand.NextFloat(-0.12f, 0.12f);
				Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(6.0f, 15.5f);
				Color col = i % 3 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
				WeepParticles.Spawn<VoidSparkPRT>(Projectile.Center, vel, col, Main.rand.NextFloat(0.95f, 1.45f));
			}
		}

		private static bool IsValidRiftTarget(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5 || npc.life <= 0)
				return false;

			return npc.type == NPCID.TargetDummy || !npc.dontTakeDamage;
		}
	}
}
