using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>
/// Eidolon EX (Horizon's Severance) Follow-Up ATK projectile:
/// Phase 0 (Wave): autonomous overhead afterimage slash launches a lightly-homing spatial wave.
/// Phase 1 (Split): wave crashes into target, splits the dimension to reveal Domain space,
/// deals 1 AoE True Ultimate hit + 6 staggered random bounce hits, and grants +1 Slashed Dream
/// and +1 Crimson Knot on the highest-knot target in range.
/// </summary>
public sealed partial class NaughtExWave : WeepProjectile, WeepBalance.IDomainEligibleProjectile
{
    public const int PhaseWave = 0;
    public const int PhaseSplit = 1;
    public const float InitialSpeed = 34f;
    public const float WaveHalfWidth = 64f;

    private const int WaveMaxTicks = 16;
    private const int SplitDurationTicks = 38;
    private const int AfterimageDurationTicks = 14;
    private const float HomingTurnRateRad = 0.14f;
    private const float ImpactSnapRadiusPx = 56f;
    private const int BounceStartTick = 4;
    private const int BounceIntervalTicks = 3;

    private static readonly List<NPC> candidateScratch = new(32);
    private static readonly HashSet<int> seenAnchorScratch = new(32);

    public override string Texture => "ChrysosLib/Assets/Textures/SlashBrush01";

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.NaughtExWave | WeepBalance.ProjectileKind.TrueUltimateStrike;

    private Player? Owner => CasterProjectile.GetCaster(Projectile);

    public int Phase
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    private int TargetNpcIndex
    {
        get => (int)Projectile.ai[1];
        set => Projectile.ai[1] = value;
    }

    public DomainEligibilityParams DomainEligibilityParams { get; set; }
    internal bool DomainRed { get; set; }

    private uint targetGeneration;
    private Vector2 slashOrigin;
    private float slashAimAngle;
    private Vector2 targetLastPos;
    private float seed;
    private int age;
    private int splitTimer;
    private int bouncesFired;
    private bool initialized;
    private bool launchCuePlayed;
    private bool splitCuePlayed;

    internal void InitializeFollowUp(
        Vector2 origin,
        int targetWhoAmI,
        Vector2 targetCenter,
        bool domainRed
    )
    {
        slashOrigin = origin;
        TargetNpcIndex = targetWhoAmI;
        targetGeneration = WeepNpcRef.Of(targetWhoAmI).Generation;
        targetLastPos = targetCenter;
        Vector2 toTarget = targetCenter - origin;
        slashAimAngle =
            toTarget.LengthSquared() > 0.01f
                ? toTarget.ToRotation()
                : Projectile.velocity.ToRotation();
        DomainRed = domainRed;
        seed = Main.rand.NextFloat();
        Phase = PhaseWave;
        Projectile.rotation = slashAimAngle;
        Projectile.timeLeft = WaveMaxTicks + SplitDurationTicks + 4;
        initialized = true;
        Projectile.netUpdate = true;
    }

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write((byte)(DomainRed ? 1 : 0));
        writer.Write((byte)Math.Clamp(Phase, PhaseWave, PhaseSplit));
        writer.Write(slashOrigin.X);
        writer.Write(slashOrigin.Y);
        writer.Write(slashAimAngle);
        writer.Write(targetLastPos.X);
        writer.Write(targetLastPos.Y);
        writer.Write(seed);
        writer.Write(targetGeneration);
        writer.Write((ushort)Math.Clamp(splitTimer, 0, SplitDurationTicks));
        writer.Write((ushort)Math.Clamp(age, 0, ushort.MaxValue));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        byte red = reader.ReadByte();
        byte phase = reader.ReadByte();
        float ox = reader.ReadSingle();
        float oy = reader.ReadSingle();
        float aim = reader.ReadSingle();
        float tx = reader.ReadSingle();
        float ty = reader.ReadSingle();
        float syncedSeed = reader.ReadSingle();
        uint generation = reader.ReadUInt32();
        ushort receivedSplitTimer = reader.ReadUInt16();
        ushort receivedAge = reader.ReadUInt16();
        if (
            !accepted
            || red > 1
            || phase > PhaseSplit
            || !float.IsFinite(ox)
            || !float.IsFinite(oy)
            || !float.IsFinite(aim)
            || !float.IsFinite(tx)
            || !float.IsFinite(ty)
            || !float.IsFinite(syncedSeed)
            || receivedSplitTimer > SplitDurationTicks
        )
            return;

