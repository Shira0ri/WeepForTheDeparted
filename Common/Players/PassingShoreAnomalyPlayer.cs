using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

public sealed class PassingShoreAnomalyPlayer : ModPlayer
{
    internal const string TagCharacterGuid = "PassingShoreCharacterGuid";
    internal const string TagClaimedNaught = "PassingShoreClaimedNaught";
    internal const string TagClaimedSignature = "PassingShoreClaimedSignature";
    internal const string TagHeardWhisper = "PassingShoreHeardShoreWhisper";
    internal const string TagDiscovered = "PassingShoreDiscoveredAnomaly";
    private const string JoinWhisperKey = "Mods.WeepForTheDeparted.PassingShoreAnomaly.JoinWhisper";

    internal string CharacterGuid { get; private set; } = string.Empty;
    internal bool ClaimedNaught { get; private set; }
    internal bool ClaimedSignature { get; private set; }
    internal bool HeardShoreWhisper { get; private set; }
    internal bool DiscoveredAnomaly { get; private set; }

    private bool riteActive;
    private bool riteIsReclaim;
    private bool riteRewardSent;
    private int riteTick;
    private int riteStartSyncRevision;
    private float cameraWeight;
    private int whisperDelayTicks;
    private int ownershipScanCooldown;
    private PassingShoreAnomalyTimeline.Ownership cachedOwnership;
    private int nonBossImmunityTimer;
    private int dispersionTick;
    private int dispersionSeed;

    public override void Initialize()
    {
        CharacterGuid = Guid.NewGuid().ToString("N");
        ClaimedNaught = false;
        ClaimedSignature = false;
        HeardShoreWhisper = false;
        DiscoveredAnomaly = false;
        ResetTransientState();
    }

