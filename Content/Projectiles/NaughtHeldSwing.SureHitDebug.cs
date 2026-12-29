using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    internal void DrawSureHitDebug(SpriteBatch spriteBatch)
    {
        if (
            Main.dedServ
            || Owner is not { active: true, dead: false } owner
            || owner.whoAmI != Main.myPlayer
            || !WeepClientConfig.Instance.ShowSureHitDebug
        )
            return;

        for (int i = 0; i < ActiveSlashes.Count; i++)
        {
            ActiveSlash slash = ActiveSlashes[i];
            if (slash.Beat != 3)
                continue;

            float localTick = ComboAge - slash.BirthAge;
            if (localTick < 0f || localTick >= slash.Def.Life)
                continue;

            bool inDomain =
                slash.DomainRed
                || owner.GetModPlayer<NaughtPlayer>().IsTargetInAnyDomainForE4(owner.MountedCenter);
            bool checking = NaughtSureHitDebugRenderer.IsSureHitDebugChecking(
                slash.LastSureHitCheckAge,
                ComboAge
            );
            NaughtSureHitDebugRenderer.DrawSureHitDebugRail(
                spriteBatch,
                owner.Center,
                slash.Aim,
                inDomain,
                checking
            );
            DrawSureHitTargets(spriteBatch, owner, slash, inDomain);
        }
    }

    private static void DrawSureHitTargets(
        SpriteBatch spriteBatch,
        Player owner,
        ActiveSlash slash,
        bool inDomain
    )
    {
        float maxRange = inDomain ? WeepBalance.SureHitDomainRangePx : WeepBalance.SureHitRangePx;
        float maxRangeSq = maxRange * maxRange;
        Rectangle viewport = NaughtSureHitDebugRenderer.ComputeDebugViewport();

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (
                !NaughtSureHitEvaluator.IsSureHitCandidate(npc)
                || !NaughtSureHitDebugRenderer.IsNearbyAndVisible(
                    npc,
                    owner.Center,
                    maxRangeSq,
                    viewport
                )
            )
                continue;

            bool alreadyHit = slash.SureHitTargets.Contains(npc.whoAmI);
            bool isRailExecution = false;
            bool accepted =
                !alreadyHit
                && NaughtSureHitEvaluator.IsSureHitTarget(
                    owner.Center,
                    npc,
                    alreadyHit: false,
                    slash.Beat,
                    inDomain,
                    slash.Aim.ToRotationVector2(),
                    out _,
                    out isRailExecution
                );
            NaughtSureHitDebugRenderer.DrawSureHitDebugTarget(
                spriteBatch,
                npc.Hitbox,
                alreadyHit,
                accepted,
                isRailExecution
            );
        }
    }
}
