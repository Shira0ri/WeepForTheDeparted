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
    private static readonly List<int> pruneDebuffScratch = new();

    public override void Load() =>
        WeepNpcGeneration.SetResolver(static npc =>
            npc.TryGetGlobalNPC(out CrimsonKnotGlobalNpc g) ? g.SpawnGeneration : 0u
        );

    public override void Unload()
    {
        WeepNpcGeneration.SetResolver(null);
        ResetGenerations();
    }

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
        lastMalformedLogTick = 0;
        hasLoggedMalformed = false;
        lastCrucibleOverlapFrame = uint.MaxValue;
        crucibleTouchedAnchors.Clear();
        crucibleActiveClones.Clear();
        pruneDebuffScratch.Clear();
        CrimsonKnotTargeting.ResetScratch();
        CrimsonKnotSpriteRenderer.ResetWitherRenderer();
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

    private static void PruneDebuffOwners(
        Dictionary<int, (NaughtPlayer Source, uint Session)> owners,
        NaughtPlayer player,
        uint debuffSession
    )
    {
        pruneDebuffScratch.Clear();
        foreach (var (buffType, entry) in owners)
            if (ReferenceEquals(entry.Source, player) && entry.Session == debuffSession)
                pruneDebuffScratch.Add(buffType);
        foreach (int buffType in pruneDebuffScratch)
            owners.Remove(buffType);
        pruneDebuffScratch.Clear();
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
        CrimsonKnotStacks = PopTimer = MarionetteTetherCount = CrucibleOverlapCount = 0;
        LastUpdatedFrame = ulong.MaxValue;
        MarionetteSharedDebuffs.Clear();
        MarionetteTetherAnchorSum = Vector2.Zero;
        CrucibleOwnerWhoAmI = -1;
        CrucibleAccumulatedDot = CrucibleDisplayedChargeRatio = HighestObservedHpRatio = 0f;
        CrucibleExposedThisCycle = false;
        crucibleOwners.Clear();
        WitheredRiverFallbackTimer = 0;
        WitheredRiverVisualFade = WitheredRiverApplyFlash = 0f;
        debuffOwners.Clear();
        ResetKnotVisualState();
    }

    public override void SetDefaults(NPC npc)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ResetEntityState();
        SpawnGeneration = WeepNet.Authority ? ++nextGeneration : 0;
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
            (byte)Math.Clamp(MarionetteTetherCount, 0, WeepBalance.MaxMarionetteClones)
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
            || tethers > WeepBalance.MaxMarionetteClones
            || overlap > WeepBalance.MaxCrucibleClones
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
        netRevision = revision;
        CrimsonKnotStacks = stacks;
        MarionetteTetherCount = tethers;
        WitheredRiverFallbackTimer = fallback;
        CrucibleOverlapCount = overlap;
        CrucibleOwnerWhoAmI =
            owner != null && owner.MatchesActiveSession(session) ? owner.Player.whoAmI : -1;
        CrucibleDisplayedChargeRatio = charge;
        if (gainedStacks)
            CrimsonKnotCharmFx.SpawnKnotGainParticles(
                CrimsonKnotCharmFx.ComputeAnchorWorldPosition(npc, out bool isBoss),
                isBoss,
                CrimsonKnotStacks,
                -1,
                IsUltPresented()
            );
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

    internal readonly HashSet<int> MarionetteSharedDebuffs = new();
    internal int MarionetteTetherCount;
    internal Vector2 MarionetteTetherAnchorSum = Vector2.Zero;

    internal int CrucibleOverlapCount;
    internal int CrucibleOwnerWhoAmI = -1;
    internal float CrucibleAccumulatedDot;
    internal bool CrucibleExposedThisCycle;
    internal float CrucibleDisplayedChargeRatio;
    private readonly HashSet<int> crucibleOwners = new();

    internal float HighestObservedHpRatio;
    public static readonly float[] RedOniThresholds = { 0.75f, 0.50f, 0.25f };

    internal int WitheredRiverFallbackTimer;
    internal float WitheredRiverVisualFade;
    internal float WitheredRiverApplyFlash;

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

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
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

        bool isBoss = CrimsonKnotTargeting.IsKnotBoss(anchor);
        Vector2 center = visualPos
            ?? CrimsonKnotCharmFx.ComputeAnchorWorldPosition(anchor, out isBoss);

        if (center != Vector2.Zero)
            CrimsonKnotCharmFx.SpawnKnotGainParticles(
                center,
                isBoss,
                CrimsonKnotStacks,
                naughtOwner,
                IsUltPresented()
            );
    }

    public void ClearCrimsonKnot() => CrimsonKnotStacks = 0;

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

    public static NPC? ResolveKnotAnchor(NPC? npc) => CrimsonKnotTargeting.ResolveKnotAnchor(npc);

    public static bool IsVanillaEoWSegment(NPC npc) =>
        CrimsonKnotTargeting.IsVanillaEoWSegment(npc);

    public static bool IsBossTarget(NPC npc) => CrimsonKnotTargeting.IsBossTarget(npc);

    public static IReadOnlyList<NPC> FindTopHpEnemies(
        Vector2 searchOrigin,
        int count,
        float maxDistance = 1800f,
        int excludeWhoAmI = -1
    ) =>
        CrimsonKnotTargeting.FindTopHpEnemies(
            searchOrigin,
            count,
            maxDistance,
            excludeWhoAmI,
            static anchor =>
                anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
                && knotData.CrimsonKnotStacks >= MaxKnotStacks
        );
}
