using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using static WeepForTheDeparted.Content.Projectiles.Charms.ThunderCoreChainPlanner;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public sealed class ThunderCoreBolt : WeepProjectile, WeepBalance.IDomainEligibleProjectile
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.ThunderCoreBolt | WeepBalance.ProjectileKind.TrueUltimateStrike;

    internal override DebuffRewardSource DebuffRewardSource => DebuffRewardSource.ThunderCore;

    public const int MaxLifetime = 24;
    internal const int MaxPulseAgeTicks = 300;
    private const int MaxWaveCracklesPerPulse = 3;

    public DomainEligibilityParams DomainEligibilityParams { get; set; }

    internal Vector2 PrimaryPos;
    internal int PrimaryWhoAmI = -1;
    internal Vector2 PrimaryHitboxSize = new(48f, 48f);

    private readonly List<ChainArc> arcs = new(32);
    private readonly List<ChainCandidate> candidatesScratch = new(32);
    private readonly List<ChainHitStep> waveStepsScratch = new(32);
    private readonly List<FrontierNode> frontier = new(32);
    private readonly HashSet<int> visitedNpcs = new();
    private readonly Dictionary<int, int> plannedWormSegmentsScratch = new();
    private readonly DamageBudget damageBudget = new();
    private readonly HashSet<(int Wave, int TargetWhoAmI)> clientSparkedNodes = new();

    private bool wave0Executed;
    private bool chainFinished;
    private bool soloCoronaActive;
    private bool clientWave0FxPlayed;
    private int pulseAgeTicks;
    private int waveCooldown;
    private int currentWave;
    private int waveCracklesEmitted;
    private float seed = -1f;

    internal IReadOnlyList<ChainArc> ActiveArcs => arcs;
    internal bool SoloCoronaActive => soloCoronaActive;
    internal bool ChainFinished => chainFinished;
    internal int PulseAgeTicks => pulseAgeTicks;

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = MaxLifetime;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
    }

    public override bool? CanDamage() => false;

    public override bool ShouldUpdatePosition() => false;

    internal override void WriteState(BinaryWriter writer)
    {
        EnsureSeed();
        writer.WriteVector(PrimaryPos == Vector2.Zero ? Projectile.Center : PrimaryPos);
        writer.Write((short)Math.Clamp(PrimaryWhoAmI, -1, Main.maxNPCs - 1));
        writer.WriteVector(PrimaryHitboxSize);
        writer.Write(seed);
        writer.Write((ushort)Math.Clamp(pulseAgeTicks, 0, MaxPulseAgeTicks));
        writer.Write((ushort)Math.Clamp(Projectile.timeLeft, 0, MaxPulseAgeTicks));

        byte flags = (byte)(
            (wave0Executed ? 1 : 0) | (chainFinished ? 2 : 0) | (soloCoronaActive ? 4 : 0)
        );
        writer.Write(flags);

        int activeCount = 0;
        for (
            int i = 0;
            i < arcs.Count && activeCount < WeepBalance.ThunderCoreMaxTargetsPerPulse;
            i++
        )
        {
            if (pulseAgeTicks - arcs[i].SpawnTick < MaxLifetime)
                activeCount++;
        }

        writer.Write((byte)activeCount);
        int written = 0;
        for (int i = 0; i < arcs.Count && written < activeCount; i++)
        {
            ChainArc arc = arcs[i];
            if (pulseAgeTicks - arc.SpawnTick >= MaxLifetime)
                continue;

            writer.Write((short)Math.Clamp(arc.SourceWhoAmI, -1, Main.maxNPCs - 1));
            writer.Write((short)Math.Clamp(arc.TargetWhoAmI, -1, Main.maxNPCs - 1));
            writer.WriteVector(arc.SourcePos);
            writer.WriteVector(arc.TargetPos);
            writer.Write((ushort)Math.Clamp(arc.SpawnTick, 0, MaxPulseAgeTicks));
            writer.Write((byte)Math.Clamp(arc.WaveIndex, 0, byte.MaxValue));
            written++;
        }
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        Vector2 primaryPos = reader.ReadFiniteVector();
        short primaryWhoAmI = reader.ReadInt16();
        Vector2 hitboxSize = reader.ReadFiniteVector();
        float visualSeed = reader.ReadSingle();
        ushort age = reader.ReadUInt16();
        ushort timeLeft = reader.ReadUInt16();
        byte flags = reader.ReadByte();
        byte arcCount = reader.ReadByte();

        bool headerValid =
            accepted
            && primaryWhoAmI >= -1
            && primaryWhoAmI < Main.maxNPCs
            && hitboxSize.X >= 0f
            && hitboxSize.Y >= 0f
            && float.IsFinite(visualSeed)
            && age <= MaxPulseAgeTicks
            && timeLeft <= MaxPulseAgeTicks
            && flags <= 7
            && arcCount <= WeepBalance.ThunderCoreMaxTargetsPerPulse;

        var parsedArcs = headerValid ? new List<ChainArc>(arcCount) : null;
        for (int i = 0; i < arcCount; i++)
        {
            short srcWho = reader.ReadInt16();
            short tgtWho = reader.ReadInt16();
            Vector2 srcPos = reader.ReadFiniteVector();
            Vector2 tgtPos = reader.ReadFiniteVector();
            ushort spawnTick = reader.ReadUInt16();
            byte waveIdx = reader.ReadByte();
            if (
                !headerValid
                || srcWho < -1
                || srcWho >= Main.maxNPCs
                || tgtWho < -1
                || tgtWho >= Main.maxNPCs
                || spawnTick > MaxPulseAgeTicks
            )
            {
                headerValid = false;
                continue;
            }

            parsedArcs!.Add(new ChainArc(srcWho, tgtWho, srcPos, tgtPos, spawnTick, waveIdx));
        }

        if (!headerValid)
            return;

        PrimaryPos = primaryPos;
        PrimaryWhoAmI = primaryWhoAmI;
        PrimaryHitboxSize = hitboxSize;
        Projectile.Center = primaryPos;
        Projectile.timeLeft = Math.Max(1, (int)timeLeft);
        seed = visualSeed;
        pulseAgeTicks = age;
        wave0Executed = (flags & 1) != 0;
        chainFinished = (flags & 2) != 0;
        soloCoronaActive = (flags & 4) != 0;

        arcs.Clear();
        arcs.AddRange(parsedArcs!);
    }

    public override void AI()
    {
        EnsureSeed();

        if (WeepNet.Authority)
        {
            if (!wave0Executed)
                ExecuteWave0();
            else
                TickAuthorityChain();
        }
        else if (!Main.dedServ)
        {
            pulseAgeTicks = Math.Min(MaxPulseAgeTicks, pulseAgeTicks + 1);
            if (wave0Executed)
                PresentClientReplicaFx();
        }

        if (!Main.dedServ)
            AddDynamicLighting();
    }

    private void ExecuteWave0()
    {
        wave0Executed = true;
        pulseAgeTicks = 0;
        currentWave = 0;
        waveCooldown = WeepBalance.ThunderCoreHopIntervalTicks;

        Player? owner = CasterProjectile.GetCaster(Projectile);
        NaughtPlayer? caster =
            owner != null && owner.active && !owner.dead && !owner.ghost
                ? owner.GetModPlayer<NaughtPlayer>()
                : null;
        if (caster == null)
        {
            chainFinished = true;
            Projectile.timeLeft = 1;
            return;
        }

        int primaryIdx = (int)Projectile.ai[0];
        int stacks = (int)Projectile.ai[1];
        ThunderCoreChainPlanner.CollectLiveCandidates(candidatesScratch);
        ReadOnlySpan<ChainCandidate> candidateSpan = CollectionsMarshal.AsSpan(candidatesScratch);

        NaughtBalanceProfile profile = WeepBalance.Active;
        float pulseMult = WeepBalance.ComputeThunderCorePulseMultiplier(profile, stacks);
        int primaryDamage = caster.GetNaughtAbilityDamage(pulseMult);

        ThunderCoreChainPlanner.CountReachableExtraSegmentsPerAnchor(
            primaryIdx,
            candidateSpan,
            WeepBalance.ThunderCoreBlastRadius,
            WeepBalance.ThunderCoreChainHopRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            plannedWormSegmentsScratch
        );
        damageBudget.Reset(
            primaryDamage,
            profile.ThunderCoreNonPrimaryRatio,
            profile.ThunderCoreWormBonusPoolRatio,
            plannedWormSegmentsScratch
        );

        ThunderCoreChainPlanner.PlanWave0(
            primaryIdx,
            candidateSpan,
            WeepBalance.ThunderCoreBlastRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            visitedNpcs,
            waveStepsScratch
        );
        if (waveStepsScratch.Count == 0)
        {
            chainFinished = true;
            Projectile.timeLeft = 1;
            return;
        }

        Projectile.CritChance = caster.GetNaughtCritChance();
        ChainHitStep primaryStep = waveStepsScratch[0];
        PrimaryWhoAmI = primaryStep.TargetWhoAmI;
        PrimaryPos = primaryStep.TargetPos;
        Projectile.Center = PrimaryPos;
        if (PrimaryWhoAmI >= 0 && PrimaryWhoAmI < Main.maxNPCs && Main.npc[PrimaryWhoAmI] != null)
            PrimaryHitboxSize = Main.npc[PrimaryWhoAmI].Size;
        soloCoronaActive = waveStepsScratch.Count == 1;

        ApplyWaveSteps(caster, waveStepsScratch);
        WeepCueRouter.Emit(caster, WeepCueId.ThunderCoreStrike, PrimaryPos, variant: 0);
        if (!Main.dedServ)
            PresentClientWave0Fx(owner);

        Projectile.timeLeft = MaxLifetime;
        if (Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;
    }

    private void TickAuthorityChain()
    {
        pulseAgeTicks++;
        if (chainFinished || pulseAgeTicks >= MaxPulseAgeTicks - MaxLifetime)
        {
            chainFinished = true;
            return;
        }

        if (--waveCooldown > 0)
            return;

        Player? owner = CasterProjectile.GetCaster(Projectile);
        NaughtPlayer? caster =
            owner != null && owner.active && !owner.dead && !owner.ghost
                ? owner.GetModPlayer<NaughtPlayer>()
                : null;
        if (caster == null || frontier.Count == 0)
        {
            chainFinished = true;
            return;
        }

        RefreshLiveFrontierPositions();
        ThunderCoreChainPlanner.CollectLiveCandidates(candidatesScratch);
        ThunderCoreChainPlanner.PlanNextWave(
            CollectionsMarshal.AsSpan(frontier),
            CollectionsMarshal.AsSpan(candidatesScratch),
            WeepBalance.ThunderCoreChainHopRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            currentWave + 1,
            visitedNpcs,
            waveStepsScratch
        );
        if (waveStepsScratch.Count == 0)
        {
            chainFinished = true;
            return;
        }

        currentWave++;
        waveCooldown = WeepBalance.ThunderCoreHopIntervalTicks;
        ApplyWaveSteps(caster, waveStepsScratch);
        if (waveCracklesEmitted < MaxWaveCracklesPerPulse)
        {
            waveCracklesEmitted++;
            WeepCueRouter.Emit(
                caster,
                WeepCueId.ThunderCoreStrike,
                waveStepsScratch[0].TargetPos,
                variant: (byte)waveCracklesEmitted
            );
        }

        Projectile.timeLeft = Math.Max(Projectile.timeLeft, MaxLifetime);
        if (Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;
    }

    private void ApplyWaveSteps(NaughtPlayer caster, List<ChainHitStep> steps)
    {
        frontier.Clear();
        DomainVfxQuality quality = ResolveVfxQuality();

        using var debuffSource = AttributedNpcDebuffSystem.EnterSource(
            caster.Player,
            DebuffRewardSource.ThunderCore
        );

        for (int i = 0; i < steps.Count; i++)
        {
            ChainHitStep step = steps[i];
            frontier.Add(new FrontierNode(step.TargetWhoAmI, step.TargetPos));
            if (!step.IsPrimary)
            {
                arcs.Add(
                    new ChainArc(
                        step.SourceWhoAmI,
                        step.TargetWhoAmI,
                        step.SourcePos,
                        step.TargetPos,
                        pulseAgeTicks,
                        step.WaveIndex
                    )
                );
                if (!Main.dedServ)
                    ThunderCoreChainRenderer.SpawnNodeSparks(
                        step.TargetPos,
                        isPrimary: false,
                        quality
                    );
            }

            if (step.TargetWhoAmI < 0 || step.TargetWhoAmI >= Main.maxNPCs)
                continue;

            NPC npc = Main.npc[step.TargetWhoAmI];
            if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                continue;

            int damage = damageBudget.AllocateDamage(step.AnchorWhoAmI, step.IsPrimary);
            if (damage <= 0)
                continue;

            int hitDir = npc.Center.X >= caster.Player.Center.X ? 1 : -1;
            int dealt = caster.StrikeNPC(
                npc,
                damage,
                hitDir,
                crit: null,
                knockBack: step.IsPrimary ? 6f : 3f,
                sourceProj: Projectile,
                isUltimate: true
            );
            if (dealt > 0 && npc.active)
            {
                AttributedNpcDebuffSystem.Apply(
                    caster.Player,
                    npc,
                    BuffID.Electrified,
                    WeepBalance.ThunderCoreElectrifiedDurationTicks,
                    DebuffRewardSource.ThunderCore
                );
            }
        }
    }

    private void RefreshLiveFrontierPositions()
    {
        for (int i = 0; i < frontier.Count; i++)
        {
            FrontierNode node = frontier[i];
            if (
                node.WhoAmI >= 0
                && node.WhoAmI < Main.maxNPCs
                && Main.npc[node.WhoAmI] is { active: true, life: > 0 } npc
            )
                frontier[i] = new FrontierNode(node.WhoAmI, npc.Center);
        }
    }

    private void PresentClientWave0Fx(Player? owner)
    {
        clientWave0FxPlayed = true;
        ThunderCoreChainRenderer.AddOwnerCameraPunch(owner, PrimaryPos);
        ThunderCoreChainRenderer.SpawnNodeSparks(PrimaryPos, isPrimary: true, ResolveVfxQuality());
    }

    private void PresentClientReplicaFx()
    {
        DomainVfxQuality quality = ResolveVfxQuality();
        if (wave0Executed && !clientWave0FxPlayed)
            PresentClientWave0Fx(CasterProjectile.GetCaster(Projectile));

        for (int i = 0; i < arcs.Count; i++)
        {
            ChainArc arc = arcs[i];
            if (clientSparkedNodes.Add((arc.WaveIndex, arc.TargetWhoAmI)))
            {
                Vector2 pos = ThunderCoreChainRenderer.ResolveLivePos(
                    arc.TargetWhoAmI,
                    arc.TargetPos
                );
                ThunderCoreChainRenderer.SpawnNodeSparks(pos, isPrimary: false, quality);
            }
        }
    }

    private void AddDynamicLighting()
    {
        float primaryFade = MathHelper.Clamp(1f - (pulseAgeTicks / (float)MaxLifetime), 0f, 1f);
        if (primaryFade > 0.05f)
        {
            Vector2 pos = ThunderCoreChainRenderer.ResolveLivePos(PrimaryWhoAmI, PrimaryPos);
            Lighting.AddLight(pos, new Vector3(0.55f, 0.16f, 0.78f) * primaryFade);
        }
    }

    private void EnsureSeed()
    {
        if (seed < 0f)
            seed = MathF.Abs((Projectile.identity * 0.6180339887f) % 1f);
    }

    private static DomainVfxQuality ResolveVfxQuality() =>
        WeepClientConfig.Instance?.DomainVfxQuality ?? DomainVfxQuality.Full;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        ThunderCoreChainRenderer.DrawPulse(
            PrimaryPos,
            PrimaryWhoAmI,
            PrimaryHitboxSize,
            soloCoronaActive,
            arcs,
            pulseAgeTicks,
            MaxLifetime,
            seed < 0f ? 0.5f : seed,
            ResolveVfxQuality()
        );
        return false;
    }
}
