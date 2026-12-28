using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public void UpdateFromSystem(NPC npc)
    {
        if (npc == null || !npc.active || LastUpdatedFrame == Main.GameUpdateCount)
            return;

        LastUpdatedFrame = Main.GameUpdateCount;
        if (PopTimer > 0)
            PopTimer--;
        if (WitheredRiverFallbackTimer > 0 && !NihilityTimeStopSystem.IsFrozen)
            WitheredRiverFallbackTimer--;

        bool hasWitheredRiver = HasWitheredRiverDebuff(npc);
        WitheredRiverVisualFade = hasWitheredRiver
            ? MathF.Min(WitheredRiverVisualFade + 1f / 14f, 1f)
            : MathF.Max(WitheredRiverVisualFade - 1f / 20f, 0f);
        if (WitheredRiverApplyFlash > 0f)
            WitheredRiverApplyFlash = MathF.Max(WitheredRiverApplyFlash - 1f / 18f, 0f);

        PruneExpiredMarionetteDebuffs(npc);

        if (!Main.dedServ)
        {
            UpdateKnotVisualState(npc);
            SpawnAmbientDebuffDust(npc, hasWitheredRiver);
        }

        if (WeepNet.Authority)
            SyncCrucibleState(npc);
    }

    private void SpawnAmbientDebuffDust(NPC npc, bool hasWitheredRiver)
    {
        if (
            CrimsonKnotStacks > 0
            && ResolveKnotAnchor(npc)?.whoAmI == npc.whoAmI
            && Main.rand.NextBool(CrimsonKnotVisualTuning.AmbientDustChanceDenominator)
        )
        {
            Vector2 flowerCenter = ComputeAnchorWorldPosition(npc, out bool isBoss);
            float flowerRadius = KnotVisualPolicy.ComputeVisualRadius(isBoss);
            Vector2 offset = SampleHaloParticle(
                flowerRadius,
                CrimsonKnotVisualTuning.AmbientDustMinRadiusScale,
                CrimsonKnotVisualTuning.AmbientDustMaxRadiusScale,
                out Vector2 radial
            );
            Vector2 vel =
                radial
                    * Main.rand.NextFloat(
                        CrimsonKnotVisualTuning.AmbientDustOutwardSpeedMin,
                        CrimsonKnotVisualTuning.AmbientDustOutwardSpeedMax
                    )
                - Vector2.UnitY
                    * Main.rand.NextFloat(
                        CrimsonKnotVisualTuning.AmbientDustUpwardSpeedMin,
                        CrimsonKnotVisualTuning.AmbientDustUpwardSpeedMax
                    );
            bool ult = IsUltPresented();
            var d = Dust.NewDustPerfect(
                flowerCenter + offset,
                ult ? DustID.CrimsonTorch : DustID.Shadowflame,
                vel,
                CrimsonKnotVisualTuning.AmbientDustAlpha,
                KnotVisualPolicy.ResolveAmbientDustColor(ult),
                CrimsonKnotVisualTuning.AmbientDustScale
            );
            d.noGravity = true;
        }

        if (hasWitheredRiver)
            SpawnWitheredRiverDust(npc);

        if (HasAbyssGripDebuff(npc) && Main.rand.NextBool(8))
        {
            Vector2 dustPos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            bool violetMote = Main.rand.NextBool(3);
            var d = Dust.NewDustPerfect(
                dustPos,
                violetMote ? DustID.Shadowflame : DustID.CrimsonTorch,
                new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-0.55f, 0.25f)),
                130,
                violetMote ? new Color(185, 75, 255) : new Color(235, 35, 75),
                violetMote ? 0.90f : 0.80f
            );
            d.noGravity = true;
        }
    }

    private static void SpawnWitheredRiverDust(NPC npc)
    {
        if (Main.rand.NextBool(4))
        {
            Vector2 dustPos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            bool crimsonMote = Main.rand.NextBool(3);
            var d = Dust.NewDustPerfect(
                dustPos,
                crimsonMote ? DustID.CrimsonTorch : DustID.Ash,
                new Vector2(Main.rand.NextFloat(-0.55f, 0.55f), Main.rand.NextFloat(0.35f, 1.15f)),
                120,
                crimsonMote ? new Color(195, 38, 62) : new Color(185, 168, 174),
                crimsonMote ? 0.95f : 1.05f
            );
            d.noGravity = true;
        }

        if (Main.rand.NextBool(12))
        {
            Vector2 sparkPos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            var sparkVel = new Vector2(
                Main.rand.NextFloat(-0.6f, 0.6f),
                Main.rand.NextFloat(0.5f, 1.4f)
            );
            Color sparkCol = Main.rand.NextBool(3)
                ? new Color(215, 195, 200)
                : new Color(210, 32, 60);
            WeepParticles.Spawn<VoidSparkPrt>(sparkPos, sparkVel, sparkCol, 0.55f);
        }
    }

    public override void OnKill(NPC npc)
    {
        if (!WeepNet.Authority || npc == null)
            return;

        ResetTransientDebuffState();
        AwardKillRedOniMilestones(npc);

        NPC deadAnchor = ResolveKnotAnchor(npc) ?? npc;
        NaughtPlayer? naughtPlayer =
            contributor?.Player is { active: true, dead: false }
            && contributor.DebuffSession == contributorSession
                ? contributor
                : null;
        HashSet<int> marionetteSurvivors = CollectMarionetteSurvivorsOnKill(
            npc,
            deadAnchor.whoAmI,
            naughtPlayer
        );

        if (CrimsonKnotStacks <= 0)
            return;

        int basekitTargetWhoAmI = TransferKnotsOnKill(npc, naughtPlayer);
        TransferMarionetteSurvivorKnots(
            npc,
            naughtPlayer,
            marionetteSurvivors,
            basekitTargetWhoAmI
        );
        ClearCrimsonKnot();
    }

    private void ResetTransientDebuffState()
    {
        ClearCrucibleState();
        WitheredRiverFallbackTimer = 0;
        WitheredRiverVisualFade = 0f;
        WitheredRiverApplyFlash = 0f;
    }

    private void AwardKillRedOniMilestones(NPC npc)
    {
        if (
            npc.lifeMax <= 5
            || !IsBossTarget(npc)
            || IsVanillaEoWSegment(npc)
            || (ResolveKnotAnchor(npc) ?? npc) != npc
        )
            return;

        foreach (Player player in Main.ActivePlayers)
        {
            var naught = player.GetModPlayer<NaughtPlayer>();
            if (
                player.dead
                || !NaughtPlayer.HasRedOniTrace
                || !naught.HasNaughtInInventory()
                || Vector2.DistanceSquared(player.Center, npc.Center) > 2400f * 2400f
            )
                continue;
            int crossed = EvaluateRedOniMilestones(0f, true, naught);
            if (crossed > 0)
            {
                int gain = crossed * WeepBalance.Active.RedOniMilestoneDream;
                naught.AddSlashedDream(gain);
                TriggerMilestoneFeedback(player, npc, gain);
            }
        }
    }

    private static HashSet<int> CollectMarionetteSurvivorsOnKill(
        NPC npc,
        int deadAnchorId,
        NaughtPlayer? naughtPlayer
    )
    {
        var survivors = new HashSet<int>();
        var deadAnchorRef = new WeepNpcRef(
            (ushort)deadAnchorId,
            Main.npc[deadAnchorId].GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
        );
        var deadNpcRef = new WeepNpcRef(
            (ushort)npc.whoAmI,
            npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
        );
        int cloneProjType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || p.type != cloneProjType
                || p.ModProjectile is not NaughtClone clone
                || !(
                    (npc.whoAmI == deadAnchorId && clone.MarionetteTetherNPCs.Remove(deadAnchorRef))
                    || (npc.whoAmI != deadAnchorId && clone.MarionetteTetherNPCs.Remove(deadNpcRef))
                )
                || clone.Owner != naughtPlayer?.Player
            )
                continue;

            foreach (WeepNpcRef tether in clone.MarionetteTetherNPCs)
            {
                if (
                    tether.Resolve() is { } target
                    && target.whoAmI != deadAnchorId
                    && target.whoAmI != npc.whoAmI
                )
                    survivors.Add(target.whoAmI);
            }
        }
        return survivors;
    }

    private int TransferKnotsOnKill(NPC npc, NaughtPlayer? naughtPlayer)
    {
        if (naughtPlayer != null && naughtPlayer.HasBloodLotus)
        {
            IReadOnlyList<NPC> targets = FindTopHpEnemies(npc.Center, 2, 1800f, npc.whoAmI);
            foreach (var target in targets)
            {
                AddKnot(target, CrimsonKnotStacks, naughtPlayer);
                SendTransfer(naughtPlayer, npc, target);
            }

            var profile = WeepBalance.Active;
            float dmgMult =
                profile.BloodLotusBaseMult + profile.BloodLotusKnotMult * CrimsonKnotStacks;
            int projIdx = CasterProjectile.Spawn(
                naughtPlayer.Player.GetSource_FromThis(),
                npc.Center,
                Vector2.Zero,
                ModContent.ProjectileType<BloodLotusShockwave>(),
                naughtPlayer.GetNaughtAbilityDamage(dmgMult),
                5f,
                naughtPlayer.Player.whoAmI,
                ai0: CrimsonKnotStacks
            );
            if (projIdx >= 0 && projIdx < Main.maxProjectiles)
                Main.projectile[projIdx].CritChance = naughtPlayer.GetNaughtCritChance();
            return -1;
        }

        NPC? singleTarget = NaughtPlayer.FindHighestHpEnemy(
            npc.Center,
            1800f,
            ignoreMaxedKnots: true,
            excludedAnchor: ResolveKnotAnchor(npc) ?? npc
        );
        if (singleTarget != null && singleTarget.whoAmI != npc.whoAmI)
        {
            AddKnot(singleTarget, CrimsonKnotStacks, naughtPlayer);
            SendTransfer(naughtPlayer, npc, singleTarget);
            return singleTarget.whoAmI;
        }

        return -1;
    }

    private void TransferMarionetteSurvivorKnots(
        NPC npc,
        NaughtPlayer? naughtPlayer,
        HashSet<int> marionetteSurvivors,
        int basekitTargetWhoAmI
    )
    {
        if (
            naughtPlayer == null
            || !naughtPlayer.HasShadowMarionette
            || marionetteSurvivors.Count == 0
        )
            return;

        foreach (int survivorId in marionetteSurvivors)
        {
            if (survivorId == basekitTargetWhoAmI)
                continue;

            NPC survivor = Main.npc[survivorId];
            if (survivor.active)
            {
                AddKnot(survivor, CrimsonKnotStacks, naughtPlayer);
                SendTransfer(naughtPlayer, npc, survivor);
            }
        }
    }

    private static void SendTransfer(NaughtPlayer? source, NPC origin, NPC target)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            CrimsonKnotTransferBeam.SpawnBeam(
                origin.GetSource_FromThis(),
                origin.Center,
                target.whoAmI
            );
            return;
        }

        if (source == null)
        {
            float bestDistSq = DomainNet.MaxRadius * DomainNet.MaxRadius;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player candidate = Main.player[i];
                if (candidate is not { active: true })
                    continue;
                float distSq = Vector2.DistanceSquared(candidate.Center, origin.Center);
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    source = candidate.GetModPlayer<NaughtPlayer>();
                }
            }
        }
        if (source != null)
            WeepCueRouter.EmitTargeted(
                source,
                WeepCueId.KnotTransferBeam,
                origin.Center,
                WeepCueTarget.FromNpc(target)
            );
    }
}
