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
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private static uint nextGeneration;
    internal uint SpawnGeneration { get; private set; }
    private readonly CrimsonKnotNetCodec netCodec = new();
    internal readonly CrimsonKnotCrucibleController Crucible = new();
    internal readonly CrimsonKnotMarionetteController Marionette = new();
    internal readonly CrimsonKnotPresentationBridge KnotVisual = new();
    private NaughtPlayer? contributor;
    private uint contributorSession;
    private readonly Dictionary<uint, byte> redOniBySession = new();

    public override void Load() =>
        WeepNpcGeneration.SetResolver(static npc =>
            npc.TryGetGlobalNPC(out CrimsonKnotGlobalNpc g) ? g.SpawnGeneration : 0u
        );

    public override void Unload()
    {
        WeepNpcGeneration.SetResolver(null);
        ResetGenerations();
    }

    internal static void ResetGenerations()
    {
        nextGeneration = 0;
        CrimsonKnotNetCodec.ResetStatics();
        CrimsonKnotCrucibleController.ResetStatics();
        CrimsonKnotDebuffCoordinator.ResetStatics();
        CrimsonKnotTargeting.ResetScratch();
        CrimsonKnotPresentationBridge.ResetStatics();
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
            data.Crucible.HandleOwnerDisconnect(
                npc,
                slot,
                WeepNet.Authority,
                static ownerSlot => TryGetValidCrucibleOwner(ownerSlot, out _),
                ClearCrucibleOnAnchorAndSegments
            );
            if (data.debuffOwners.Count > 0)
                CrimsonKnotDebuffCoordinator.PruneOwners(data.debuffOwners, player, debuffSession);
        }
    }

    internal void ResetEntityState()
    {
        netCodec.Reset();
        contributor = null;
        contributorSession = 0;
        redOniBySession.Clear();
        CrimsonKnotStacks = PopTimer = 0;
        LastUpdatedFrame = ulong.MaxValue;
        Marionette.Reset();
        Crucible.ClearState();
        HighestObservedHpRatio = 0f;
        WitheredRiverFallbackTimer = 0;
        WitheredRiverVisualFade = WitheredRiverApplyFlash = 0f;
        debuffOwners.Clear();
        KnotVisual.Reset();
    }

    public override void SetDefaults(NPC npc)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ResetEntityState();
        SpawnGeneration = WeepNet.Authority ? ++nextGeneration : 0;
    }

    private CrimsonKnotNetCodec.Snapshot BuildNetSnapshot() =>
        new(
            CrimsonKnotStacks,
            Marionette.TetherCount,
            WitheredRiverFallbackTimer,
            Crucible.OverlapCount,
            Crucible.OwnerWhoAmI,
            Crucible.DisplayedChargeRatio
        );

    internal void MarkNetChanges(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        CrimsonKnotNetCodec.Snapshot snapshot = BuildNetSnapshot();
        if (netCodec.ShouldMarkNetUpdate(in snapshot))
            npc.netUpdate = true;
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        ArgumentNullException.ThrowIfNull(binaryWriter);
        CrimsonKnotNetCodec.Snapshot snapshot = BuildNetSnapshot();
        int ownerWhoAmI = Crucible.OwnerWhoAmI;
        netCodec.WriteExtraAi(
            binaryWriter,
            SpawnGeneration,
            in snapshot,
            ownerWhoAmI >= 0 && (uint)ownerWhoAmI < Main.maxPlayers
                ? writer =>
                {
                    var caster = Main.player[ownerWhoAmI].GetModPlayer<NaughtPlayer>();
                    caster.EnsureSession();
                    caster.WritePlayerRef(writer);
                }
                : static writer =>
                {
                    writer.Write(byte.MaxValue);
                    writer.Write(0u);
                }
        );
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(binaryReader);
        NaughtPlayer? owner = null;
        uint session = 0;
        var context = new CrimsonKnotNetCodec.ReadContext(
            WeepNet.Authority,
            Main.netMode == NetmodeID.SinglePlayer,
            SpawnGeneration,
            WeepNet.Tick,
            reader => owner = WeepNet.ReadPlayer(reader, out session),
            WeepNet.Newer
        );
        if (
            !netCodec.TryReadExtraAi(
                binaryReader,
                MaxKnotStacks,
                in context,
                out CrimsonKnotNetCodec.Payload payload
            )
        )
            return;

        bool gainedStacks =
            !WeepNet.Authority
            && !Main.dedServ
            && npc.active
            && SpawnGeneration == payload.Generation
            && payload.Stacks > CrimsonKnotStacks;
        if (payload.Stacks != CrimsonKnotStacks)
            PopTimer = MaxPopTimer;
        if (payload.Fallback > WitheredRiverFallbackTimer + 1)
            WitheredRiverApplyFlash = 1f;
        if (SpawnGeneration != payload.Generation)
            KnotVisual.Reset();
        SpawnGeneration = payload.Generation;
        netCodec.AcceptRevision(payload.Revision);
        CrimsonKnotStacks = payload.Stacks;
        Marionette.TetherCount = payload.Tethers;
        WitheredRiverFallbackTimer = payload.Fallback;
        Crucible.OverlapCount = payload.Overlap;
        Crucible.OwnerWhoAmI =
            owner != null && owner.MatchesActiveSession(session) ? owner.Player.whoAmI : -1;
        Crucible.DisplayedChargeRatio = payload.Charge;
        if (gainedStacks)
            CrimsonKnotPresentationBridge.SpawnKnotGainParticlesOnReplica(
                npc,
                CrimsonKnotStacks,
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
        if (!anchor.active || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData))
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

        if (!Main.dedServ)
            CrimsonKnotPresentationBridge.SpawnKnotGainParticlesForAnchor(
                anchor,
                CrimsonKnotStacks,
                naughtOwner,
                IsUltPresented(),
                visualPos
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

    internal int MarionetteTetherCount => Marionette.TetherCount;
    internal Vector2 MarionetteTetherAnchorSum => Marionette.TetherAnchorSum;
    internal int CrucibleOverlapCount => Crucible.OverlapCount;

    internal void ClearMarionetteTetherAccumulation() => Marionette.ClearTetherAccumulation();

    internal void RecordMarionetteTether(Vector2 anchorCenter)
    {
        Marionette.TetherCount++;
        Marionette.TetherAnchorSum += anchorCenter;
    }

    internal bool HasMarionetteSharedDebuff(int debuffType) =>
        Marionette.SharedDebuffs.Contains(debuffType);

    internal void MarkMarionetteSharedDebuff(int debuffType) =>
        Marionette.SharedDebuffs.Add(debuffType);

    public void PruneExpiredMarionetteDebuffs(NPC npc) => Marionette.PruneExpiredDebuffs(npc);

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

        var callbacks = new CrimsonKnotMarionetteController.SharedHitCallbacks(
            (target, sharedDmg) =>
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
                ),
            pos => WeepCueRouter.Emit(naughtPlayer, WeepCueId.MarionetteSharedHitSpark, pos)
        );
        CrimsonKnotMarionetteController.PropagateDamage(
            sourceNpc,
            naughtPlayer.Player.whoAmI,
            damageDone,
            isTrueUltimateStrike,
            TryReadMarionetteClone,
            in callbacks
        );
    }

    internal static bool TryReadMarionetteClone(
        Projectile projectile,
        out int ownerSlot,
        out Player? owner,
        out List<WeepNpcRef> tethers
    )
    {
        if (
            projectile.type == WeepProjectileKinds.NaughtCloneType
            && projectile.ModProjectile is NaughtClone clone
        )
        {
            ownerSlot = CasterProjectile.Slot(projectile);
            owner = clone.Owner;
            tethers = clone.MarionetteTetherNPCs;
            return true;
        }

        ownerSlot = -1;
        owner = null;
        tethers = null!;
        return false;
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
