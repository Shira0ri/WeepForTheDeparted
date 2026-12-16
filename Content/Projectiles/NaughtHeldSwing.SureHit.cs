using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private void ExecuteSureHit(ActiveSlash slash)
    {
        if (!WeepNet.Authority || Owner is not { } owner)
            return;

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        bool inDomain =
            slash.DomainRed || naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter);
        ExecuteSureHit(owner, slash, inDomain);
    }

    private void ExecuteSureHit(Player owner, ActiveSlash slash, bool inDomain)
    {
        if (!inDomain)
        {
            if (slash.Beat == 3)
            {
                int count = NaughtPlayer.HasEidolonHorizon ? 2 : 1;
                SpatialPortalSystem.TrySpawnRingPortals(owner, count);
            }

            return;
        }

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        int beatDamage = ResolveBeatDamage(naughtPlayer, slash);
        int hitCount = 0;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsDomainSureHitTarget(owner, npc, slash))
                continue;

            ApplySureHitStrike(owner, slash, npc, beatDamage, hitCount, setImmunity: true);
            hitCount++;
        }
    }

    private static bool IsDomainSureHitTarget(Player owner, NPC npc, ActiveSlash slash)
    {
        if (!IsValidSureHitNpc(npc) || slash.HitTargets.Contains(npc.whoAmI))
            return false;

        return SpatialPortalPool.Geometry.IsWithinScreenBox(
            owner.Center,
            npc.Center,
            WeepBalance.SureHitScreenHalfWidthPx,
            WeepBalance.SureHitScreenHalfHeightPx
        );
    }

    private static bool IsValidSureHitNpc(NPC npc)
    {
        bool isDummy = npc.type == NPCID.TargetDummy;
        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.lifeMax <= 5)
            return false;

        return !npc.immortal || isDummy;
    }

    internal bool IsExecutingSureHit { get; private set; }

    private void ApplySureHitStrike(
        Player owner,
        ActiveSlash slash,
        NPC npc,
        int beatDamage,
        int targetIndex,
        bool setImmunity,
        bool triggerMiniCut = true
    ) =>
        ApplySureHitStrikeCore(
            owner,
            slash,
            npc,
            beatDamage,
            Projectile.CritChance,
            Projectile.knockBack,
            slash.Beat,
            slash.Aim,
            targetIndex,
            setImmunity,
            triggerMiniCut
        );

    private void ApplySureHitStrikeCore(
        Player owner,
        ActiveSlash? slash,
        NPC npc,
        int damage,
        int critChance,
        float knockBack,
        int beat,
        float aimAngle,
        int targetIndex,
        bool setImmunity,
        bool triggerMiniCut = true
    )
    {
        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;
        NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(Projectile.DamageType, hitDir);
        IsExecutingSureHit = true;
        try
        {
            ProjectileLoader.ModifyHitNPC(Projectile, npc, ref modifiers);
            PlayerLoader.ModifyHitNPCWithProj(owner, Projectile, npc, ref modifiers);
            NPCLoader.ModifyHitByProjectile(npc, Projectile, ref modifiers);

            bool crit = Main.rand.Next(100) < critChance;
            var hit = modifiers.ToHitInfo(
                damage,
                crit,
                knockBack,
                damageVariation: true,
                owner.luck
            );

            if (setImmunity)
                Projectile.localNPCImmunity[npc.whoAmI] = Projectile.localNPCHitCooldown;
            int damageDone = npc.StrikeNPC(hit);

            NPCLoader.OnHitByProjectile(npc, Projectile, hit, damageDone);
            PlayerLoader.OnHitNPCWithProj(owner, Projectile, npc, hit, damageDone);
            if (slash != null)
                HandleBeatStrikeOnHit(slash, npc, hit, damageDone);
            ProjectileLoader.OnHitNPC(Projectile, npc, hit, damageDone);

            if (Main.netMode != NetmodeID.SinglePlayer)
                NetMessage.SendStrikeNPC(npc, in hit);
        }
        finally
        {
            IsExecutingSureHit = false;
        }

        if (triggerMiniCut)
            TriggerSureHitMiniCut(owner, npc, beat, aimAngle, targetIndex);
    }

    private void TriggerSureHitMiniCut(
        Player owner,
        NPC npc,
        int beat,
        float aimAngle,
        int targetIndex
    )
    {
        float beatTicks = (beat == 3 ? 20f : 14f) / MathF.Max(0.1f, speedMult);
        int miniCutDuration = Math.Clamp(
            (int)(beatTicks * 2.6f),
            WeepBalance.SureHitMiniCutMinTicks,
            WeepBalance.SureHitMiniCutMaxTicks
        );
        float diagonalSign = ((beat + targetIndex) & 1) == 0 ? 1f : -1f;
        float fanOffset = ((targetIndex / 2) % 3 - 1) * 0.14f;
        float cutAngle = aimAngle + diagonalSign * 0.62f + fanOffset;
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
        float beatMult = slash.Beat == 3 ? 1.30f : 1.10f;
        int step = Math.Clamp(slash.Beat, 0, WeepBalance.Active.ComboBaseReachPx.Length - 1);
        float baseReach = WeepBalance.Active.ComboBaseReachPx[step];
        var sizeScaling = naughtPlayer.GetSizeScaling(baseReach * beatMult);
        float dmgMult =
            (slash.Beat == 3 ? 1.40f : 1.0f)
            * swingScaling.OvercapDamageMult
            * sizeScaling.OvercapDamageMult;
        return naughtPlayer.GetNaughtDamage(dmgMult);
    }

    internal static void TriggerPortalPrimaryJuice(int beat, Vector2 hitPos, Vector2 aimDir)
    {
        if (beat == 3)
        {
            ChrysosJuice.Trigger(
                ChrysosJuiceTier.Medium,
                hitPos,
                aimDir,
                traumaCap: WeepBalance.SpatialPortalHitHeavyTraumaCap,
                allowZoom: false,
                hitStopOverride: WeepBalance.SpatialPortalHitHeavyHitStopTicks
            );
            return;
        }

        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Small,
            hitPos,
            aimDir,
            traumaCap: WeepBalance.SpatialPortalHitLightTraumaCap,
            allowZoom: false,
            hitStopOverride: 0
        );
    }

    internal static void TriggerPortalEchoJuice(Vector2 hitPos, Vector2 aimDir, int echoIndex)
    {
        float cap = MathF.Min(
            WeepBalance.SpatialPortalEchoMaxTraumaCap,
            WeepBalance.SpatialPortalHitLightTraumaCap
                + echoIndex * WeepBalance.SpatialPortalEchoTraumaBump
        );
        ChrysosJuice.Trigger(
            ChrysosJuiceTier.Small,
            hitPos,
            aimDir,
            traumaCap: cap,
            allowZoom: false,
            hitStopOverride: 0
        );
    }
}
