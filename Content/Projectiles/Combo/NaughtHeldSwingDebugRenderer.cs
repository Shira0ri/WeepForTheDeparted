using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class NaughtHeldSwingDebugRenderer
{
    internal static void DrawSureHitDebug(
        SpriteBatch sb,
        Player? owner,
        List<NaughtHeldSwingActiveSlash> activeSlashes,
        float comboAge,
        bool ownerInDomain
    )
    {
        if (
            Main.dedServ
            || owner is not { active: true, dead: false } liveOwner
            || liveOwner.whoAmI != Main.myPlayer
            || !WeepClientConfig.Instance.ShowSureHitDebug
        )
            return;

        for (int i = 0; i < activeSlashes.Count; i++)
        {
            NaughtHeldSwingActiveSlash slash = activeSlashes[i];
            if (slash.Beat != 3)
                continue;

            float localTick = comboAge - slash.BirthAge;
            if (localTick < 0f || localTick >= slash.Def.Life)
                continue;

            bool inDomain = slash.DomainRed || ownerInDomain;
            bool checking = NaughtSureHitDebugRenderer.IsSureHitDebugChecking(
                slash.LastSureHitCheckAge,
                comboAge
            );
            NaughtSureHitDebugRenderer.DrawSureHitDebugRail(
                sb,
                liveOwner.Center,
                slash.Aim,
                inDomain,
                checking
            );
            DrawSureHitTargets(sb, liveOwner, slash, inDomain);
        }
    }

    private static void DrawSureHitTargets(
        SpriteBatch spriteBatch,
        Player owner,
        NaughtHeldSwingActiveSlash slash,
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
