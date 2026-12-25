using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void TryTriggerDepartedSiphon(
        NaughtPlayer naughtPlayer,
        Vector2 sourceCenter,
        int knotsDetonated
    )
    {
        if (naughtPlayer == null || !naughtPlayer.HasDepartedSiphon || knotsDetonated <= 0)
            return;

        if (!Main.dedServ)
        {
            EmitDepartedSiphonTrails(sourceCenter, knotsDetonated);
        }

        int cappedKnots = Math.Min(MaxSiphonKnotsPerUlt, totalKnotsDetonatedInUlt);
        int targetTotalHeal = (int)
            MathF.Round(
                naughtPlayer.Player.statLifeMax2
                    * (cappedKnots * WeepBalance.Active.SiphonHealPerKnot)
            );
        int healNow = targetTotalHeal - siphonHealedHpInUlt;
        if (healNow > 0)
        {
            siphonHealedHpInUlt += healNow;
            int before = naughtPlayer.Player.statLife;
            int actualHeal;
            if (Main.netMode == NetmodeID.Server)
            {
                naughtPlayer.Player.statLife = Math.Min(
                    naughtPlayer.Player.statLifeMax2,
                    before + healNow
                );
                actualHeal = naughtPlayer.Player.statLife - before;
                if (actualHeal > 0)
                    naughtPlayer.SendVitals(2, actualHeal);
            }
            else
            {
                naughtPlayer.Player.Heal(healNow);
                actualHeal = naughtPlayer.Player.statLife - before;
            }

            if (actualHeal > 0 && !Main.dedServ)
            {
                SoundEngine.PlaySound(
                    SoundID.Item4 with
                    {
                        Pitch = 0.55f,
                        Volume = 0.55f,
                    },
                    naughtPlayer.Player.Center
                );
                for (int i = 0; i < 6; i++)
                {
                    Vector2 burstVel = Main.rand.NextVector2Circular(3.2f, 3.2f);
                    WeepParticles.SpawnNaught<VoidSparkPrt>(
                        CasterProjectile.Slot(Projectile),
                        naughtPlayer.Player.MountedCenter + Main.rand.NextVector2Circular(8f, 12f),
                        burstVel,
                        new Color(255, 110, 145),
                        0.75f
                    );
                }
            }
        }
    }

    private void EmitDepartedSiphonTrails(Vector2 sourceCenter, int knotsDetonated)
    {
        if (Owner == null)
            return;

        int trailCount = Math.Clamp(knotsDetonated * 3, 4, 14);
        Vector2 toOwner = Owner.MountedCenter - sourceCenter;
        float dist = toOwner.Length();
        Vector2 dir = dist > 1f ? toOwner / dist : Vector2.Zero;
        for (int i = 0; i < trailCount; i++)
        {
            float t = Main.rand.NextFloat(0.05f, 0.85f);
            Vector2 pos =
                Vector2.Lerp(sourceCenter, Owner.MountedCenter, t)
                + Main.rand.NextVector2Circular(14f, 14f);
            Vector2 vel =
                dir * Main.rand.NextFloat(5f, 10f) + Main.rand.NextVector2Circular(1.5f, 1.5f);
            Color col = i % 3 == 0 ? new Color(255, 95, 130) : new Color(235, 25, 65);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                pos,
                vel,
                col,
                Main.rand.NextFloat(0.65f, 1.05f)
            );
        }

        for (int p = 0; p < Math.Min(knotsDetonated + 1, 5); p++)
        {
            Vector2 pVel =
                dir * Main.rand.NextFloat(3.5f, 7f) + Main.rand.NextVector2Circular(2f, 2f);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                CasterProjectile.Slot(Projectile),
                sourceCenter + Main.rand.NextVector2Circular(16f, 16f),
                pVel,
                new Color(245, 35, 75, 230),
                Main.rand.NextFloat(0.65f, 0.95f)
            );
        }
    }
}
