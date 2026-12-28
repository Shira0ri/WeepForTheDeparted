using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems;

/// <summary>
/// ModSystem that ensures Crimson Knot debuff tracking, pop animation timers,
/// ambient particles, and Red Oni boss openers/milestones update reliably for ALL NPCs every frame.
/// Running in PostUpdateNPCs guarantees it cannot be skipped or bypassed by any
/// NPCLoader.NPCAI or custom AI detour hooks (such as Calamity Overhaul's Brutal NPCs).
/// </summary>
public partial class CrimsonKnotSystem : ModSystem
{
    internal static ulong DebuffTick { get; private set; }

    private int vanillaEoWPeakTotalLife;
    private readonly Dictionary<uint, byte> vanillaEoWMilestones = new();

    public override void Load()
    {
        WeepVisualHost.RegisterKnots(new KnotVisualHost());
        WeepCueRouter.RegisterTransferBeamSpawner(CrimsonKnotTransferBeam.SpawnBeam);
    }

    private sealed class KnotVisualHost : IWeepKnotVisualHost
    {
        public bool TryGetNpcGeneration(NPC npc, out uint generation)
        {
            if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot))
            {
                generation = knot.SpawnGeneration;
                return true;
            }
            generation = 0u;
            return false;
        }

        public void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPosition) =>
            CrimsonKnotGlobalNpc.DrawAllKnots(spriteBatch, screenPosition);

        public bool TryGetWitheredRiverVisualState(
            NPC npc,
            out float fade,
            out float flash,
            out float seed
        ) =>
            CrimsonKnotGlobalNpc.TryGetWitheredRiverVisualState(npc, out fade, out flash, out seed);

        public NPC ResolveKnotAnchor(NPC npc) => CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc) ?? npc;

        public int GetKnotStackCount(NPC npc) =>
            npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot) ? knot.CrimsonKnotStacks : 0;

        public Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss) =>
            CrimsonKnotGlobalNpc.ComputeKnotWorldPosition(npc, out isBoss);
    }

    public override void PostSetupContent()
    {
        ChrysosCombatModifiers.RegisterCappedVulnerabilityProvider(
            CrimsonKnotGlobalNpc.GetAbyssGripVulnerability
        );
    }

    private static void ClearProjectileCooldowns()
    {
        BloodLotusShockwave.ResetGlobalHitCooldowns();
        VoidFissure.ClearCooldowns();
        CrimsonKnotTransferBeam.ClearClientBeams();
    }

    internal static void OnPlayerDisconnect(uint session)
    {
        if (session == 0)
            return;
        ModContent.GetInstance<CrimsonKnotSystem>()?.vanillaEoWMilestones.Remove(session);
    }

    public override void ClearWorld()
    {
        vanillaEoWPeakTotalLife = 0;
        vanillaEoWMilestones.Clear();
        DebuffTick = 0;
        ClearProjectileCooldowns();
    }

    public override void OnWorldLoad() => ClearWorld();

    public override void OnWorldUnload() => ClearWorld();

    public override void Unload()
    {
        WeepCueRouter.RegisterTransferBeamSpawner(null);
        WeepVisualHost.ClearKnots();
        nonCombatMarkerDebuffs.Clear();
        ClearWorld();
    }

    public override void PreUpdateEntities()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !NihilityTimeStopSystem.IsFrozen)
            DebuffTick++;
    }

    public override void PostUpdateNPCs()
    {
        CrimsonKnotGlobalNpc.RefreshCrucibleOverlapsIfNeeded();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active)
                continue;

            if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData))
            {
                if (WeepNet.Authority)
                {
                    knotData.MarionetteTetherCount = 0;
                    knotData.MarionetteTetherAnchorSum = Vector2.Zero;
                }

                knotData.UpdateFromSystem(npc);
            }
        }

        if (WeepNet.Authority)
        {
            PropagateMarionetteDebuffs();
            UpdateMarionetteTetherCrowdControl();
            foreach (Player player in Main.ActivePlayers)
                if (!player.dead && !player.ghost)
                    ProcessRedOniBossPass(player, player.GetModPlayer<NaughtPlayer>());
            foreach (NPC npc in Main.ActiveNPCs)
                npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().MarkNetChanges(npc);
        }

        if (!Main.dedServ)
        {
            CrimsonKnotTransferBeam.UpdateClientBeams(CrimsonKnotGlobalNpc.IsUltPresented());
            if (Main.LocalPlayer is { active: true, dead: false } listener)
                UpdateCrucibleVisualHeatAndParticles(listener.GetModPlayer<NaughtPlayer>());
        }
    }

    internal const int MinPropagatedDebuffDurationTicks = 3;
    private static readonly HashSet<int> nonCombatMarkerDebuffs = new();

    internal static void RegisterNonCombatMarkerDebuff(int buffType)
    {
        if (buffType > 0)
            nonCombatMarkerDebuffs.Add(buffType);
    }

    internal static void UnregisterNonCombatMarkerDebuff(int buffType)
    {
        if (buffType > 0)
            nonCombatMarkerDebuffs.Remove(buffType);
    }

    internal static bool IsNonCombatMarkerDebuff(int buffType) =>
        buffType > 0 && nonCombatMarkerDebuffs.Contains(buffType);

    internal static bool ShouldPropagateDebuff(
        int debuffType,
        int duration,
        bool isDebuff,
        bool isInternal,
        bool alreadyShared
    ) =>
        debuffType > 0
        && isDebuff
        && duration >= MinPropagatedDebuffDurationTicks
        && !isInternal
        && !alreadyShared
        && !IsNonCombatMarkerDebuff(debuffType);

    private static bool IsInternalWeepDebuff(int buffType)
    {
        return buffType == ModContent.BuffType<AbyssGripDebuff>()
            || buffType == ModContent.BuffType<WitheredRiverDebuff>()
            || buffType == ModContent.BuffType<ShadowCrucibleDebuff>()
            || buffType == ModContent.BuffType<RainleafCooldownBuff>()
            || LegacyBladeCompatBridge.IsSharedDebuff(buffType);
    }

    private static void PropagateMarionetteDebuffs()
    {
        if (NihilityTimeStopSystem.IsFrozen)
            return;

        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != cloneType || p.ModProjectile is not NaughtClone clone)
                continue;

            Player? owner = clone.Owner;
            if (
                owner is not { active: true, dead: false, ghost: false }
                || !owner.GetModPlayer<NaughtPlayer>().HasShadowMarionette
                || clone.MarionetteTetherNPCs.Count < 2
            )
                continue;

            PropagateDebuffsForClone(owner, clone);
        }
    }

    private static void PropagateDebuffsForClone(Player owner, NaughtClone clone)
    {
        for (int s = 0; s < clone.MarionetteTetherNPCs.Count; s++)
        {
            NPC? sourceNpc = clone.MarionetteTetherNPCs[s].Resolve();
            if (sourceNpc == null)
                continue;

            int sourceId = sourceNpc.whoAmI;
            if (
                !sourceNpc.active
                || sourceNpc.friendly
                || sourceNpc.isLikeATownNPC
                || !sourceNpc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var sourceData)
            )
                continue;

            sourceData.PruneExpiredMarionetteDebuffs(sourceNpc);
            for (int b = 0; b < NPC.maxBuffs; b++)
            {
                int debuffType = sourceNpc.buffType[b];
                int duration = sourceNpc.buffTime[b];
                bool isDebuff =
                    debuffType > 0 && debuffType < Main.debuff.Length && Main.debuff[debuffType];
                if (
                    !ShouldPropagateDebuff(
                        debuffType,
                        duration,
                        isDebuff,
                        isDebuff && IsInternalWeepDebuff(debuffType),
                        sourceData.MarionetteSharedDebuffs.Contains(debuffType)
                    )
                )
                    continue;

                ShareDebuffToTetheredTargets(owner, clone, sourceId, debuffType, duration);
            }
        }
    }

    private static void ShareDebuffToTetheredTargets(
        Player owner,
        NaughtClone clone,
        int sourceId,
        int debuffType,
        int duration
    )
    {
        for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
        {
            NPC? targetNpc = clone.MarionetteTetherNPCs[t].Resolve();
            if (targetNpc == null || targetNpc.whoAmI == sourceId)
                continue;
            if (
                !targetNpc.active
                || targetNpc.friendly
                || targetNpc.isLikeATownNPC
                || (targetNpc.dontTakeDamage && targetNpc.type != NPCID.TargetDummy)
                || (debuffType < targetNpc.buffImmune.Length && targetNpc.buffImmune[debuffType])
                || !targetNpc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var targetData)
            )
                continue;

            targetData.PruneExpiredMarionetteDebuffs(targetNpc);
            int before = AttributedNpcDebuffSystem.ReadRemaining(targetNpc, debuffType);
            if (before > 0 && !targetData.MarionetteSharedDebuffs.Contains(debuffType))
                continue;

            if (AttributedNpcDebuffSystem.Apply(owner, targetNpc, debuffType, duration) > 0)
                targetData.MarionetteSharedDebuffs.Add(debuffType);
        }
    }

    private static void UpdateMarionetteTetherCrowdControl()
    {
        AccumulateMarionetteTethers();
        if (NihilityTimeStopSystem.IsFrozen)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
            ApplyMarionetteCrowdControlToNpc(Main.npc[i]);
    }

    private static void AccumulateMarionetteTethers()
    {
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || p.type != cloneType
                || p.ModProjectile is not NaughtClone clone
                || clone.Owner is not { active: true, dead: false } caster
                || !caster.GetModPlayer<NaughtPlayer>().HasShadowMarionette
            )
                continue;

            for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
            {
                NPC? tether = clone.MarionetteTetherNPCs[t].Resolve();
                if (tether != null && tether.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var kd))
                {
                    kd.MarionetteTetherCount++;
                    kd.MarionetteTetherAnchorSum += clone.Projectile.Center;
                }
            }
        }
    }

    private static void ApplyMarionetteCrowdControlToNpc(NPC npc)
    {
        if (
            !npc.active
            || npc.friendly
            || npc.isLikeATownNPC
            || npc.immortal
            || npc.CountsAsACritter
            || npc.type == NPCID.TargetDummy
            || CrimsonKnotGlobalNpc.IsBossTarget(npc)
            || !npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var kd)
            || kd.MarionetteTetherCount <= 0
        )
            return;

        if (Main.netMode == NetmodeID.Server && WeepNet.Tick % 10 == 0)
            npc.netUpdate = true;

        int effectiveClones = Math.Min(kd.MarionetteTetherCount, NaughtClone.MaxMarionetteClones);
        float slowRatio = 0.25f + 0.05f * (effectiveClones - 1);
        Vector2 moveDelta = npc.position - npc.oldPosition;
        if (moveDelta.LengthSquared() < 1600f)
        {
            npc.position.X -= moveDelta.X * slowRatio;
            if (npc.noGravity)
                npc.position.Y -= moveDelta.Y * slowRatio;
        }

        if (npc.knockBackResist <= 0f)
            return;

        Vector2 centroid = kd.MarionetteTetherAnchorSum / kd.MarionetteTetherCount;
        Vector2 toAnchor = centroid - npc.Center;
        float dist = toAnchor.Length();
        if (
            dist <= NaughtClone.MarionetteSlackRadius
            || dist >= NaughtClone.MarionetteTetherRange * 1.25f
        )
            return;

        float stretch = MathHelper.Clamp(
            (dist - NaughtClone.MarionetteSlackRadius)
                / (NaughtClone.MarionetteTetherRange - NaughtClone.MarionetteSlackRadius),
            0f,
            1f
        );
        float pullAccel =
            (0.18f + 0.08f * effectiveClones)
            * stretch
            * MathHelper.Clamp(npc.knockBackResist, 0.25f, 1f);
        Vector2 pullDir = toAnchor / dist;
        npc.velocity.X += pullDir.X * pullAccel;
        if (npc.noGravity)
            npc.velocity.Y += pullDir.Y * pullAccel;
        else if (pullDir.Y < 0f && npc.velocity.Y < 0f)
            npc.velocity.Y += pullDir.Y * pullAccel * 0.45f;
    }
}