        DomainRed = red != 0;
        Phase = phase;
        slashOrigin = new Vector2(ox, oy);
        slashAimAngle = aim;
        targetLastPos = new Vector2(tx, ty);
        seed = syncedSeed;
        targetGeneration = generation;
        splitTimer = receivedSplitTimer;
        age = receivedAge;
        if (phase == PhaseSplit)
            Projectile.timeLeft = ResolveSplitCueTimeLeft(receivedSplitTimer, SplitDurationTicks);
        initialized = true;
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = WaveMaxTicks + SplitDurationTicks + 4;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
    }

    public override bool? CanHitNPC(NPC target) => false;

    public override void AI()
    {
        if (!initialized)
        {
            slashOrigin = Projectile.Center;
            slashAimAngle = Projectile.velocity.ToRotation();
            targetLastPos = Projectile.Center + slashAimAngle.ToRotationVector2() * 320f;
            seed = NormalizeSeed((Projectile.identity * 0.618f) % 1f);
            initialized = true;
        }

        if (!launchCuePlayed && !Main.dedServ)
        {
            launchCuePlayed = true;
            NaughtExWaveRenderer.PlayLaunchAudio(slashOrigin);
        }

        age++;

        if (Phase == PhaseWave)
            UpdateWavePhase();
        else
            UpdateSplitPhase();
    }

    private void UpdateWavePhase()
    {
        NPC? target = ResolveLiveTarget();
        if (target != null)
            targetLastPos = target.Center;

        Vector2 desiredPoint =
            target != null ? target.Hitbox.ClosestPointInRect(Projectile.Center) : targetLastPos;
        Vector2 toTarget = desiredPoint - Projectile.Center;
        float distSq = toTarget.LengthSquared();

        if (distSq > 1f)
        {
            float currentAngle = Projectile.velocity.ToRotation();
            float desiredAngle = toTarget.ToRotation();
            float nextAngle = currentAngle.AngleTowards(desiredAngle, HomingTurnRateRad);
            float speed = MathF.Max(InitialSpeed * 0.85f, Projectile.velocity.Length());
            Projectile.velocity = nextAngle.ToRotationVector2() * speed;
        }

        if (Projectile.velocity.LengthSquared() > 0.01f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        NaughtExWaveRenderer.SpawnWaveTrailParticles(
            CasterProjectile.Slot(Projectile),
            Projectile.Center,
            Projectile.rotation,
            WaveHalfWidth,
            DomainRed
        );

        if (!WeepNet.Authority)
            return;

        bool hitTarget =
            distSq <= ImpactSnapRadiusPx * ImpactSnapRadiusPx
            || (target != null && Projectile.Hitbox.Intersects(target.Hitbox));
        if (hitTarget || age >= WaveMaxTicks)
            EnterSplitPhase(target != null ? target.Center : Projectile.Center);
    }

    private void EnterSplitPhase(Vector2 impactPos)
    {
        Phase = PhaseSplit;
        splitTimer = 0;
        bouncesFired = 0;
        Projectile.Center = impactPos;
        Projectile.velocity = Vector2.Zero;
        Projectile.timeLeft = SplitDurationTicks;
        Projectile.netUpdate = true;

        ExecuteDimensionalSplitAoe();
    }

    private void UpdateSplitPhase()
    {
        Projectile.velocity = Vector2.Zero;

        if (!splitCuePlayed && !Main.dedServ)
        {
            splitCuePlayed = true;
            Projectile.timeLeft = ResolveSplitCueTimeLeft(splitTimer, SplitDurationTicks);
            NaughtExWaveRenderer.PlaySplitAudioAndJuice(Owner, Projectile.Center, slashAimAngle);
            NaughtExWaveRenderer.SpawnDomainSplitSparks(
                CasterProjectile.Slot(Projectile),
                Projectile.Center,
                SplitDurationTicks
            );
        }

        NaughtExWaveRenderer.UpdateDomainSplitLight(
            Projectile.Center,
            splitTimer,
            SplitDurationTicks
        );

        if (
            WeepNet.Authority
            && splitTimer >= BounceStartTick
            && (splitTimer - BounceStartTick) % BounceIntervalTicks == 0
            && bouncesFired < WeepBalance.Active.ExFollowUpBounceCount
        )
        {
            ExecuteRandomBounceHit();
            bouncesFired++;
        }

        splitTimer++;
        if (splitTimer >= SplitDurationTicks)
            Projectile.Kill();
    }

    private void ExecuteDimensionalSplitAoe()
    {
        if (!WeepNet.Authority || Owner is not { } owner || !CanOwnerExecuteSplit(owner))
            return;

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        NaughtBalanceProfile profile = WeepBalance.Active;
        List<NPC> targets;
        try
        {
            CollectValidSplitTargets(profile.ExFollowUpRiftRadiusPx);
            if (candidateScratch.Count == 0)
                return;
            targets = new List<NPC>(candidateScratch);
        }
        finally
        {
            candidateScratch.Clear();
            seenAnchorScratch.Clear();
        }

        int aoeDamage = naughtPlayer.GetNaughtDamage(profile.ExFollowUpAoeMult);
        int hitCount = 0;
        NPC? bestKnotTarget = null;
        int bestKnots = -1;
        bool bestIsBoss = false;
        int bestLifeMax = -1;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < targets.Count; i++)
        {
            NPC target = targets[i];
            if (!TryApplySplitAoeHit(owner, naughtPlayer, target, aoeDamage, i))
                continue;

            hitCount++;
            if (target.active)
                UpdateHighestKnotCandidate(
                    target,
                    ref bestKnotTarget,
                    ref bestKnots,
                    ref bestIsBoss,
                    ref bestLifeMax,
                    ref bestDistSq
                );
        }

        if (hitCount > 0)
        {
            naughtPlayer.AddSlashedDream(1);
            if (bestKnotTarget != null && bestKnotTarget.active)
                CrimsonKnotGlobalNpc.AddKnot(bestKnotTarget, 1, naughtPlayer);
        }
    }

    private bool TryApplySplitAoeHit(
        Player owner,
        NaughtPlayer naughtPlayer,
        NPC target,
        int aoeDamage,
        int index
    )
    {
        if (!target.active)
            return false;

        int hitDir = target.Center.X >= Projectile.Center.X ? 1 : -1;
        int dealt = naughtPlayer.StrikeNPC(
            target,
            aoeDamage,
            hitDirection: hitDir,
            knockBack: 4f,
            damageVariation: true,
            sourceProj: Projectile,
            isUltimate: true
        );
        if (dealt <= 0)
            return false;

        DismemberNet.TriggerMiniCut(
            owner,
            target,
            slashAimAngle + ((index & 1) == 0 ? 0.55f : -0.55f),
            24,
            WeepBalance.SureHitMiniCutHoldTicks
        );
        return true;
    }

    private void UpdateHighestKnotCandidate(
        NPC target,
        ref NPC? bestTarget,
        ref int bestKnots,
        ref bool bestIsBoss,
        ref int bestLifeMax,
        ref float bestDistSq
    )
    {
        int knots = target.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
            ? knotData.CrimsonKnotStacks
            : 0;
        bool isBoss = CrimsonKnotGlobalNpc.IsBossTarget(target);
        float distSq = Vector2.DistanceSquared(Projectile.Center, target.Center);

        bool isBetter =
            bestTarget == null
            || knots > bestKnots
            || (knots == bestKnots && isBoss && !bestIsBoss)
            || (knots == bestKnots && isBoss == bestIsBoss && target.lifeMax > bestLifeMax)
            || (
                knots == bestKnots
                && isBoss == bestIsBoss
                && target.lifeMax == bestLifeMax
                && distSq < bestDistSq
            );
        if (!isBetter)
            return;

        bestTarget = target;
        bestKnots = knots;
        bestIsBoss = isBoss;
        bestLifeMax = target.lifeMax;
        bestDistSq = distSq;
    }

    private void ExecuteRandomBounceHit()
    {
        if (!WeepNet.Authority || Owner is not { } owner || !CanOwnerExecuteSplit(owner))
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        NPC target;
        try
        {
            CollectValidSplitTargets(profile.ExFollowUpRiftRadiusPx);
            if (candidateScratch.Count == 0)
                return;

            target = candidateScratch[Main.rand.Next(candidateScratch.Count)];
        }
        finally
        {
            candidateScratch.Clear();
            seenAnchorScratch.Clear();
        }

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        int bounceDamage = naughtPlayer.GetNaughtDamage(profile.ExFollowUpBounceMult);
        int hitDir = target.Center.X >= Projectile.Center.X ? 1 : -1;
        int dealt = naughtPlayer.StrikeNPC(
            target,
            bounceDamage,
            hitDirection: hitDir,
            knockBack: 2f,
            damageVariation: true,
            sourceProj: Projectile,
            isUltimate: true
        );
        if (dealt <= 0)
            return;

        float cutAngle = slashAimAngle + (bouncesFired % 2 == 0 ? 0.72f : -0.72f);
        DismemberNet.TriggerMiniCut(
            owner,
            target,
            cutAngle,
            18,
            WeepBalance.SureHitMiniCutHoldTicks
        );
    }

    private void CollectValidSplitTargets(float radiusPx)
    {
        candidateScratch.Clear();
        seenAnchorScratch.Clear();
        float radiusSq = radiusPx * radiusPx;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.lifeMax <= 5 || !IsEligibleSplitTarget(npc))
                continue;

            NPC anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc) ?? npc;
            if (!IsEligibleSplitTarget(anchor) || !seenAnchorScratch.Add(anchor.whoAmI))
                continue;

            Vector2 closest = anchor.Hitbox.ClosestPointInRect(Projectile.Center);
            if (Vector2.DistanceSquared(Projectile.Center, closest) <= radiusSq)
                candidateScratch.Add(anchor);
        }
    }

    private static bool IsEligibleSplitTarget(NPC npc) =>
        npc.active && !npc.dontTakeDamage && (!npc.immortal || npc.type == NPCID.TargetDummy);

    private NPC? ResolveLiveTarget()
    {
        int idx = TargetNpcIndex;
        if (idx < 0 || idx >= Main.maxNPCs)
            return null;

        NPC npc = Main.npc[idx];
        return MatchesTarget(
            npc,
            targetGeneration,
            npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration
        )
            ? npc
            : null;
    }

    internal static int ResolveSplitCueTimeLeft(int splitTimer, int splitDurationTicks) =>
        Math.Max(1, splitDurationTicks - Math.Max(0, splitTimer));

    internal static bool CanOwnerExecuteSplit(Player? owner) =>
        owner is { active: true, dead: false, ghost: false };

    internal static float NormalizeSeed(float value) => value < 0f ? value + 1f : value;

    private static bool MatchesTarget(NPC npc, uint expectedGeneration, uint actualGeneration) =>
        npc.active
        && !npc.friendly
        && expectedGeneration != 0
        && expectedGeneration == actualGeneration;
}
