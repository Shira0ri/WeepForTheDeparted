using System.IO;
using System;
using InnoVault;
using InnoVault.PRT;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public class NaughtDash : WeepProjectile
	{
		public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		internal const int DashDuration = 7;
		private Vector2 startPos;
		private Vector2 targetPos;
		private Vector2 dashDir;
		private bool initialized = false;
		private bool fleetingStepTriggeredThisDash = false;

		public override void SetDefaults()
		{
			Projectile.width = 32;
			Projectile.height = 32;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.timeLeft = DashDuration;
		}

		public override bool? CanDamage() => false;

		internal override void WriteState(BinaryWriter writer)
		{
			writer.WriteVector(startPos);
			writer.WriteVector(targetPos);
			writer.Write((byte)Math.Clamp(DashDuration - Projectile.timeLeft, 0, DashDuration));
			writer.Write((byte)(fleetingStepTriggeredThisDash ? 1 : 0));
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			Vector2 start = reader.ReadFiniteVector(), end = reader.ReadFiniteVector();
			byte elapsed = reader.ReadByte(), flags = reader.ReadByte();
			if (!accepted || elapsed > DashDuration || flags > 1)
				return;

			startPos = start;
			targetPos = end;
			dashDir = (end - start).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX));
			fleetingStepTriggeredThisDash = flags == 1;
			initialized = true;
			if (Owner is { } owner && owner.whoAmI == Main.myPlayer)
				owner.GetModPlayer<NaughtPlayer>().ConfirmDashController();
		}

		public override bool ShouldUpdatePosition() => false;

		public override void OnKill(int timeLeft)
		{
			if (initialized && timeLeft <= 0 && Main.netMode != NetmodeID.SinglePlayer && Owner is { active: true, dead: false } player)
			{
				player.position = targetPos;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
			}
		}

		internal static (Vector2 Direction, Vector2 End) FindPath(Player player, Vector2 aim)
		{
			Vector2 offset = aim - player.MountedCenter;
			Vector2 direction = offset.SafeNormalize(Vector2.UnitX * player.direction);
			Vector2 start = player.position;
			Vector2 end = start;
			var profile = WeepBalance.Active;
			float reach = MathHelper.Clamp(offset.Length(), profile.DashMinDistPx, profile.DashMaxDistPx);
			for (float distance = 16f; distance <= reach; distance += 12f)
			{
				Vector2 sample = start + direction * distance;
				Vector2 step = direction * 0.1f;
				if (Collision.TileCollision(sample, step, player.width, player.height, true, true) != step)
					return (direction, start + direction * Math.Max(0f, distance - 12f));
				end = sample;
			}
			return (direction, end);
		}

		public override void AI()
		{
			if (Owner == null || !Owner.active || Owner.dead)
			{
				Projectile.Kill();
				return;
			}

			if (!initialized)
			{
				if (!WeepNet.Authority)
					return;
				initialized = true;
				startPos = Owner.position;

				var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
				(dashDir, targetPos) = FindPath(Owner, naughtPlayer.AimWorld);
				Owner.direction = dashDir.X >= 0 ? 1 : -1;
				var profile = WeepBalance.Active;


				// 1. Leave the decoy clone at the dash origin!
				if (WeepNet.Authority)
				{
					int cloneType = ModContent.ProjectileType<NaughtClone>();
					int existingRemaining = -1;
					int maxClones = naughtPlayer.HasShadowMarionette
						? NaughtClone.MaxMarionetteClones
						: profile.BasekitMaxClones;
					var activeClones = new System.Collections.Generic.List<NaughtClone>(8);

					for (int i = 0; i < Main.maxProjectiles; i++)
					{
						Projectile p = Main.projectile[i];
						if (p.active && CasterProjectile.Slot(p) == Owner.whoAmI && p.type == cloneType && p.ModProjectile is NaughtClone existingClone)
						{
							if (naughtPlayer.HasShadowMarionette)
							{
								activeClones.Add(existingClone);
							}
							else if (!existingClone.SyncDissipating)
							{
								// Account for Main.projectile update order so slot reuse never causes a 1-tick expiry desync
								int rem = p.timeLeft - (i > Projectile.whoAmI ? 1 : 0);
								if (rem > 0)
								{
									if (existingRemaining < 0)
									{
										existingRemaining = rem;
									}
									activeClones.Add(existingClone);
								}
							}
						}
					}

					if (activeClones.Count >= maxClones)
					{
						activeClones.Sort(static (a, b) =>
						{
							int seqCmp = a.SpawnSequence.CompareTo(b.SpawnSequence);
							return seqCmp != 0 ? seqCmp : a.Projectile.whoAmI.CompareTo(b.Projectile.whoAmI);
						});

						int toRemove = activeClones.Count - maxClones + 1;
						for (int r = 0; r < toRemove; r++)
						{
							activeClones[r].SuppressCycleOnKill = true;
							activeClones[r].Projectile.Kill();
						}
					}

					int cloneIdx = CasterProjectile.Spawn(
						Projectile.GetSource_FromThis(),
						Owner.position,
						Vector2.Zero,
						cloneType,
						0,
						0f,
						Owner.whoAmI
					);

					if (cloneIdx >= 0 && cloneIdx < Main.maxProjectiles && Main.projectile[cloneIdx].ModProjectile is NaughtClone clone)
					{
						if (naughtPlayer.HasShadowMarionette)
						{
							clone.IsMarionetteIndefinite = true;
							clone.Projectile.timeLeft = NaughtClone.DefaultLifetime;
						}
						else
						{
							int syncTime = existingRemaining > 0
								? existingRemaining + (cloneIdx > Projectile.whoAmI ? 1 : 0)
								: NaughtClone.DefaultLifetime;
							clone.Projectile.timeLeft = Math.Max(1, syncTime);
						}

						clone.SpawnSequence = naughtPlayer.AllocateCloneSequence();
						clone.CycleId = existingRemaining > 0 && activeClones.Count > 0 ? activeClones[^1].CycleId : clone.SpawnSequence;
						clone.CapturePose(Owner);
					}

					// 2. Spawn the OniKamui flowing spatial ribbon trail!
					int trailIdx = CasterProjectile.Spawn(
						Projectile.GetSource_FromThis(),
						(startPos + targetPos) * 0.5f,
						Vector2.Zero,
						ModContent.ProjectileType<NaughtDashTrail>(),
						0,
						0f,
						Owner.whoAmI
					);

					if (trailIdx >= 0 && trailIdx < Main.maxProjectiles && Main.projectile[trailIdx].ModProjectile is NaughtDashTrail trail)
					{
						Vector2 pStart = startPos + new Vector2(Owner.width * 0.5f, Owner.height * 0.5f);
						Vector2 pEnd = targetPos + new Vector2(Owner.width * 0.5f, Owner.height * 0.5f);
						trail.InitTrail(pStart, pEnd);
					}
				}

				// 3. Play Onikiri's katana sprint audio!
				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(naughtPlayer, 20, Owner.Center);
				else if (!Main.dedServ)
					SoundEngine.PlaySound(WeepSound.KatanaSprint with { Volume = 0.85f, Pitch = 0.05f }, Owner.MountedCenter);

				// Set dash cooldown from active balance profile scaled by Soul mobility charms
				float cdMult = naughtPlayer.HasMirageWeft
					? profile.MirageWeftDashCdMult
					: (naughtPlayer.HasFleetingStep ? profile.FleetingStepDashCdMult : 1f);
				naughtPlayer.DashCooldown = Math.Max(1, (int)MathF.Round(profile.DashCooldownTicks * cdMult));

				if (WeepNet.Authority)
				{
					// Mirage Weft: Maintain a single active thread controller while clones persist
					if (naughtPlayer.HasMirageWeft && !HasActiveMirageWeftThread(Owner.whoAmI))
					{
						int threadDmg = naughtPlayer.GetNaughtDamage(profile.MirageWeftDamageMult);
						int threadIdx = CasterProjectile.Spawn(
							Projectile.GetSource_FromThis(),
							Owner.Center,
							Vector2.Zero,
							ModContent.ProjectileType<MirageWeftThread>(),
							threadDmg,
							0f,
							Owner.whoAmI);
						if (threadIdx >= 0 && threadIdx < Main.maxProjectiles)
						{
							Main.projectile[threadIdx].CritChance = naughtPlayer.GetNaughtCritChance();
						}
					}

					// Fleeting Petal Step: Dashing through enemies restores +1 Slashed Dream & activates global hostile projectile slowdown
					TryTriggerFleetingStep(naughtPlayer, checkSweptPath: true);
				}
			}

			// Evasion & invulnerability during flash step (capped linger so total i-frames match active balance profile)
			Owner.immune = true;
			Owner.immuneTime = Math.Max(Owner.immuneTime, WeepBalance.Active.DashLingerIFrames);
			Owner.immuneNoBlink = true;

			// Smooth interpolation from start to destination using InnoVault easing
			float progress = 1f - (Projectile.timeLeft / (float)DashDuration);
			float ease = VaultUtils.EaseInOutQuad(progress);
			Owner.direction = dashDir.X < 0f ? -1 : 1;
			Owner.position = Vector2.Lerp(startPos, targetPos, ease);
			Owner.velocity = dashDir * 3f;

			// Catch moving bosses or worm segments that enter the player's path mid-dash
			if (!fleetingStepTriggeredThisDash)
			{
				TryTriggerFleetingStep(Owner.GetModPlayer<NaughtPlayer>(), checkSweptPath: false);
			}

			// Ambient PRT void sparks along dash path
			if (!Main.dedServ && Main.rand.NextBool(2))
			{
				Vector2 sparkVel = -dashDir * Main.rand.NextFloat(2f, 5f) + Main.rand.NextVector2Circular(2f, 2f);
				Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
				PRTLoader.NewParticle<VoidSparkPRT>(Owner.MountedCenter, sparkVel, sCol, 0.85f);
			}

			Projectile.Center = Owner.MountedCenter;
		}

		private static bool IsFleetingStepTarget(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
				return false;

			return !npc.dontTakeDamage
				|| CrimsonKnotGlobalNPC.IsBossTarget(npc)
				|| npc.type == NPCID.TargetDummy;
		}

		private void TryTriggerFleetingStep(NaughtPlayer naughtPlayer, bool checkSweptPath)
		{
			if (naughtPlayer == null || !WeepNet.Authority || !naughtPlayer.HasFleetingStep)
				return;

			if (fleetingStepTriggeredThisDash || naughtPlayer.FleetingStepDreamCooldown > 0)
				return;

			Vector2 halfSize = Owner.Size * 0.5f;
			Vector2 startCenter = startPos + halfSize;
			Vector2 endCenter = targetPos + halfSize;
			float sweepWidth = Math.Max(Owner.width, Owner.height);

			Rectangle currentHitbox = Owner.Hitbox;
			Rectangle startHitbox = new Rectangle((int)startPos.X, (int)startPos.Y, Owner.width, Owner.height);
			Rectangle endHitbox = new Rectangle((int)targetPos.X, (int)targetPos.Y, Owner.width, Owner.height);

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!IsFleetingStepTarget(npc))
					continue;

				bool hit;
				if (checkSweptPath)
				{
					float collisionPoint = 0f;
					hit = startHitbox.Intersects(npc.Hitbox)
						|| endHitbox.Intersects(npc.Hitbox)
						|| (startCenter != endCenter && Collision.CheckAABBvLineCollision(
							npc.Hitbox.TopLeft(), npc.Hitbox.Size(), startCenter, endCenter, sweepWidth, ref collisionPoint));
				}
				else
				{
					hit = currentHitbox.Intersects(npc.Hitbox);
				}

				if (!hit)
					continue;

				var profile = WeepBalance.Active;
				fleetingStepTriggeredThisDash = true;
				naughtPlayer.AddSlashedDream(1);
				naughtPlayer.FleetingStepDreamCooldown = profile.FleetingStepCooldownTicks;
				naughtPlayer.FleetingStepSlowTimer = profile.FleetingStepSlowTicks;
				Common.GlobalProjectiles.FleetingStepSystem.WindowStarted();

				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(naughtPlayer, 19, Owner.Center);
				else if (!Main.dedServ)
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.7f }, Owner.MountedCenter);

				if (!Main.dedServ)
				{
					Vector2 burstCenter = checkSweptPath ? Vector2.Lerp(startCenter, endCenter, 0.5f) : Owner.MountedCenter;
					for (int p = 0; p < 12; p++)
					{
						Vector2 pVel = Main.rand.NextVector2Circular(4.5f, 4.5f);
						Color pCol = Main.rand.NextBool() ? new Color(238, 26, 56, 230) : new Color(185, 45, 255, 220);
						PRTLoader.NewParticle<CrimsonPetalPRT>(burstCenter + Main.rand.NextVector2Circular(16f, 16f), pVel, pCol, 0.8f);
					}
					for (int s = 0; s < 8; s++)
					{
						Vector2 sVel = Main.rand.NextVector2Circular(5.5f, 5.5f);
						Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
						PRTLoader.NewParticle<VoidSparkPRT>(Owner.MountedCenter, sVel, sCol, 0.9f);
					}
				}

				break;
			}
		}

		private static bool HasActiveMirageWeftThread(int ownerWhoAmI)
		{
			int threadType = ModContent.ProjectileType<MirageWeftThread>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == ownerWhoAmI && p.type == threadType)
					return true;
			}
			return false;
		}

		public override bool PreDraw(ref Color lightColor) => false;
	}
}
