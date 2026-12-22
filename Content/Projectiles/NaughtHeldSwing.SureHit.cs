using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private const float SureHitRangeSq = WeepBalance.SureHitRangePx * WeepBalance.SureHitRangePx;
    private const float SureHitDomainRangeSq =
        WeepBalance.SureHitDomainRangePx * WeepBalance.SureHitDomainRangePx;
    private const float SureHitPointBlankGraceSq =
        WeepBalance.SureHitPointBlankGracePx * WeepBalance.SureHitPointBlankGracePx;

    private void ExecuteSureHit(ActiveSlash slash)
    {
        if (Owner is not { } owner)
            return;

        bool isLocalOwner = !Main.dedServ && owner.whoAmI == Main.myPlayer;
        if (!WeepNet.Authority && !isLocalOwner)
            return;

        slash.LastSureHitCheckAge = ComboAge;
        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        bool inDomain =
            slash.DomainRed || naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter);
        ExecuteSureHit(owner, slash, inDomain, isLocalOwner);
    }

    private void ExecuteSureHit(Player owner, ActiveSlash slash, bool inDomain, bool isLocalOwner)
    {
        if (!inDomain && slash.Beat != 3)
            return;

        Vector2 aimDir = slash.Aim.ToRotationVector2();
        TriggerSureHitSwingStart(owner, slash, inDomain, isLocalOwner, aimDir);

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        int beatDamage = WeepNet.Authority ? ResolveBeatDamage(naughtPlayer, slash) : 0;
        var targets = ProcessSureHitTargets(owner, slash, inDomain, beatDamage, aimDir);
        TriggerSureHitCompletion(slash, isLocalOwner, inDomain, targets, aimDir);
    }

    private (
        int HitCount,
        bool HasRailExecution,
        Vector2 RailHitPos,
        Vector2 PrimaryHitPos
    ) ProcessSureHitTargets(
        Player owner,
        ActiveSlash slash,
        bool inDomain,
        int beatDamage,
        Vector2 aimDir
    )
    {
        int hitCount = 0;
        bool hasPrimary = false;
        bool primaryIsBoss = false;
        float primaryDistSq = float.MaxValue;
        Vector2 primaryHitPos = owner.Center;
        bool hasRailExecution = false;
        Vector2 railHitPos = owner.Center;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (
                !IsSureHitTarget(
                    owner,
                    npc,
                    slash,
                    inDomain,
                    aimDir,
                    out float distSq,
                    out bool isRailExecution
                )
            )
                continue;

            if (WeepNet.Authority)
                ApplySureHitStrike(owner, slash, npc, beatDamage, hitCount, isRailExecution);

            if (isRailExecution && !hasRailExecution)
            {
                hasRailExecution = true;
                railHitPos = npc.Center;
            }

            bool isBetterPrimary =
                !hasPrimary
                || (npc.boss && !primaryIsBoss)
                || (npc.boss == primaryIsBoss && distSq < primaryDistSq);
            if (isBetterPrimary)
            {
                hasPrimary = true;
                primaryIsBoss = npc.boss;
                primaryDistSq = distSq;
                primaryHitPos = npc.Center;
            }

            hitCount++;
        }

        return (hitCount, hasRailExecution, railHitPos, primaryHitPos);
    }

    private static void TriggerSureHitCompletion(
        ActiveSlash slash,
        bool isLocalOwner,
        bool inDomain,
        (int HitCount, bool HasRailExecution, Vector2 RailHitPos, Vector2 PrimaryHitPos) targets,
        Vector2 aimDir
    )
    {
        if (targets.HasRailExecution && isLocalOwner && !slash.RailExecutionJuiceTriggered)
        {
            slash.RailExecutionJuiceTriggered = true;
            TriggerRailExecutionJuice(targets.RailHitPos, aimDir);
        }
        else if (targets.HitCount > 0 && isLocalOwner && !inDomain)
        {
            TriggerSureHitJuice(targets.PrimaryHitPos, aimDir);
        }
    }

    private static void TriggerSureHitSwingStart(
        Player owner,
        ActiveSlash slash,
        bool inDomain,
        bool isLocalOwner,
        Vector2 aimDir
    )
    {
        if (!isLocalOwner || inDomain || slash.SureHitJuiceTriggered)
            return;

        slash.SureHitJuiceTriggered = true;
        TriggerSureHitSwingJuice(owner.Center, aimDir);
    }

    private static bool IsSureHitTarget(
        Player owner,
        NPC npc,
        ActiveSlash slash,
        bool inDomain,
        Vector2 aimDir,
        out float distSq,
        out bool isRailExecution
    )
    {
        distSq = float.MaxValue;
        isRailExecution = false;
        if (!IsSureHitCandidate(npc))
            return false;

        if (slash.HitTargets.Contains(npc.whoAmI))
            return false;

        float maxRangeSq = inDomain ? SureHitDomainRangeSq : SureHitRangeSq;
        Vector2 targetPoint = npc.Hitbox.ClosestPointInRect(owner.Center);
        Vector2 delta = targetPoint - owner.Center;
        distSq = delta.LengthSquared();
        if (distSq > maxRangeSq)
            return false;

        if (inDomain)
        {
            if (slash.Beat == 3)
            {
                isRailExecution =
                    distSq <= SureHitPointBlankGraceSq
                    || Beat3HitGeometry.IsTargetInPrecisionRail(
                        owner.Center,
                        aimDir,
                        npc.Hitbox,
                        WeepBalance.SureHitRailHalfWidthPx,
                        WeepBalance.SureHitDomainRangePx
                    );
            }

            return true;
        }

        if (!Collision.CanHitLine(owner.Center, 1, 1, targetPoint, 1, 1))
            return false;

        isRailExecution = true;
        return distSq <= SureHitPointBlankGraceSq
            || Beat3HitGeometry.IsTargetInPrecisionRail(
                owner.Center,
                aimDir,
                npc.Hitbox,
                WeepBalance.SureHitRailHalfWidthPx,
                WeepBalance.SureHitRangePx
            );
    }

    private static bool IsSureHitCandidate(NPC npc)
    {
        bool isDummy = npc.type == NPCID.TargetDummy;
        return npc.active
            && !npc.friendly
            && !npc.dontTakeDamage
            && npc.lifeMax > 5
            && (!npc.immortal || isDummy);
    }

    internal bool IsExecutingSureHit { get; private set; }

    private void ApplySureHitStrike(
        Player owner,
        ActiveSlash slash,
        NPC npc,
        int beatDamage,
        int targetIndex,
        bool isRailExecution
    )
    {
        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;
        NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(Projectile.DamageType, hitDir);
        modifiers.ArmorPenetration +=
            owner.GetTotalArmorPenetration(Projectile.DamageType) + Projectile.ArmorPenetration;
        IsExecutingSureHit = true;
        try
        {
            ProjectileLoader.ModifyHitNPC(Projectile, npc, ref modifiers);
            PlayerLoader.ModifyHitNPCWithProj(owner, Projectile, npc, ref modifiers);
            NPCLoader.ModifyHitByProjectile(npc, Projectile, ref modifiers);

            if (isRailExecution)
                ApplyRailExecutionModifiers(npc, ref modifiers);

            bool crit = isRailExecution || Main.rand.Next(100) < Projectile.CritChance;
            var hit = modifiers.ToHitInfo(
                beatDamage,
                crit,
                Projectile.knockBack,
                damageVariation: true,
                owner.luck
            );

            Projectile.localNPCImmunity[npc.whoAmI] = Projectile.localNPCHitCooldown;
            if (Main.netMode == NetmodeID.Server)
                npc.PlayerInteraction(owner.whoAmI);
            int damageDone = npc.StrikeNPC(hit);

            NPCLoader.OnHitByProjectile(npc, Projectile, hit, damageDone);
            bool previousDispatch = CritFeedbackSystem.DispatchingWeepHit;
            CritFeedbackSystem.DispatchingWeepHit = Main.dedServ;
            try
            {
                PlayerLoader.OnHitNPCWithProj(owner, Projectile, npc, hit, damageDone);
            }
            finally
            {
                CritFeedbackSystem.DispatchingWeepHit = previousDispatch;
            }
            HandleBeatStrikeOnHit(slash, npc, hit, damageDone);
            ProjectileLoader.OnHitNPC(Projectile, npc, hit, damageDone);

            SendSureHitStrikeToClients(owner, npc, hit, damageDone);
        }
        finally
        {
            IsExecutingSureHit = false;
        }

        TriggerSureHitMiniCut(owner, slash, npc, targetIndex, isRailExecution);
    }

    private static void ApplyRailExecutionModifiers(NPC npc, ref NPC.HitModifiers modifiers)
    {
        modifiers.SetCrit();
        modifiers.ScalingArmorPenetration += WeepBalance.SureHitRailDefPen;
        NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc);
        if (anchor?.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData) != true)
            return;

        int knotStacks = Math.Clamp(
            knotData.CrimsonKnotStacks,
            0,
            CrimsonKnotGlobalNpc.MaxKnotStacks
        );
        modifiers.FinalDamage *= 1f + knotStacks * WeepBalance.SureHitRailKnotBonusPerStack;
    }

    private static void SendSureHitStrikeToClients(
        Player owner,
        NPC npc,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            if (damageDone > 0 && hit.Crit)
                CritFeedbackSystem.Send(owner.GetModPlayer<NaughtPlayer>(), npc);
            NetMessage.SendStrikeNPC(npc, in hit);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NetMessage.SendStrikeNPC(npc, in hit);
        }
    }

    private void TriggerSureHitMiniCut(
        Player owner,
        ActiveSlash slash,
        NPC npc,
        int targetIndex,
        bool isRailExecution
    )
    {
        float beatTicks = (slash.Beat == 3 ? 20f : 14f) / MathF.Max(0.1f, speedMult);
        if (isRailExecution)
            beatTicks *= 1.25f;
        int miniCutDuration = Math.Clamp(
            (int)(beatTicks * 2.6f),
            WeepBalance.SureHitMiniCutMinTicks,
            WeepBalance.SureHitMiniCutMaxTicks
        );
        float diagonalSign = ((slash.Beat + targetIndex) & 1) == 0 ? 1f : -1f;
        float fanOffset = ((targetIndex / 2) % 3 - 1) * 0.14f;
        float cutAngle = isRailExecution ? slash.Aim : slash.Aim + diagonalSign * 0.62f + fanOffset;
        DismemberNet.TriggerMiniCut(
            owner,
            npc,
            cutAngle,
            miniCutDuration,
            WeepBalance.SureHitMiniCutHoldTicks
        );
    }

    private int ResolveBeatDamage(NaughtPlayer naughtPlayer, ActiveSlash slash)
    {
        if (ActiveSlashes.Count > 0 && ReferenceEquals(ActiveSlashes[^1], slash))
            return Projectile.damage;

        var swingScaling = naughtPlayer.GetLmbSwingScaling();
        float beatMult =
            slash.Beat == 3
                ? WeepBalance.SureHitBeat3ReachMult
                : WeepBalance.SureHitOtherBeatReachMult;
        int step = Math.Clamp(slash.Beat, 0, WeepBalance.Active.ComboBaseReachPx.Length - 1);
        float baseReach = WeepBalance.Active.ComboBaseReachPx[step];
        var sizeScaling = naughtPlayer.GetSizeScaling(baseReach * beatMult);
        float dmgMult =
            (slash.Beat == 3 ? WeepBalance.SureHitNonFinalBeat3DamageMult : 1.0f)
            * swingScaling.OvercapDamageMult
            * sizeScaling.OvercapDamageMult;
        return naughtPlayer.GetNaughtDamage(dmgMult);
    }

    private static void TriggerSureHitSwingJuice(Vector2 origin, Vector2 aimDir) =>
        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Small,
            origin,
            aimDir,
            traumaCap: 0.25f,
            allowZoom: false
        );

    private static void TriggerRailExecutionJuice(Vector2 hitPos, Vector2 aimDir) =>
        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Medium,
            hitPos,
            aimDir,
            traumaCap: 0.58f,
            allowZoom: false,
            hitStopOverride: 4
        );

    private static void TriggerSureHitJuice(Vector2 primaryHitPos, Vector2 aimDir)
    {
        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Medium,
            primaryHitPos,
            aimDir,
            traumaCap: 0.45f,
            allowZoom: false,
            hitStopOverride: 3
        );
    }
}
