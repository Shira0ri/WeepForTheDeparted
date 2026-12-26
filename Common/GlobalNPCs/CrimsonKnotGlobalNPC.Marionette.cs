using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public override void OnHitByProjectile(
        NPC npc,
        Projectile projectile,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (!WeepNet.Authority || damageDone <= 0 || projectile == null)
            return;

        Player? owner = CasterProjectile.GetCaster(projectile);
        if (projectile.ModProjectile is not NaughtExWave)
            TryTriggerExFollowUpFromHit(npc, owner, projectile, item: null);

        if (!WeepCompatibility.IsNaughtDamageClass(projectile.DamageType))
            return;

        var naughtPlayer =
            (owner != null && owner.active) ? owner.GetModPlayer<NaughtPlayer>() : null;
        if (
            naughtPlayer != null
            && naughtPlayer.HasShadowMarionette
            && !naughtPlayer.IsPropagatingMarionette
        )
        {
            naughtPlayer.RunMarionetteDamageShare(
                npc,
                damageDone,
                naughtPlayer.IsTrueUltimateStrike(projectile)
            );
        }
    }

    public override void OnHitByItem(
        NPC npc,
        Player player,
        Item item,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (!WeepNet.Authority || damageDone <= 0 || item == null)
            return;

        TryTriggerExFollowUpFromHit(npc, player, projectile: null, item);

        if (!WeepCompatibility.IsNaughtDamageClass(item.DamageType))
            return;

        var naughtPlayer =
            (player != null && player.active) ? player.GetModPlayer<NaughtPlayer>() : null;
        if (
            naughtPlayer != null
            && naughtPlayer.HasShadowMarionette
            && !naughtPlayer.IsPropagatingMarionette
        )
        {
            naughtPlayer.RunMarionetteDamageShare(npc, damageDone, isTrueUltimateStrike: false);
        }
    }

    internal static void TryTriggerExFollowUpFromHit(
        NPC npc,
        Player? attacker,
        Projectile? projectile,
        Item? item
    )
    {
        if (!NaughtPlayer.HasEidolonHorizon || attacker == null || !attacker.active)
            return;

        NPC anchor = ResolveKnotAnchor(npc) ?? npc;
        if (
            !anchor.active
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
            || knotData.CrimsonKnotStacks <= 0
        )
            return;

        bool isMinionOrSentry =
            projectile != null
            && (
                projectile.minion
                || projectile.sentry
                || ProjectileID.Sets.MinionShot[projectile.type]
                || ProjectileID.Sets.SentryShot[projectile.type]
            );
        bool isNaughtHit =
            (projectile != null && WeepCompatibility.IsNaughtDamageClass(projectile.DamageType))
            || (item != null && WeepCompatibility.IsNaughtDamageClass(item.DamageType));

        DomainEligibilityParams eligibility = attacker
            .GetModPlayer<NaughtPlayer>()
            .GetAttackDomainEligibility(projectile);
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost)
                continue;

            bool isSamePlayer = p.whoAmI == attacker.whoAmI;
            if (isSamePlayer)
            {
                if (!isMinionOrSentry && !isNaughtHit)
                    continue;
            }
            else if (p.hostile && attacker.hostile && (p.team == 0 || p.team != attacker.team))
            {
                continue;
            }

            p.GetModPlayer<NaughtPlayer>()
                .TryLaunchExFollowUp(
                    anchor,
                    isSamePlayer ? eligibility : DomainEligibilityParams.None
                );
        }
    }

    public static void PropagateMarionetteDamage(
        NaughtPlayer naughtPlayer,
        NPC sourceNpc,
        int damageDone,
        bool isTrueUltimateStrike = false
    )
    {
        if (
            naughtPlayer == null
            || !naughtPlayer.HasShadowMarionette
            || sourceNpc == null
            || !sourceNpc.active
            || damageDone <= 0
        )
            return;

        var shareCounts = CollectMarionetteShareCounts(
            (ResolveKnotAnchor(sourceNpc) ?? sourceNpc).whoAmI,
            naughtPlayer.Player.whoAmI
        );
        if (shareCounts == null)
            return;

        var profile = WeepBalance.Active;
        foreach (var kvp in shareCounts)
            ApplyMarionetteSharedHit(
                naughtPlayer,
                Main.npc[kvp.Key],
                kvp.Value,
                damageDone,
                isTrueUltimateStrike,
                profile
            );
    }

    internal static Dictionary<int, int>? CollectMarionetteShareCounts(
        int sourceAnchorId,
        int ownerWhoAmI
    )
    {
        int cloneProjType = ModContent.ProjectileType<NaughtClone>();
        Dictionary<int, int>? shareCounts = null;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || CasterProjectile.Slot(p) != ownerWhoAmI
                || p.type != cloneProjType
                || p.ModProjectile is not NaughtClone clone
                || !clone.MarionetteTetherNPCs.Contains(WeepNpcRef.Of(sourceAnchorId))
            )
                continue;

            for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
            {
                NPC? target = clone.MarionetteTetherNPCs[t].Resolve();
                if (target == null || target.whoAmI == sourceAnchorId)
                    continue;

                int targetId = target.whoAmI;
                if (
                    !target.active
                    || target.friendly
                    || target.isLikeATownNPC
                    || (target.dontTakeDamage && target.type != NPCID.TargetDummy)
                )
                    continue;

                shareCounts ??= new Dictionary<int, int>();
                shareCounts.TryGetValue(targetId, out int count);
                shareCounts[targetId] = count + 1;
            }
        }

        return shareCounts;
    }

    private static void ApplyMarionetteSharedHit(
        NaughtPlayer naughtPlayer,
        NPC target,
        int cloneCount,
        int damageDone,
        bool isTrueUltimateStrike,
        NaughtBalanceProfile profile
    )
    {
        if (!target.active)
            return;

        int effectiveClones = Math.Min(cloneCount, NaughtClone.MaxMarionetteClones);
        float shareRatio = Math.Min(
            profile.MarionetteShareCap,
            profile.MarionetteSharePerClone * effectiveClones
        );
        if (isTrueUltimateStrike)
            shareRatio *= profile.MarionetteUltShareScale;

        int sharedDmg = (int)MathF.Round(damageDone * shareRatio);
        if (sharedDmg <= 0)
            return;

        naughtPlayer.StrikeNPC(
            target,
            sharedDmg,
            hitDirection: 0,
            crit: false,
            knockBack: 0f,
            damageType: WeepCompatibility.TrueMelee,
            damageVariation: false,
            applyHitModifiers: false,
            allowDamageShare: false
        );

        if (
            !IsBossTarget(target)
            && target.type != NPCID.TargetDummy
            && target.knockBackResist > 0f
        )
            target.velocity.X *= 0.65f;

        WeepCueRouter.Emit(naughtPlayer, WeepCueId.MarionetteSharedHitSpark, target.Center);
        if (!Main.dedServ)
            PresentMarionetteSharedHitSparksClient(target.Center);
    }

    internal static void PresentMarionetteSharedHitSparksClient(Vector2 position)
    {
        if (Main.dedServ)
            return;

        for (int s = 0; s < 3; s++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f);
            WeepParticles.Spawn<VoidSparkPrt>(position, vel, new Color(245, 30, 65), 0.72f);
        }
    }

    public int EvaluateRedOniMilestones(float currentRatio, bool canAward, NaughtPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (currentRatio > HighestObservedHpRatio)
        {
            HighestObservedHpRatio = currentRatio;
        }

        player.EnsureSession();
        redOniBySession.TryGetValue(player.NetworkSession, out byte mask);
        int newlyCrossed = 0;
        for (int i = 0; i < RedOniThresholds.Length; i++)
        {
            byte bit = (byte)(1 << i);
            float threshold = RedOniThresholds[i];
            if (
                (mask & bit) == 0
                && HighestObservedHpRatio > threshold
                && currentRatio <= threshold
            )
            {
                mask |= bit;
                if (canAward)
                {
                    newlyCrossed++;
                }
            }
        }

        redOniBySession[player.NetworkSession] = mask;
        return newlyCrossed;
    }

    public static void TriggerMilestoneFeedback(Player player, NPC? bossAnchor, int dreamGain)
    {
        if (player == null || !player.active)
            return;
        if (Main.netMode == NetmodeID.Server)
        {
            if (bossAnchor == null)
                return;
            WeepCueRouter.Emit(
                player.GetModPlayer<NaughtPlayer>(),
                WeepCueId.RedOniMilestone,
                bossAnchor.Center,
                value: dreamGain,
                target: (ushort)bossAnchor.whoAmI,
                targetGeneration: bossAnchor.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
            );
            return;
        }

        PlayPlayerMilestoneFeedback(player, dreamGain);
        if (bossAnchor != null && bossAnchor.active)
            SpawnBossMilestoneFx(bossAnchor);
    }

    private static void PlayPlayerMilestoneFeedback(Player player, int dreamGain)
    {
        SoundEngine.PlaySound(
            SoundID.Item4 with
            {
                Pitch = 0.45f,
                Volume = 0.85f,
            },
            player.MountedCenter
        );
        SoundEngine.PlaySound(
            WeepSound.KatanaHitB with
            {
                Pitch = 0.25f,
                Volume = 0.65f,
            },
            player.MountedCenter
        );

        WeepParticles
            .Spawn<CrimsonBloomPrt>(player.MountedCenter, Vector2.Zero, Color.White, 0.55f)
            ?.Configure(26, new Color(255, 70, 95));
        for (int i = 0; i < 10; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(4.5f, 4.5f);
            Color col = i % 2 == 0 ? new Color(255, 195, 70) : new Color(255, 45, 80);
            WeepParticles.Spawn<VoidSparkPrt>(player.MountedCenter, vel, col, 0.9f);
        }

        CombatText.NewText(
            player.Hitbox,
            new Color(255, 195, 75),
            $"+{dreamGain} Slashed Dream",
            dramatic: true
        );
    }

    private static void SpawnBossMilestoneFx(NPC bossAnchor)
    {
        NPC visualTarget = FindBestVisibleSegment(bossAnchor, Main.screenPosition) ?? bossAnchor;
        Vector2 bossPos = visualTarget.Center;

        WeepParticles
            .Spawn<DimensionalExplosionPrt>(bossPos, Vector2.Zero, Color.White, 1.1f)
            ?.Configure(22, new Color(255, 65, 95));
        WeepParticles
            .Spawn<CrimsonBloomPrt>(bossPos, Vector2.Zero, Color.White, 0.85f)
            ?.Configure(28, new Color(255, 45, 75));

        for (int i = 0; i < 8; i++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(5f, 5f);
            WeepParticles.Spawn<CrimsonPetalPrt>(bossPos, pVel, new Color(245, 30, 55, 230), 0.9f);
        }
    }
}
