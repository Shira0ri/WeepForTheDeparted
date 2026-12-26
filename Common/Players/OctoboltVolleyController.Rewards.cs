using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

internal sealed partial class OctoboltVolleyController
{
    private void ComputeCycleMetrics(
        int tier,
        int cloneCount,
        out int baseCuts,
        out int bonusCuts,
        out float baseCutMult,
        out float bonusCutMult,
        out float finaleMult,
        out NaughtBalanceProfile profile
    )
    {
        profile = WeepBalance.Active;
        float unit = NaughtPlayer.HasEidolon5
            ? profile.E5CycleSlashDamageMult
            : profile.CycleSlashDamageMult;
        float baseTotalMult = (tier >= 3 ? 4f : tier) * unit;
        baseCuts = tier;
        baseCutMult = (0.30f * baseTotalMult) / baseCuts;
        bonusCutMult = unit;
        finaleMult = 0.70f * baseTotalMult * profile.OctoboltRiftBurstMult;
        bonusCuts =
            (NaughtPlayer.HasEidolon6 ? 1 : 0)
            + (
                owner.HasNamelessDecoy
                    ? Math.Min(cloneCount, profile.NamelessDecoyBonusSlashCap)
                    : 0
            );
    }

    private void PopulateVolleyParameters(
        int tier,
        uint cycleId,
        int startDelay,
        int baseCuts,
        int bonusCuts,
        float baseCutMult,
        float bonusCutMult,
        float finaleMult,
        NaughtBalanceProfile profile,
        NPC? target,
        Vector2 rewardOrigin,
        bool deferRewards
    )
    {
        cycleVolley.Tier = (byte)tier;
        cycleVolley.CycleId = cycleId;
        cycleVolley.StartDelay = Math.Max(0, startDelay);
        cycleVolley.BaseCutsRemaining = baseCuts;
        cycleVolley.BonusCutsRemaining = bonusCuts;
        cycleVolley.Cooldown = 0;
        cycleVolley.LegIndex = 0;
        cycleVolley.LaunchCloneSlot = -1;
        cycleVolley.LaunchedFirstClone = false;
        cycleVolley.PendingAbsorbSlot = -1;
        cycleVolley.PendingAbsorbTimer = 0;
        // Defer target lock until startDelay expires so final-dash hits are included.
        cycleVolley.TargetRef = WeepNpcRef.Of(startDelay > 0 ? -1 : (target?.whoAmI ?? -1));
        cycleVolley.FallbackTargetCenter = target?.Center ?? rewardOrigin;
        cycleVolley.RewardOrigin = rewardOrigin;
        cycleVolley.BaseCutDamage = Math.Max(1, owner.GetNaughtDashDamage(baseCutMult));
        cycleVolley.BonusCutDamage = Math.Max(1, owner.GetNaughtDashDamage(bonusCutMult));
        cycleVolley.FinalePrimaryDamage = Math.Max(1, owner.GetNaughtDashDamage(finaleMult));
        cycleVolley.FinaleSplashDamage = Math.Max(
            1,
            (int)MathF.Round(cycleVolley.FinalePrimaryDamage * profile.OctoboltRiftSplashRatio)
        );
        cycleVolley.FinaleRadius = profile.OctoboltRiftRadiiPx[tier - 1];
        cycleVolley.PendingFinale = true;
        cycleVolley.PendingCycleRewards = deferRewards;
    }

    private void GrantDeferredCycleRewards()
    {
        if (!cycleVolley.PendingCycleRewards)
            return;

        cycleVolley.PendingCycleRewards = false;
        if (cycleVolley.CycleId != 0)
            lastConsumedCycleId = cycleVolley.CycleId;

        Vector2 origin =
            cycleVolley.RewardOrigin != Vector2.Zero
                ? cycleVolley.RewardOrigin
                : Player.MountedCenter;
        GrantCycleRewards(origin);
    }

    private void GrantCycleRewards(Vector2 origin)
    {
        owner.AddSlashedDream(1);

        NPC? knotTarget = NaughtPlayer.FindHighestHpEnemy(origin, 1800f, ignoreMaxedKnots: true);
        if (knotTarget != null)
        {
            int knotStacks = 1 + (owner.HasNamelessDecoy ? 1 : 0);
            CrimsonKnotGlobalNpc.AddKnot(knotTarget, knotStacks, owner);
            WeepCueRouter.EmitTransferBeam(owner, origin, knotTarget);
        }

        if (Main.netMode == NetmodeID.Server)
            WeepCueRouter.Emit(owner, WeepCueId.OctoboltCycleReward, origin);
        else
            NaughtPlayer.PlayOctoboltCycleRewardSoundClient(origin);

        if (owner.HasShadowCrucible)
            CrimsonKnotGlobalNpc.DetonateShadowCrucibles(owner);
    }
}
