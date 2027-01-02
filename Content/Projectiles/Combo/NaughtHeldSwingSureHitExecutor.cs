using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class NaughtHeldSwingSureHitExecutor
{
    private static readonly Dictionary<int, int> nonRailCandidatesScratch = new();
    private static readonly List<NPC> railStruckTargetsScratch = new();

    internal interface IHost
    {
        bool IsExecutingSureHit { get; set; }

        int GetRailKnotStacks(NPC target);

        void OnSureHitApplied(
            NaughtHeldSwingActiveSlash slash,
            NPC target,
            NPC.HitInfo hit,
            int damageDone
        );

        void OnRailExecutionHit(NPC target, int damageDone);

        void OnRailExecutionBatchCompleted(IReadOnlyList<NPC> struckTargets);

        void TriggerMiniCut(NPC target, float cutAngle, int durationTicks);

        void TriggerRailBand(NPC target, Vector2 originWorld, Vector2 aimDir, bool inDomain);
    }

    internal readonly record struct Context(
        Projectile Projectile,
        Player Owner,
        float ComboAge,
        float SpeedMult,
        int BeatDamage,
        bool InDomain,
        bool IsAuthority,
        bool IsLocalOwner
    );

    internal static void Execute(NaughtHeldSwingActiveSlash slash, in Context ctx, IHost host)
    {
        slash.LastSureHitCheckAge = ctx.ComboAge;
        if (!ctx.InDomain && slash.Beat != 3)
            return;

        Vector2 aimDir = slash.Aim.ToRotationVector2();
        if (ctx.IsLocalOwner && !ctx.InDomain && !slash.SureHitJuiceTriggered)
        {
            slash.SureHitJuiceTriggered = true;
            NaughtHeldSwingVfx.TriggerSureHitSwingJuice(ctx.Owner.Center, aimDir);
        }

        int beatDamage = ctx.IsAuthority ? ctx.BeatDamage : 0;
        var targets = ProcessSureHitTargets(slash, in ctx, host, beatDamage, aimDir);
        if (targets.HasRailExecution && ctx.IsLocalOwner && !slash.RailExecutionJuiceTriggered)
        {
            slash.RailExecutionJuiceTriggered = true;
            NaughtHeldSwingVfx.TriggerRailExecutionJuice(targets.RailHitPos, aimDir);
        }
    }

    private static (bool HasRailExecution, Vector2 RailHitPos) ProcessSureHitTargets(
        NaughtHeldSwingActiveSlash slash,
        in Context ctx,
        IHost host,
        int beatDamage,
        Vector2 aimDir
    )
    {
        int hitCount = 0;
        bool hasRailExecution = false;
        Vector2 railHitPos = ctx.Owner.Center;

        nonRailCandidatesScratch.Clear();
        railStruckTargetsScratch.Clear();
        try
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (
                    !NaughtSureHitEvaluator.IsSureHitTarget(
                        ctx.Owner.Center,
                        npc,
                        slash.SureHitTargets.Contains(npc.whoAmI),
                        slash.Beat,
                        ctx.InDomain,
                        aimDir,
                        out bool isRailExecution
                    )
                )
                    continue;

                if (isRailExecution)
                {
                    int damageDone = ExecuteResolvedSureHit(
                        slash,
                        in ctx,
                        host,
                        npc,
                        beatDamage,
                        hitCount++,
                        isRailExecution: true
                    );
                    if (ctx.IsAuthority && damageDone > 0)
                        railStruckTargetsScratch.Add(npc);
                    if (!hasRailExecution)
                    {
                        hasRailExecution = true;
                        railHitPos = npc.Center;
                    }
                    continue;
                }

                // Off-rail Domain sure-hit: deduplicate shared-HP worms independently of railgun hits,
                // preferring the anchor/head when eligible and off-rail.
                int anchorWhoAmI = ResolveAnchorWhoAmI(npc);
                if (slash.SureHitNonRailAnchors.Contains(anchorWhoAmI))
                    continue;

                if (
                    !nonRailCandidatesScratch.ContainsKey(anchorWhoAmI)
                    || npc.whoAmI == anchorWhoAmI
                )
                    nonRailCandidatesScratch[anchorWhoAmI] = npc.whoAmI;
            }

            if (ctx.IsAuthority && railStruckTargetsScratch.Count > 0)
                host.OnRailExecutionBatchCompleted(railStruckTargetsScratch);

            foreach (var entry in nonRailCandidatesScratch)
            {
                NPC npc = Main.npc[entry.Value];
                if (npc == null || !npc.active || !slash.SureHitNonRailAnchors.Add(entry.Key))
                    continue;

                ExecuteResolvedSureHit(
                    slash,
                    in ctx,
                    host,
                    npc,
                    beatDamage,
                    hitCount++,
                    isRailExecution: false
                );
            }
        }
        finally
        {
            nonRailCandidatesScratch.Clear();
            railStruckTargetsScratch.Clear();
        }

        return (hasRailExecution, railHitPos);
    }

    private static int ExecuteResolvedSureHit(
        NaughtHeldSwingActiveSlash slash,
        in Context ctx,
        IHost host,
        NPC npc,
        int beatDamage,
        int targetIndex,
        bool isRailExecution
    )
    {
        if (ctx.IsAuthority)
            return ApplySureHitStrike(
                slash,
                in ctx,
                host,
                npc,
                beatDamage,
                targetIndex,
                isRailExecution
            );

        slash.SureHitTargets.Add(npc.whoAmI);
        return 0;
    }

    internal static int ResolveAnchorWhoAmI(NPC target) =>
        (CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target).whoAmI;

    internal static bool HasArcHitForAnchor(NaughtHeldSwingActiveSlash slash, NPC target)
    {
        if (slash.ArcHitTargets.Contains(target.whoAmI))
            return true;
        if (slash.ArcHitTargets.Count == 0)
            return false;

        int targetAnchor = ResolveAnchorWhoAmI(target);
        foreach (int arcWhoAmI in slash.ArcHitTargets)
        {
            if ((uint)arcWhoAmI >= Main.maxNPCs)
                continue;
            NPC arcNpc = Main.npc[arcWhoAmI];
            if (arcNpc != null && arcNpc.active && ResolveAnchorWhoAmI(arcNpc) == targetAnchor)
                return true;
        }
        return false;
    }

    private static int ApplySureHitStrike(
        NaughtHeldSwingActiveSlash slash,
        in Context ctx,
        IHost host,
        NPC npc,
        int beatDamage,
        int targetIndex,
        bool isRailExecution
    )
    {
        Projectile projectile = ctx.Projectile;
        Player owner = ctx.Owner;
        bool isDoubleHitEcho = !isRailExecution && HasArcHitForAnchor(slash, npc);
        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;
        NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(projectile.DamageType, hitDir);
        modifiers.ArmorPenetration +=
            owner.GetTotalArmorPenetration(projectile.DamageType) + projectile.ArmorPenetration;
        int damageDone;
        host.IsExecutingSureHit = true;
        try
        {
            ProjectileLoader.ModifyHitNPC(projectile, npc, ref modifiers);
            PlayerLoader.ModifyHitNPCWithProj(owner, projectile, npc, ref modifiers);
            NPCLoader.ModifyHitByProjectile(npc, projectile, ref modifiers);

            if (isRailExecution)
                ApplyRailExecutionModifiers(host, npc, ref modifiers);
            if (isDoubleHitEcho)
                modifiers.FinalDamage *= WeepBalance.SureHitDoubleHitMult;

            bool crit = Main.rand.Next(100) < projectile.CritChance;
            var hit = modifiers.ToHitInfo(
                beatDamage,
                crit,
                projectile.knockBack,
                damageVariation: true,
                owner.luck
            );

            if (Main.netMode == NetmodeID.Server)
                npc.PlayerInteraction(owner.whoAmI);
            damageDone = npc.StrikeNPC(hit);
            if (damageDone > 0)
                owner.addDPS(damageDone);

            ProjectileLoader.OnHitNPC(projectile, npc, hit, damageDone);
            NPCLoader.OnHitByProjectile(npc, projectile, hit, damageDone);
            PlayerLoader.OnHitNPCWithProj(owner, projectile, npc, hit, damageDone);
            host.OnSureHitApplied(slash, npc, hit, damageDone);
            NotifyRailExecutionIfApplicable(host, npc, damageDone, isRailExecution);

            SendSureHitStrikeToClients(npc, hit);
        }
        finally
        {
            host.IsExecutingSureHit = false;
        }

        DispatchPostStrikeVisual(slash, in ctx, host, npc, targetIndex, isRailExecution);
        return damageDone;
    }

    internal static void NotifyRailExecutionIfApplicable(
        IHost host,
        NPC npc,
        int damageDone,
        bool isRailExecution
    )
    {
        if (isRailExecution && damageDone > 0)
            host.OnRailExecutionHit(npc, damageDone);
    }

    internal static void DispatchPostStrikeVisual(
        NaughtHeldSwingActiveSlash slash,
        in Context ctx,
        IHost host,
        NPC npc,
        int targetIndex,
        bool isRailExecution
    )
    {
        if (isRailExecution)
        {
            host.TriggerRailBand(
                npc,
                ctx.Owner.Center,
                slash.Aim.ToRotationVector2(),
                ctx.InDomain
            );
            return;
        }

        NaughtSureHitEvaluator.ComputeMiniCutParams(
            slash.Beat,
            slash.Aim,
            ctx.SpeedMult,
            targetIndex,
            out float cutAngle,
            out int miniCutDuration
        );
        host.TriggerMiniCut(npc, cutAngle, miniCutDuration);
    }

    internal static void ApplyRailExecutionModifiers(
        IHost host,
        NPC npc,
        ref NPC.HitModifiers modifiers
    )
    {
        modifiers.ScalingArmorPenetration += WeepBalance.SureHitRailDefPen;
        int knotStacks = host.GetRailKnotStacks(npc);
        if (knotStacks >= 0)
            modifiers.FinalDamage *= 1f + knotStacks * WeepBalance.SureHitRailKnotBonusPerStack;
    }

    private static void SendSureHitStrikeToClients(NPC npc, NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(npc, in hit);
    }
}
