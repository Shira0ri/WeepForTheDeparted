using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
{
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

        // Launch burst when Clone 1 hands off to the moving collector projectile
        if (IsBeingCollected && collectPopTimer == 0)
        {
            int count = WeepOctoboltTuning.CloneLaunchSparkCount;
            for (int i = 0; i < count; i++)
            {
                float ang =
                    (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.24f, 0.24f);
                Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(4.2f, 8.2f);
                Color col =
                    i % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    CasterProjectile.Slot(Projectile),
                    Projectile.Center,
                    vel,
                    NaughtDomainAttackVisuals.Tint(col, DomainRed),
                    0.92f
                );
            }
            return;
        }

        PlayDispersionEffects(hasCrucible);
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
            if (
                p.active
                && CasterProjectile.Slot(p) == CasterProjectile.Slot(Projectile)
                && p.type == cloneType
                && p.timeLeft <= 2
                && p.ModProjectile is NaughtClone clone
                && clone.CycleId == CycleId
                && !clone.SuppressCycleOnKill
            )
            {
                count++;
                clone.SuppressCycleOnKill = true;
            }
        }
        return count;
    }

    private void PlayDispersionEffects(bool hasCrucible)
    {
        if (hasCrucible)
        {
            Color burstTint = CrucibleHasBurningTarget
                ? new Color(255, 55, 115)
                : new Color(195, 55, 255);
            WeepParticles
                .SpawnNaught<DimensionalExplosionPrt>(
                    CasterProjectile.Slot(Projectile),
                    Projectile.Center,
                    Vector2.Zero,
                    Color.White,
                    0.72f
                )
                ?.Configure(20, NaughtDomainAttackVisuals.Tint(burstTint, DomainRed));
        }

        // Ethereal Octobolt violet dispersion sparks (keep crimson petals strictly for SyncDissipating)
        int sparkCount = hasCrucible ? 12 : 8;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(
                hasCrucible ? 4.8f : 3.5f,
                hasCrucible ? 4.8f : 3.5f
            );
            Color col = Main.rand.NextBool()
                ? WeepOctoboltTuning.ElectricViolet
                : WeepOctoboltTuning.HotLavender;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                Projectile.Center,
                vel,
                NaughtDomainAttackVisuals.Tint(col, DomainRed),
                hasCrucible ? 0.95f : 0.85f
            );
        }

        if (SyncDissipating)
        {
            for (int p = 0; p < 9; p++)
            {
                Vector2 pVel = Main.rand.NextVector2Circular(3.6f, 3.6f) - Vector2.UnitY * 1.0f;
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    CasterProjectile.Slot(Projectile),
                    Projectile.Center,
                    pVel,
                    new Color(245, 30, 55, 220),
                    0.90f
                );
            }
        }
    }
}
