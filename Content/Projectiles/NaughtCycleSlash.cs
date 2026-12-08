using System.IO;
using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	/// <summary>
	/// Localized Onikiri-style orbital crimson slash anchored directly onto an auto-targeted enemy
	/// on Shadow Clone cycle completion. Uses ShaderLoader.SlashShader (OniCrimsonSlash.fxc)
	/// without screen-wide lines, camera punches, screen flashes, or domain darkening.
	/// </summary>
	public partial class NaughtCycleSlash : WeepProjectile
	{
		public const int Lifetime = 28;
		private const int SweepFrames = 5;
		private const int ErodeStart = 9;
		private const int ErodeFrames = 15;
		private const float ColorShiftDelay = 8f;
		private const float ColorShiftFrames = 13f;

		public override string Texture => "WeepForTheDeparted/Content/Projectiles/SlashBrush01";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		public int TargetWhoAmI
		{
			get => (int)Projectile.ai[0];
			set => Projectile.ai[0] = value;
		}

		public float RollAngle => Projectile.ai[1];
		public float FlipSign => Projectile.ai[2] < 0f ? -1f : 1f;
		public float Escalate => MathHelper.Clamp(MathF.Abs(Projectile.ai[2]) - 0.01f, 0f, 1f);

		private bool initialized;
		private int timer;
		private float seed;
		private float arcSpan;
		private float baseHalfX;
		private float baseHalfY;
		private float thick;
		private Vector2 localJitter;

		private static float EaseOutCubic(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			return 1f - MathF.Pow(1f - x, 3f);
		}

		private static float EaseOutBack(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			const float c1 = 1.70158f;
			const float c3 = c1 + 1f;
			float xm = x - 1f;
			return 1f + c3 * xm * xm * xm + c1 * xm * xm;
		}

		private static float SmoothStep01(float x)
		{
			x = MathHelper.Clamp(x, 0f, 1f);
			return x * x * (3f - 2f * x);
		}

		public static NaughtCycleSlash Spawn(
			IEntitySource source,
			NPC target,
			float rollAngle,
			int flip,
			float escalate,
			int damage,
			float knockBack,
			int owner,
			int critChance = 0)
		{
			if (target == null || !target.active)
				return null;

			float packedAi2 = (flip < 0 ? -1f : 1f) * (0.01f + MathHelper.Clamp(escalate, 0f, 1f));
			int idx = CasterProjectile.Spawn(
				source,
				target.Center,
				Vector2.Zero,
				ModContent.ProjectileType<NaughtCycleSlash>(),
				Math.Max(1, damage),
				knockBack,
				owner,
				target.whoAmI,
				MathHelper.WrapAngle(rollAngle),
				packedAi2);

			if (idx >= 0 && idx < Main.maxProjectiles)
			{
				Projectile proj = Main.projectile[idx];
				if (critChance > 0)
				{
					proj.CritChance = critChance;
				}
				return proj.ModProjectile as NaughtCycleSlash;
			}

			return null;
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
			Projectile.timeLeft = Lifetime + 2;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = -1;
		}

		public override bool? CanDamage() => false;

		public override bool ShouldUpdatePosition() => false;

		private void Initialize(NPC target)
		{
			initialized = true;
			seed = (Projectile.identity * 0.6180339887f) % 1f;
			if (seed < 0f) seed += 1f;

			float targetSize = target != null ? Math.Max(target.width, target.height) : 64f;
			float escalate = Escalate;
			baseHalfX = MathHelper.Clamp(targetSize * 0.90f, 115f, 195f) * (1f + 0.14f * escalate);

			// Tilted elliptical foreshortening matching Onikiri's OniFinaleRing
			float squash = 0.32f + 0.24f * ((seed * 7.13f) % 1f);
			baseHalfY = baseHalfX * squash;
			arcSpan = 4.85f + 0.65f * ((seed * 3.71f) % 1f);
			thick = 0.30f + 0.06f * escalate;
			localJitter = new Vector2(MathF.Cos(seed * 41.3f), MathF.Sin(seed * 27.9f)) * 10f;
		}

		private WeepNpcRef targetRef;

		internal override void WriteState(BinaryWriter writer)
		{
			targetRef.Write(writer);
			writer.Write((ushort)timer);
			writer.Write(seed);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			WeepNpcRef target = WeepNpcRef.Read(reader);
			ushort elapsed = reader.ReadUInt16();
			float suppliedSeed = reader.ReadSingle();
			if (!accepted || elapsed > Lifetime || !float.IsFinite(suppliedSeed))
				return;

			targetRef = target;
			timer = elapsed;
			seed = suppliedSeed;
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

			if (npc.type == NPCID.TargetDummy)
				return true;

			return !npc.dontTakeDamage;
		}

		public override void AI()
		{
			if (Owner == null || !Owner.active)
			{
				Projectile.Kill();
				return;
			}

			if (WeepNet.Authority && !initialized)
				targetRef = WeepNpcRef.Of(TargetWhoAmI);
			NPC target = ResolveTarget();

			if (!initialized)
			{
				Initialize(target);
				if (target != null)
				{
					Projectile.Center = target.Center + localJitter;
				}
			}

			timer++;

			if (timer == 1)
			{
				ExecuteStrikeAndInitialAudio(ref target);
			}

			// Keep localized ring anchored onto target while alive
			if (target != null && target.active)
			{
				Projectile.Center = target.Center + localJitter;
			}

			if (!Main.dedServ && timer <= SweepFrames + 1)
			{
				SpawnSweepSparks();
			}

			float lightFade = 1f - MathHelper.Clamp(timer / (float)Lifetime, 0f, 1f);
			Vector3 lightCol = Vector3.Lerp(new Vector3(0.55f, 0.14f, 0.95f), new Vector3(0.85f, 0.28f, 1.25f), Escalate);
			if (!Main.dedServ)
				Lighting.AddLight(Projectile.Center, lightCol * lightFade * 0.65f);

			if (timer >= Lifetime)
			{
				Projectile.Kill();
			}
		}

		private void ExecuteStrikeAndInitialAudio(ref NPC target)
		{
			float escalate = Escalate;
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(Owner.GetModPlayer<NaughtPlayer>(), 32, Projectile.Center, variant: (byte)Math.Clamp(escalate * 10f, 0, 255));
			else if (Main.netMode == NetmodeID.SinglePlayer)
				SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.05f + 0.14f * escalate, Volume = 0.55f }, Projectile.Center);

			if (!WeepNet.Authority)
				return;

			if (target == null)
			{
				target = NaughtPlayer.FindHighestHpEnemy(Owner.MountedCenter, 1800f, ignoreMaxedKnots: false, ignoreInvulnerable: true);
				if (target != null)
				{
					TargetWhoAmI = target.whoAmI;
					targetRef = WeepNpcRef.Of(target.whoAmI);
					Projectile.netUpdate = Main.netMode == NetmodeID.Server;
					Projectile.Center = target.Center + localJitter;
				}
			}

			if (target == null)
				return;

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer == null)
				return;

			Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			int hitDir = target.Center.X >= Owner.MountedCenter.X ? 1 : -1;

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
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f + 0.10f * escalate, Volume = 0.50f }, target.Center);

				if (!Main.dedServ)
				{
					for (int i = 0; i < 6; i++)
					{
						Vector2 vel = Main.rand.NextVector2Circular(5f, 5f);
						Color col = Main.rand.NextBool() ? new Color(175, 55, 255) : new Color(220, 110, 255);
						WeepParticles.Spawn<VoidSparkPRT>(target.Center, vel, col, 0.85f);
					}
				}
			}
		}
	}
}
