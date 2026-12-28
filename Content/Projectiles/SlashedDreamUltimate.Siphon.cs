using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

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

        if (!Main.dedServ && Owner != null)
        {
            UltimateVfxPresenter.SpawnDepartedSiphonTrails(
                CasterProjectile.Slot(Projectile),
                sourceCenter,
                Owner.MountedCenter,
                knotsDetonated
            );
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

            if (actualHeal > 0)
            {
                UltimateVfxPresenter.SpawnSiphonHealFeedback(
                    CasterProjectile.Slot(Projectile),
                    naughtPlayer.Player.Center,
                    naughtPlayer.Player.MountedCenter
                );
            }
        }
    }
}
