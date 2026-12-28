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
            bool checking = NaughtSureHitEvaluator.IsSureHitDebugChecking(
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
        Rectangle viewport = NaughtSureHitEvaluator.ComputeDebugViewport();

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (
                !NaughtSureHitEvaluator.IsSureHitCandidate(npc)
                || !NaughtSureHitEvaluator.IsNearbyAndVisible(
                    npc,
                    owner.Center,
                    maxRangeSq,
                    viewport
                )
            )
                continue;

            Color color = NaughtSureHitEvaluator.ResolveSureHitDebugColor(
                owner.Center,
                npc,
                slash.SureHitTargets.Contains(npc.whoAmI),
                slash.Beat,
                slash.Aim,
                inDomain
            );
            NaughtSureHitDebugRenderer.DrawNpcHitbox(spriteBatch, npc.Hitbox, color);
        }
    }
}
