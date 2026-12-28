using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private static uint nextGeneration;
    internal uint SpawnGeneration { get; private set; }
    private uint netRevision;
    private int syncedStacks,
        syncedTethers,
        syncedFallback,
        syncedOverlap,
        syncedOwner = -1;
    private float syncedCharge;
    private NaughtPlayer? contributor;
    private uint contributorSession;
    private readonly Dictionary<uint, byte> redOniBySession = new();

    private const int MalformedLogCooldownTicks = 300;
    private static uint lastMalformedLogTick;
    private static bool hasLoggedMalformed;

    public override void Unload() => ResetGenerations();

    private static void LogMalformedExtraAi(IOException error)
    {
        if (
            Main.netMode == NetmodeID.SinglePlayer
            || (
                hasLoggedMalformed
                && unchecked(WeepNet.Tick - lastMalformedLogTick) < MalformedLogCooldownTicks
            )
        )
            return;

        hasLoggedMalformed = true;
        lastMalformedLogTick = WeepNet.Tick;
        WeepModRuntime.Warn("Discarded malformed CrimsonKnotGlobalNpc extra-AI.", error);
    }

    internal static void ResetGenerations()
    {
        nextGeneration = 0;
        WeepNpcGeneration.ResetAll();
        lastMalformedLogTick = 0;
        hasLoggedMalformed = false;
        lastCrucibleOverlapFrame = uint.MaxValue;
        crucibleTouchedAnchors.Clear();
        crucibleActiveClones.Clear();
        uniqueDebuffScratch.Clear();
        witherShaderActive = false;
        witherShaderNpcIndex = -1;
        savedWitherBatch = null;
        savedWitherTechnique = null;
    }

    internal static void OnPlayerDisconnect(
        NaughtPlayer player,
        uint networkSession,
        uint debuffSession
    )
    {
        int slot = player.Player.whoAmI;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var data))
                continue;

            if (networkSession != 0)
                data.redOniBySession.Remove(networkSession);
            if (ReferenceEquals(data.contributor, player))
            {
                data.contributor = null;
                data.contributorSession = 0;
            }
            HandleCrucibleOwnerDisconnect(npc, data, slot);
            if (data.debuffOwners.Count > 0)
                PruneDebuffOwners(data.debuffOwners, player, debuffSession);
        }
    }

    internal static void HandleCrucibleOwnerDisconnect(NPC npc, CrimsonKnotGlobalNpc data, int slot)
    {
        data.crucibleOwners.Remove(slot);
        if (data.CrucibleOwnerWhoAmI == slot)
        {
            data.CrucibleOwnerWhoAmI = data.FindLowestValidCrucibleOwner();
            if (data.CrucibleOwnerWhoAmI < 0)
            {
                if (WeepNet.Authority)
                    ClearCrucibleOnAnchorAndSegments(
                        npc,
                        ModContent.BuffType<ShadowCrucibleDebuff>()
                    );
                else
                    data.ClearCrucibleState();
            }
        }
    }

    private static void PruneDebuffOwners(
        Dictionary<int, (NaughtPlayer Source, uint Session)> owners,
        NaughtPlayer player,
        uint debuffSession
    )
    {
        uniqueDebuffScratch.Clear();
        foreach (var (buffType, entry) in owners)
            if (ReferenceEquals(entry.Source, player) && entry.Session == debuffSession)
                uniqueDebuffScratch.Add(buffType);
        foreach (int buffType in uniqueDebuffScratch)
            owners.Remove(buffType);
        uniqueDebuffScratch.Clear();
    }

    internal void ResetEntityState()
    {
        netRevision = 0;
        syncedStacks = syncedTethers = syncedFallback = syncedOverlap = 0;
        syncedOwner = -1;
        syncedCharge = 0f;
        contributor = null;
        contributorSession = 0;
        redOniBySession.Clear();
        CrimsonKnotStacks = 0;
        PopTimer = 0;
        LastUpdatedFrame = ulong.MaxValue;
        MarionetteSharedDebuffs.Clear();
        MarionetteTetherCount = 0;
        MarionetteTetherAnchorSum = Vector2.Zero;
        CrucibleOverlapCount = 0;
        CrucibleOwnerWhoAmI = -1;
        CrucibleAccumulatedDot = 0f;
        CrucibleExposedThisCycle = false;
        CrucibleDisplayedChargeRatio = 0f;
        crucibleOwners.Clear();
        HighestObservedHpRatio = 0f;
        WitheredRiverFallbackTimer = 0;
        WitheredRiverVisualFade = 0f;
        WitheredRiverApplyFlash = 0f;
        debuffOwners.Clear();
        ResetKnotVisualState();
    }

    public override void SetDefaults(NPC npc)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ResetEntityState();
        SpawnGeneration = WeepNet.Authority ? ++nextGeneration : 0;
        WeepNpcGeneration.Set(npc.whoAmI, SpawnGeneration);
    }

    internal void MarkNetChanges(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        int fallback = WitheredRiverFallbackTimer;
        if (
            syncedStacks != CrimsonKnotStacks
            || syncedTethers != MarionetteTetherCount
            || (syncedFallback == 0) != (fallback == 0)
            || fallback > syncedFallback + 1
            || syncedOverlap != CrucibleOverlapCount
            || syncedOwner != CrucibleOwnerWhoAmI
            || Math.Abs(syncedCharge - CrucibleDisplayedChargeRatio) >= 0.05f
        )
        {
            npc.netUpdate = true;
            syncedCharge = CrucibleDisplayedChargeRatio;
        }
        syncedStacks = CrimsonKnotStacks;
        syncedTethers = MarionetteTetherCount;
        syncedFallback = fallback;
        syncedOverlap = CrucibleOverlapCount;
        syncedOwner = CrucibleOwnerWhoAmI;
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        ArgumentNullException.ThrowIfNull(binaryWriter);
        binaryWriter.Write(SpawnGeneration);
        binaryWriter.Write(++netRevision);
        binaryWriter.Write((byte)CrimsonKnotStacks);
        binaryWriter.Write(
            (byte)Math.Clamp(MarionetteTetherCount, 0, NaughtClone.MaxMarionetteClones)
        );
        binaryWriter.Write((ushort)Math.Clamp(WitheredRiverFallbackTimer, 0, ushort.MaxValue));
        binaryWriter.Write((byte)CrucibleOverlapCount);
        if ((uint)CrucibleOwnerWhoAmI < Main.maxPlayers)
        {
            var caster = Main.player[CrucibleOwnerWhoAmI].GetModPlayer<NaughtPlayer>();
            caster.EnsureSession();
            caster.WritePlayerRef(binaryWriter);
        }
        else
        {
            binaryWriter.Write(byte.MaxValue);
            binaryWriter.Write(0u);
        }
        binaryWriter.Write(CrucibleDisplayedChargeRatio);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(binaryReader);
        uint generation,
            revision;
        byte stacks,
            tethers,
            overlap;
        ushort fallback;
        NaughtPlayer? owner;
        uint session;
        float charge;
        try
        {
            generation = binaryReader.ReadUInt32();
            revision = binaryReader.ReadUInt32();
            stacks = binaryReader.ReadByte();
            tethers = binaryReader.ReadByte();
            fallback = binaryReader.ReadUInt16();
            overlap = binaryReader.ReadByte();
            owner = WeepNet.ReadPlayer(binaryReader, out session);
            charge = binaryReader.ReadSingle();
        }
        catch (IOException error)
        {
            LogMalformedExtraAi(error);
            return;
        }
        if (
            WeepNet.Authority
            || generation == 0
            || stacks > MaxKnotStacks
            || tethers > NaughtClone.MaxMarionetteClones
            || overlap > NaughtClone.MaxCrucibleClones
            || !float.IsFinite(charge)
            || charge is < 0f or > 1f
            || (
                generation == SpawnGeneration
                    ? !WeepNet.Newer(revision, netRevision)
                    : SpawnGeneration != 0 && !WeepNet.Newer(generation, SpawnGeneration)
            )
        )
            return;

        bool gainedStacks =
            !WeepNet.Authority
            && !Main.dedServ
            && npc.active
            && SpawnGeneration == generation
            && stacks > CrimsonKnotStacks;
        if (stacks != CrimsonKnotStacks)
            PopTimer = MaxPopTimer;
        if (fallback > WitheredRiverFallbackTimer + 1)
            WitheredRiverApplyFlash = 1f;
        if (SpawnGeneration != generation)
            ResetKnotVisualState();
        SpawnGeneration = generation;
        WeepNpcGeneration.Set(npc.whoAmI, generation);
        netRevision = revision;
        CrimsonKnotStacks = stacks;
        MarionetteTetherCount = tethers;
        WitheredRiverFallbackTimer = fallback;
        CrucibleOverlapCount = overlap;
        CrucibleOwnerWhoAmI =
            owner != null && owner.MatchesActiveSession(session) ? owner.Player.whoAmI : -1;
        CrucibleDisplayedChargeRatio = charge;
        if (gainedStacks)
        {
            Vector2 center = ComputeAnchorWorldPosition(npc, out bool isBoss);
            SpawnKnotGainParticles(center, KnotVisualPolicy.ComputeVisualRadius(isBoss), -1);
        }
    }

    private void SetContributor(NaughtPlayer player)
    {
        contributor = player;
        contributorSession = player?.DebuffSession ?? 0;
    }

    internal int CrimsonKnotStacks;
    public const int MaxKnotStacks = 9;

    internal int PopTimer;
    public const int MaxPopTimer = 16;

    internal ulong LastUpdatedFrame = ulong.MaxValue;

    // Shadow Marionette 1-hop debuff sharing, tether count, and leash centroid tracking
    internal readonly HashSet<int> MarionetteSharedDebuffs = new HashSet<int>();
    internal int MarionetteTetherCount;
    internal Vector2 MarionetteTetherAnchorSum = Vector2.Zero;

    // Shadow Crucible DoT furnace & cycle detonation tracking (persisted on resolved anchor)
    internal int CrucibleOverlapCount;
    internal int CrucibleOwnerWhoAmI = -1;
    internal float CrucibleAccumulatedDot;
    internal bool CrucibleExposedThisCycle;
    internal float CrucibleDisplayedChargeRatio;
    private readonly HashSet<int> crucibleOwners = new();

    private static uint lastCrucibleOverlapFrame = uint.MaxValue;
    private static readonly HashSet<int> crucibleTouchedAnchors = new HashSet<int>();
    private static readonly List<NaughtClone> crucibleActiveClones = new List<NaughtClone>();
    private static readonly HashSet<int> uniqueDebuffScratch = new HashSet<int>();

    // Mark of the Red Oni boss HP milestone tracking (per resolved boss anchor)
    internal float HighestObservedHpRatio;
    public static readonly float[] RedOniThresholds = { 0.75f, 0.50f, 0.25f };

    // Scourge of the Withered River fallback tracking (for buff-immune targets) & visual animation state
    internal int WitheredRiverFallbackTimer;
    internal float WitheredRiverVisualFade;
    internal float WitheredRiverApplyFlash;

    private static bool witherShaderActive;
    private static int witherShaderNpcIndex = -1;

    private readonly Dictionary<int, (NaughtPlayer Source, uint Session)> debuffOwners = new();

    public static void AddKnot(
        NPC target,
        int count = 1,
        NaughtPlayer? source = null,
        Vector2? visualPos = null
    )
    {
        if (!WeepNet.Authority || target == null || !target.active || count <= 0)
            return;

        NPC anchor = ResolveKnotAnchor(target) ?? target;
        if (!anchor.active)
            return;

        if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData))
            return;

        if (source != null)
            knotData.SetContributor(source);
        knotData.AddCrimsonKnot(anchor, count, source?.Player.whoAmI ?? -1, visualPos);
    }

    internal void AddCrimsonKnot(NPC anchor, int count, int naughtOwner, Vector2? visualPos = null)
    {
        if (!WeepNet.Authority || count <= 0)
            return;

        CrimsonKnotStacks = Math.Clamp(CrimsonKnotStacks + count, 0, MaxKnotStacks);
        PopTimer = MaxPopTimer;

        if (Main.dedServ)
            return;

        bool isBoss;
        Vector2 center;
        if (visualPos is { } pos)
        {
            isBoss = IsKnotBoss(anchor);
            center = pos;
        }
        else
        {
            center = ComputeAnchorWorldPosition(anchor, out isBoss);
        }

        if (center != Vector2.Zero)
            SpawnKnotGainParticles(
                center,
                KnotVisualPolicy.ComputeVisualRadius(isBoss),
                naughtOwner
            );
    }

    private static Vector2 SampleHaloParticle(
        float flowerRadius,
        float minRadiusScale,
        float maxRadiusScale,
        out Vector2 radial
    ) =>
        KnotVisualPolicy.ComputeHaloOffset(
            Main.rand.NextFloat(MathHelper.TwoPi),
            flowerRadius,
            minRadiusScale,
            maxRadiusScale,
            Main.rand.NextFloat(),
            out radial
        );

    private void SpawnKnotGainParticles(Vector2 flowerCenter, float flowerRadius, int naughtOwner)
    {
        int sparkCount =
            CrimsonKnotVisualTuning.GainSparkBaseCount
            + CrimsonKnotStacks * CrimsonKnotVisualTuning.GainSparkPerStackCount;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 offset = SampleHaloParticle(
                flowerRadius,
                CrimsonKnotVisualTuning.GainSparkMinRadiusScale,
                CrimsonKnotVisualTuning.GainSparkMaxRadiusScale,
                out Vector2 radial
            );
            Vector2 vel =
                radial
                * Main.rand.NextFloat(
                    CrimsonKnotVisualTuning.GainSparkSpeedMin,
                    CrimsonKnotVisualTuning.GainSparkSpeedMax
                );
            Color col = Main.rand.NextBool()
                ? CrimsonKnotVisualTuning.GainSparkVioletColor
                : CrimsonKnotVisualTuning.GainSparkCrimsonColor;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                naughtOwner,
                flowerCenter + offset,
                vel,
                col,
                CrimsonKnotVisualTuning.GainSparkScale
            );
        }

        if (CrimsonKnotStacks < CrimsonKnotVisualTuning.GainPetalMinStacks)
            return;

        for (int p = 0; p < CrimsonKnotVisualTuning.GainPetalCount; p++)
        {
            Vector2 offset = SampleHaloParticle(
                flowerRadius,
                CrimsonKnotVisualTuning.GainPetalMinRadiusScale,
                CrimsonKnotVisualTuning.GainPetalMaxRadiusScale,
                out Vector2 radial
            );
            Vector2 pVel =
                radial
                    * Main.rand.NextFloat(
                        CrimsonKnotVisualTuning.GainPetalOutwardSpeedMin,
                        CrimsonKnotVisualTuning.GainPetalOutwardSpeedMax
                    )
                - Vector2.UnitY * CrimsonKnotVisualTuning.GainPetalUpwardBias;
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                naughtOwner,
                flowerCenter + offset,
                pVel,
                CrimsonKnotVisualTuning.GainPetalColor,
                CrimsonKnotVisualTuning.GainPetalScale
            );
        }
    }

    public void ClearCrimsonKnot()
    {
        CrimsonKnotStacks = 0;
    }

    public int DetonateKnots(int maxToDetonate)
    {
        if (!WeepNet.Authority || CrimsonKnotStacks <= 0)
            return 0;

        int count = Math.Min(CrimsonKnotStacks, maxToDetonate);
        CrimsonKnotStacks -= count;
        PopTimer = MaxPopTimer;
        return count;
    }

    public void PruneExpiredMarionetteDebuffs(NPC npc)
    {
        if (MarionetteSharedDebuffs.Count == 0 || npc == null || !npc.active)
            return;

        MarionetteSharedDebuffs.RemoveWhere(type => !npc.HasBuff(type));
    }

    internal void ForgetDebuffOwner(int debuffType) => debuffOwners.Remove(debuffType);

    public static NPC? ResolveKnotAnchor(NPC? npc)
    {
        if (npc == null || !npc.active)
            return null;

        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active)
            return Main.npc[npc.realLife];

        return npc;
    }

    public static bool IsVanillaEoWSegment(NPC npc)
    {
        return npc != null
            && npc.realLife < 0
            && (
                npc.type == NPCID.EaterofWorldsHead
                || npc.type == NPCID.EaterofWorldsBody
                || npc.type == NPCID.EaterofWorldsTail
            );
    }

    public static bool IsBossTarget(NPC npc)
    {
        if (npc == null || !npc.active)
            return false;

        if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || IsVanillaEoWSegment(npc))
            return true;

        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC anchor = Main.npc[npc.realLife];
            if (anchor.active && (anchor.boss || NPCID.Sets.ShouldBeCountedAsBoss[anchor.type]))
                return true;
        }

        return false;
    }
}