    public override void SaveData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        WritePlayerTag(tag);
    }

    public override void LoadData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ReadPlayerTag(tag);
    }

    internal void WritePlayerTag(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        EnsureCharacterGuid();
        tag[TagCharacterGuid] = CharacterGuid;
        tag[TagClaimedNaught] = (byte)(ClaimedNaught ? 1 : 0);
        tag[TagClaimedSignature] = (byte)(ClaimedSignature ? 1 : 0);
        tag[TagHeardWhisper] = (byte)(HeardShoreWhisper ? 1 : 0);
        tag[TagDiscovered] = (byte)(DiscoveredAnomaly ? 1 : 0);
    }

    internal void ReadPlayerTag(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        string loadedGuid = PassingShoreAnomalyAuthority.SanitizeOwnerId(
            tag.GetString(TagCharacterGuid)
        );
        CharacterGuid = string.IsNullOrEmpty(loadedGuid)
            ? Guid.NewGuid().ToString("N")
            : loadedGuid;
        ClaimedNaught = PassingShoreAnomalyAuthority.ReadFlag(tag, TagClaimedNaught);
        ClaimedSignature = PassingShoreAnomalyAuthority.ReadFlag(tag, TagClaimedSignature);
        HeardShoreWhisper = PassingShoreAnomalyAuthority.ReadFlag(tag, TagHeardWhisper);
        DiscoveredAnomaly = PassingShoreAnomalyAuthority.ReadFlag(tag, TagDiscovered);
        ResetTransientState();
    }

    public override void OnEnterWorld()
    {
        EnsureCharacterGuid();
        ResetTransientState();
        whisperDelayTicks = PassingShoreAnomalyTuning.JoinWhisperDelayTicks;
    }

    public override void OnRespawn() => ResetTransientState();

    public override void PlayerDisconnect()
    {
        PassingShoreAnomalyAuthority.OnPlayerLeftOrDied(Player.whoAmI);
        ResetTransientState();
    }

    public override void Kill(
        double damage,
        int hitDirection,
        bool pvp,
        PlayerDeathReason damageSource
    )
    {
        PassingShoreAnomalyAuthority.OnPlayerLeftOrDied(Player.whoAmI);
        AbortLocalRite(notifyAuthority: false);
        nonBossImmunityTimer = 0;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (
            IsNonBossRiteProtectionActive()
            && npc is not null
            && !ChrysosTargeting.IsBossTarget(npc)
        )
            return false;

        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (IsNonBossRiteProtectionActive())
            return false;

        return base.CanBeHitByProjectile(proj);
    }

    public override bool ImmuneTo(
        PlayerDeathReason damageSource,
        int cooldownCounter,
        bool dodgeable
    )
    {
        if (IsNonBossRiteProtectionActive())
            return true;

        return base.ImmuneTo(damageSource, cooldownCounter, dodgeable);
    }

    public override void PostUpdateEquips()
    {
        if (IsNonBossRiteProtectionActive())
            Player.noKnockback = true;
    }

    public override void PreUpdateMovement()
    {
        if (!riteActive || riteIsReclaim || PassingShoreAnomalyAuthority.AnyBossActive())
            return;

        PassingShoreAnomalyTimeline.RiteEvaluation eval = PassingShoreAnomalyTimeline.EvaluateRite(
            riteTick,
            isReclaim: false
        );
        if (eval.ShouldDeceleratePlayer)
            Player.velocity.X *= PassingShoreAnomalyTuning.HorizontalDecelFactor;
    }

    public override void PostUpdate()
    {
        if (nonBossImmunityTimer > 0)
            nonBossImmunityTimer--;

        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        EnsureCharacterGuid();
        if (
            PassingShoreAnomalyAuthority.IsClaimed
            && string.Equals(
                PassingShoreAnomalyAuthority.OwnerId,
                CharacterGuid,
                StringComparison.Ordinal
            )
        )
        {
            ClaimedNaught = true;
            ClaimedSignature = true;
        }

        if (dispersionTick > 0)
        {
            dispersionTick++;
            if (dispersionTick > PassingShoreAnomalyTuning.DispersionDurationTicks)
                dispersionTick = 0;
        }

        RefreshLocalOwnershipIfDue();
        TickJoinWhisper();

        bool bossActive = PassingShoreAnomalyAuthority.AnyBossActive();
        PassingShoreAnomalyTimeline.AnomalyAccess access =
            PassingShoreAnomalyTimeline.EvaluateAccess(
                PassingShoreAnomalyAuthority.IsLocked,
                PassingShoreAnomalyAuthority.IsClaimed,
                PassingShoreAnomalyAuthority.OwnerId,
                CharacterGuid,
                cachedOwnership
            );

        Vector2 anchor = PassingShoreAnomalyAuthority.WorldAnchor;
        float distancePx = PassingShoreAnomalyAuthority.IsLocked
            ? Vector2.Distance(Player.Center, anchor)
            : float.PositiveInfinity;

        if (
            access != PassingShoreAnomalyTimeline.AnomalyAccess.Hidden
            && distancePx <= PassingShoreAnomalyTuning.DiscoveryRadiusPx
        )
            DiscoveredAnomaly = true;

        if (riteActive)
            TickActiveRite(anchor, distancePx, bossActive);
        else
            TryStartRiteFromInput(access, anchor, distancePx, bossActive);

        cameraWeight = PassingShoreAnomalyPresenter.AdvanceCameraWeight(
            cameraWeight,
            riteActive,
            riteIsReclaim,
            riteTick,
            bossActive
        );
        PassingShoreAnomalyPresenter.PublishSnapshot(
            new PassingShoreAnomalyPresenter.PresentationInputs(
                Player: Player,
                Access: access,
                Anchor: anchor,
                MouseWorld: Main.MouseWorld,
                DistancePx: distancePx,
                BossActive: bossActive,
                RiteActive: riteActive,
                RiteIsReclaim: riteIsReclaim,
                RiteTick: riteTick,
                DiscoveredAnomaly: DiscoveredAnomaly,
                Ownership: cachedOwnership,
                DispersionTick: dispersionTick,
                DispersionSeed: dispersionSeed
            )
        );
    }

    public override void ModifyScreenPosition() =>
        PassingShoreAnomalyPresenter.ApplyCameraFocus(Player, cameraWeight);

    private bool IsNonBossRiteProtectionActive() =>
        nonBossImmunityTimer > 0 && !PassingShoreAnomalyAuthority.AnyBossActive();

    private void EnsureCharacterGuid()
    {
        if (string.IsNullOrEmpty(CharacterGuid))
            CharacterGuid = Guid.NewGuid().ToString("N");
    }

    private void ResetTransientState()
    {
        riteActive = false;
        riteIsReclaim = false;
        riteRewardSent = false;
        riteTick = 0;
        riteStartSyncRevision = 0;
        cameraWeight = 0f;
        whisperDelayTicks = 0;
        ownershipScanCooldown = 0;
        nonBossImmunityTimer = 0;
        dispersionTick = 0;
    }

    private void RefreshLocalOwnershipIfDue()
    {
        if (ownershipScanCooldown > 0)
        {
            ownershipScanCooldown--;
            return;
        }

        ownershipScanCooldown = PassingShoreAnomalyTuning.OwnershipScanIntervalTicks;
        cachedOwnership = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            Player,
            WeepProjectileKinds.NaughtItemType,
            WeepProjectileKinds.SignatureItemType,
            Main.mouseItem,
            includeClientMouseItem: true,
            Main.item
        );
    }

    private void TickJoinWhisper()
    {
        if (HeardShoreWhisper || !PassingShoreAnomalyAuthority.WorldSyncReceived)
            return;

        if (PassingShoreAnomalyAuthority.IsClaimed)
            return;

        if (cachedOwnership.OwnsNaught)
        {
            HeardShoreWhisper = true;
            return;
        }

        if (whisperDelayTicks > 0)
        {
            whisperDelayTicks--;
            return;
        }

        Main.NewText(Language.GetTextValue(JoinWhisperKey), PassingShoreAnomalyTuning.WhisperColor);
        HeardShoreWhisper = true;
    }

    private void TryStartRiteFromInput(
        PassingShoreAnomalyTimeline.AnomalyAccess access,
        Vector2 anchor,
        float distancePx,
        bool bossActive
    )
    {
        if (
            access == PassingShoreAnomalyTimeline.AnomalyAccess.Hidden
            || bossActive
            || Player.dead
            || Player.ghost
            || Player.mouseInterface
            || Player.itemAnimation > 0
            || Player.channel
            || distancePx > PassingShoreAnomalyTuning.InteractRadiusPx
        )
            return;

        int activeLease = PassingShoreAnomalyAuthority.ActiveRitePlayer;
        if (activeLease >= 0 && activeLease != Player.whoAmI)
            return;

        if (
            Vector2.Distance(Main.MouseWorld, anchor) > PassingShoreAnomalyTuning.HoverHitRadiusPx
            || !Main.mouseRight
            || !Main.mouseRightRelease
        )
            return;

        int startSyncRevision = PassingShoreAnomalyAuthority.SyncRevision;
        if (
            !PassingShoreAnomalyAuthority.RequestRiteAction(
                PassingShoreAnomalyAuthority.RiteActionKind.StartRite,
                Player,
                CharacterGuid
            )
        )
            return;

        riteActive = true;
        riteIsReclaim = access == PassingShoreAnomalyTimeline.AnomalyAccess.OwnerReclaim;
        riteRewardSent = false;
        riteTick = 0;
        riteStartSyncRevision = startSyncRevision;
        Main.mouseRightRelease = false;
    }

    private void TickActiveRite(Vector2 anchor, float distancePx, bool bossActive)
    {
        bool mpRejectedOrLost = PassingShoreAnomalyTimeline.ShouldAbortMultiplayerRite(
            new PassingShoreAnomalyTimeline.MpRiteAbortContext(
                IsMultiplayerClient: Main.netMode == NetmodeID.MultiplayerClient,
                RiteIsReclaim: riteIsReclaim,
                RewardSent: riteRewardSent,
                RiteTick: riteTick,
                MyPlayerWhoAmI: Player.whoAmI,
                MyCharacterGuid: CharacterGuid,
                ActiveRitePlayer: PassingShoreAnomalyAuthority.ActiveRitePlayer,
                WorldClaimed: PassingShoreAnomalyAuthority.IsClaimed,
                WorldOwnerId: PassingShoreAnomalyAuthority.OwnerId,
                CurrentSyncRevision: PassingShoreAnomalyAuthority.SyncRevision,
                RiteStartSyncRevision: riteStartSyncRevision
            )
        );
        if (
            bossActive
            || Player.dead
            || Player.ghost
            || mpRejectedOrLost
            || distancePx > PassingShoreAnomalyTuning.RiteAbortDistancePx
        )
        {
            AbortLocalRite(notifyAuthority: !mpRejectedOrLost);
            return;
        }

        riteTick++;
        PassingShoreAnomalyTimeline.RiteEvaluation eval = PassingShoreAnomalyTimeline.EvaluateRite(
            riteTick,
            riteIsReclaim
        );

        PassingShoreAnomalyPresenter.PlayBeatAudio(in eval, anchor);

        if (eval.ShouldApplyNonBossImmunity)
            nonBossImmunityTimer = PassingShoreAnomalyTuning.RiteImmunityGraceTicks;

        if (eval.ShouldGrantReward)
            DispatchRiteRewardGrant();

        if (eval.IsComplete)
        {
            riteActive = false;
            riteIsReclaim = false;
            riteRewardSent = false;
            riteTick = 0;
        }
    }

    private void DispatchRiteRewardGrant()
    {
        riteRewardSent = true;
        PassingShoreAnomalyAuthority.RiteActionKind grantAction = riteIsReclaim
            ? PassingShoreAnomalyAuthority.RiteActionKind.ReclaimMissing
            : PassingShoreAnomalyAuthority.RiteActionKind.CompleteClaim;
        bool isMpClient = Main.netMode == NetmodeID.MultiplayerClient;
        if (PassingShoreAnomalyAuthority.RequestRiteAction(grantAction, Player, CharacterGuid))
        {
            if (!isMpClient)
            {
                ClaimedNaught = true;
                ClaimedSignature = true;
            }

            ownershipScanCooldown = 0;
            dispersionTick = 1;
            dispersionSeed++;
        }
        else if (!isMpClient)
        {
            AbortLocalRite(notifyAuthority: false);
        }
    }

    private void AbortLocalRite(bool notifyAuthority)
    {
        if (!riteActive)
            return;

        riteActive = false;
        riteIsReclaim = false;
        riteRewardSent = false;
        riteTick = 0;
        nonBossImmunityTimer = 0;
        if (notifyAuthority)
        {
            PassingShoreAnomalyAuthority.RequestRiteAction(
                PassingShoreAnomalyAuthority.RiteActionKind.AbortRite,
                Player,
                CharacterGuid
            );
        }
    }
}
