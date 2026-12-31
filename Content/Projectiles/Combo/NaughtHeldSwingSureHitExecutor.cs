using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class NaughtHeldSwingSureHitExecutor
{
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

        void TriggerMiniCut(NPC target, float cutAngle, int durationTicks);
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

            if (ctx.IsAuthority)
            {
                ApplySureHitStrike(slash, in ctx, host, npc, beatDamage, hitCount, isRailExecution);
            }
            else
            {
                slash.SureHitTargets.Add(npc.whoAmI);
            }

            if (isRailExecution && !hasRailExecution)
            {
                hasRailExecution = true;
                railHitPos = npc.Center;
            }

            hitCount++;
        }

        return (hasRailExecution, railHitPos);
    }

    private static void ApplySureHitStrike(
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
        bool isDoubleHitEcho = !isRailExecution && slash.ArcHitTargets.Contains(npc.whoAmI);
        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;
        NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(projectile.DamageType, hitDir);
        modifiers.ArmorPenetration +=
            owner.GetTotalArmorPenetration(projectile.DamageType) + projectile.ArmorPenetration;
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

            bool crit = isRailExecution || Main.rand.Next(100) < projectile.CritChance;
            var hit = modifiers.ToHitInfo(
                beatDamage,
                crit,
                projectile.knockBack,
                damageVariation: true,
                owner.luck
            );

            if (Main.netMode == NetmodeID.Server)
                npc.PlayerInteraction(owner.whoAmI);
            int damageDone = npc.StrikeNPC(hit);
            if (damageDone > 0)
                owner.addDPS(damageDone);

            ProjectileLoader.OnHitNPC(projectile, npc, hit, damageDone);
            NPCLoader.OnHitByProjectile(npc, projectile, hit, damageDone);
            PlayerLoader.OnHitNPCWithProj(owner, projectile, npc, hit, damageDone);
            host.OnSureHitApplied(slash, npc, hit, damageDone);

            SendSureHitStrikeToClients(npc, hit);
        }
        finally
        {
            host.IsExecutingSureHit = false;
        }

        NaughtSureHitEvaluator.ComputeMiniCutParams(
            slash.Beat,
            slash.Aim,
            ctx.SpeedMult,
            targetIndex,
            isRailExecution,
            out float cutAngle,
            out int miniCutDuration
        );
        host.TriggerMiniCut(npc, cutAngle, miniCutDuration);
    }

    private static void ApplyRailExecutionModifiers(
        IHost host,
        NPC npc,
        ref NPC.HitModifiers modifiers
    )
    {
        modifiers.SetCrit();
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
