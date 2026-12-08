using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtClone : WeepProjectile
	{
		private void PruneInactiveMarionetteTethers()
		{
			for (int i = MarionetteTetherNPCs.Count - 1; i >= 0; i--)
			{
				int id = MarionetteTetherNPCs[i];
				if (id < 0 || id >= Main.maxNPCs || !Main.npc[id].active)
				{
					MarionetteTetherNPCs.RemoveAt(i);
				}
			}
		}

		private void RefreshMarionetteTethers()
		{
			MarionetteTetherNPCs.Clear();
			marionetteCandidateDistSq.Clear();
			marionetteSortedCandidates.Clear();

			float maxDistSq = MarionetteTetherRange * MarionetteTetherRange;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
					continue;

				bool isDummy = npc.type == NPCID.TargetDummy;
				if (npc.dontTakeDamage && !isDummy)
					continue;

				float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
				if (distSq >= maxDistSq)
					continue;

				NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(npc);
				if (anchor == null || !anchor.active)
					continue;

				if (anchor.dontTakeDamage && anchor.type != NPCID.TargetDummy)
					continue;

				if (!marionetteCandidateDistSq.TryGetValue(anchor.whoAmI, out float existingDistSq) || distSq < existingDistSq)
				{
					marionetteCandidateDistSq[anchor.whoAmI] = distSq;
				}
			}

			foreach (var kvp in marionetteCandidateDistSq)
			{
				marionetteSortedCandidates.Add((kvp.Key, kvp.Value));
			}

			marionetteSortedCandidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));

			int limit = Math.Min(MaxMarionetteTethersPerClone, marionetteSortedCandidates.Count);
			for (int i = 0; i < limit; i++)
			{
				MarionetteTetherNPCs.Add(marionetteSortedCandidates[i].AnchorId);
			}
		}

		public override void OnKill(int timeLeft)
		{
			bool hasCrucible = false;
			if (!SuppressCycleOnKill && Owner is { active: true, dead: false } && timeLeft <= 0)
			{
				var np = Owner.GetModPlayer<NaughtPlayer>();
				if (np != null)
				{
					hasCrucible = np.HasShadowCrucible;
					if (WeepNet.Authority)
					{
						int expiringCount = CountExpiringCycleClones();
						np.OnCloneCycleComplete(Projectile.Center, expiringCount, CycleId);
					}
				}
			}

			if (Main.dedServ)
				return;

			// Silent hand-off when Clone 1 launches as the moving collector projectile
			if (IsBeingCollected && collectPopTimer == 0)
			{
				for (int i = 0; i < 3; i++)
				{
					Vector2 vel = Main.rand.NextVector2Circular(2.8f, 2.8f);
					Color col = i == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
					WeepParticles.Spawn<VoidSparkPRT>(Projectile.Center, vel, col, 0.72f);
				}
				return;
			}

			if (hasCrucible)
			{
				Color burstTint = CrucibleHasBurningTarget ? new Color(255, 55, 115) : new Color(195, 55, 255);
				WeepParticles.Spawn<DimensionalExplosionPRT>(Projectile.Center, Vector2.Zero, Color.White, 0.72f)
					?.Configure(20, burstTint);
			}

			// Ethereal Octobolt violet dispersion sparks (keep crimson petals strictly for SyncDissipating)
			int sparkCount = hasCrucible ? 12 : 8;
			for (int i = 0; i < sparkCount; i++)
			{
				Vector2 vel = Main.rand.NextVector2Circular(hasCrucible ? 4.8f : 3.5f, hasCrucible ? 4.8f : 3.5f);
				Color col = Main.rand.NextBool() ? WeepOctoboltTuning.ElectricViolet : WeepOctoboltTuning.HotLavender;
				WeepParticles.Spawn<VoidSparkPRT>(Projectile.Center, vel, col, hasCrucible ? 0.95f : 0.85f);
			}

			if (SyncDissipating)
			{
				for (int p = 0; p < 9; p++)
				{
					Vector2 pVel = Main.rand.NextVector2Circular(3.6f, 3.6f) - Vector2.UnitY * 1.0f;
					WeepParticles.Spawn<CrimsonPetalPRT>(Projectile.Center, pVel, new Color(245, 30, 55, 220), 0.90f);
				}
			}
		}

		private int CountExpiringCycleClones()
		{
			int count = 1; // Count this clone even if active is clearing during OnKill
			int cloneType = Projectile.type;
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				if (i == Projectile.whoAmI)
					continue;

				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == CasterProjectile.Slot(Projectile) && p.type == cloneType && p.timeLeft <= 2
					&& p.ModProjectile is NaughtClone clone && clone.CycleId == CycleId && !clone.SuppressCycleOnKill)
				{
					count++;
				}
			}
			return count;
		}

		public void PerformMirrorRainblade(int slashStage, Vector2 dir, float damageScale = 1f)
		{
			var naughtPlayer = Owner?.GetModPlayer<NaughtPlayer>();
			if (!WeepNet.Authority || Owner == null || !Owner.active || naughtPlayer == null || !naughtPlayer.HasSynchronizedExecution)
				return;

			int damage = Math.Max(1, naughtPlayer.GetNaughtAbilityDamage(WeepBalance.Active.SyncMirrorRainbladeMult * damageScale));
			Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(naughtPlayer, 14, Projectile.Center, variant: (byte)slashStage);
			else if (!Main.dedServ)
				SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.75f }, Projectile.Center);

			if (Main.myPlayer == Owner.whoAmI)
			{
				bool facingRight = dir.X >= 0f;
				float slashAngle = slashStage switch
				{
					0 => facingRight ? -0.35f : MathHelper.Pi + 0.35f,
					1 => facingRight ? 0.35f : MathHelper.Pi - 0.35f,
					_ => facingRight ? 0.05f : MathHelper.Pi - 0.05f
				};
				int flipDir = (slashStage == 1) ? (facingRight ? -1 : 1) : (facingRight ? 1 : -1);

				Vector3 colHot = new Vector3(1.0f, 0.94f, 0.98f);
				Vector3 colBright = slashStage == 2 ? new Vector3(0.95f, 0.14f, 0.32f) : new Vector3(0.84f, 0.18f, 0.98f);
				Vector3 colDeep = new Vector3(0.46f, 0.04f, 0.58f);
				Vector3 colDark = new Vector3(0.10f, 0.01f, 0.14f);

				var slash = NaughtSlashVisual.SpawnSlashArc(
					Projectile.GetSource_FromThis(),
					Projectile.Center + slashAngle.ToRotationVector2() * 32f,
					slashAngle,
					175f,
					MathHelper.ToRadians(155f),
					flipDir,
					18,
					colHot,
					colBright,
					colDeep,
					colDark,
					damage: 0,
					knockback: 0f,
					parentWhoAmI: -1,
					owner: Owner.whoAmI);

				if (slash != null)
				{
					slash.AnchorToOwner = false;
					slash.VisualOnly = true;
					slash.Projectile.friendly = false;
				}
			}

			int hitDir = Math.Sign(dir.X);
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (npc.active && !npc.friendly && (!npc.dontTakeDamage || npc.type == NPCID.TargetDummy) && Vector2.Distance(Projectile.Center, npc.Center) < 220f)
				{
					naughtPlayer.StrikeNPC(npc, damage, hitDir, crit: null, knockBack: 4f, sourceProj: Projectile, isUltimate: true);
				}
			}
		}

		public void PerformSheathingCrossSlash(NPC target, Vector2? fallbackCenter = null, float damageScale = 1f, bool emitRuptureFlash = false)
		{
			var naughtPlayer = Owner?.GetModPlayer<NaughtPlayer>();
			if (!WeepNet.Authority || Owner == null || !Owner.active || naughtPlayer == null || !naughtPlayer.HasSynchronizedExecution)
				return;

			bool hasLiveTarget = target is { active: true, life: > 0 };
			if (!hasLiveTarget && !fallbackCenter.HasValue)
				return;

			Vector2 centerPos = hasLiveTarget ? target.Center : fallbackCenter.Value;
			Vector2 dashDir = (centerPos - Projectile.Center).SafeNormalize(new Vector2(Owner.direction, 0f));

			float halfSize = hasLiveTarget ? MathF.Max(target.width, target.height) * 0.5f : 24f;
			float exitOffset = MathHelper.Clamp(halfSize + 56f, 64f, 240f);

			syncCrossSlashStart = Projectile.Center;
			syncCrossSlashTargetCenter = centerPos;
			syncCrossSlashEnd = centerPos + dashDir * exitOffset;
			Projectile.Center = syncCrossSlashEnd;

			syncCrossSlashTimer = SyncCrossSlashDuration;
			syncEmitRuptureFlash = emitRuptureFlash;
			syncShaderSeed = (Projectile.whoAmI % 17) * 0.19f;

			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(naughtPlayer, 15, centerPos);
			else if (!Main.dedServ)
				SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = 0.1f, Volume = 0.95f }, centerPos);

			if (hasLiveTarget && (!target.dontTakeDamage || target.type == NPCID.TargetDummy))
			{
				int damage = Math.Max(1, naughtPlayer.GetNaughtAbilityDamage(WeepBalance.Active.SyncCrossSlashMult * damageScale));
				Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
				naughtPlayer.StrikeNPC(target, damage, Math.Sign(dashDir.X), crit: true, knockBack: 8f, sourceProj: Projectile, isUltimate: true);
			}

			for (int p = 0; !Main.dedServ && p < 6; p++)
			{
				WeepParticles.Spawn<CrimsonPetalPRT>(centerPos, Main.rand.NextVector2Circular(4f, 4f), new Color(238, 26, 56), 0.90f);
			}

			// Cleanly dissipate participating clone into crimson petals without double-dipping OnCloneCycleComplete
			SuppressCycleOnKill = true;
			SyncDissipating = true;
			syncDissipateTimer = 0;
			Projectile.timeLeft = SyncDissipateDuration;
			Projectile.netUpdate = Main.netMode == NetmodeID.Server;
		}
	}
}
