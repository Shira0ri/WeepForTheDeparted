using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Systems;

internal static class PassingShoreAnomalyTimeline
{
    internal enum RitePhase : byte
    {
        Idle = 0,
        EventHorizonPull = 1,
        HorizonParting = 2,
        ManifestationClaim = 3,
        Dissolution = 4,
        ShimmerReclaim = 5,
    }

    internal enum AnomalyAccess : byte
    {
        Hidden = 0,
        FirstClaim = 1,
        OwnerReclaim = 2,
    }

    internal readonly record struct Ownership(bool OwnsNaught, bool OwnsSignature);

    internal readonly record struct RewardMask(bool GrantNaught, bool GrantSignature)
    {
        internal bool Any => GrantNaught || GrantSignature;
    }

    internal readonly record struct RiteEvaluation(
        RitePhase Phase,
        float NormalizedProgress,
        float CameraWeight,
        float SwellScale,
        float PullIntensity,
        float ItemEmergeProgress,
        float FlareIntensity,
        float DissolveProgress,
        bool ShouldGrantReward,
        bool IsComplete,
        bool ShouldApplyNonBossImmunity,
        bool ShouldDeceleratePlayer,
        bool ShouldTriggerWindupSound,
        bool ShouldTriggerUnsheathSound,
        bool ShouldTriggerResurgeSound,
        bool ShouldTriggerSheathSound
    );

    internal struct RiteLease
    {
        internal int ActivePlayerWhoAmI;
        internal string ActiveCharacterGuid;
        internal bool IsReclaim;
        internal int LeaseAgeTicks;

        internal static RiteLease Empty =>
            new()
            {
                ActivePlayerWhoAmI = -1,
                ActiveCharacterGuid = string.Empty,
                IsReclaim = false,
                LeaseAgeTicks = 0,
            };

        internal readonly bool IsActive => ActivePlayerWhoAmI >= 0;

        internal bool TryAcquire(
            int playerWhoAmI,
            string characterGuid,
            bool isReclaim,
            bool worldLocked,
            bool worldClaimed,
            string worldOwnerId,
            bool bossActive
        )
        {
            if (
                !worldLocked
                || bossActive
                || playerWhoAmI < 0
                || string.IsNullOrEmpty(characterGuid)
            )
                return false;

            if (ActivePlayerWhoAmI >= 0 && ActivePlayerWhoAmI != playerWhoAmI)
                return false;

            if (isReclaim)
            {
                if (
                    !worldClaimed
                    || string.IsNullOrEmpty(worldOwnerId)
                    || !string.Equals(worldOwnerId, characterGuid, StringComparison.Ordinal)
                )
                    return false;
            }
            else if (worldClaimed)
            {
                return false;
            }

            ActivePlayerWhoAmI = playerWhoAmI;
            ActiveCharacterGuid = characterGuid;
            IsReclaim = isReclaim;
            LeaseAgeTicks = 0;
            return true;
        }

        internal readonly bool CanComplete(
            int playerWhoAmI,
            string characterGuid,
            bool isReclaim,
            bool bossActive
        ) =>
            !bossActive
            && ActivePlayerWhoAmI == playerWhoAmI
            && IsReclaim == isReclaim
            && !string.IsNullOrEmpty(characterGuid)
            && string.Equals(ActiveCharacterGuid, characterGuid, StringComparison.Ordinal);

        internal bool TickAndShouldRelease(bool holderStillValid, bool bossActive)
        {
            if (!IsActive)
                return false;

            LeaseAgeTicks++;
            if (
                bossActive
                || !holderStillValid
                || LeaseAgeTicks > PassingShoreAnomalyTuning.RiteLeaseTimeoutTicks
            )
            {
                Release();
                return true;
            }

            return false;
        }

        internal void Release()
        {
            ActivePlayerWhoAmI = -1;
            ActiveCharacterGuid = string.Empty;
            IsReclaim = false;
            LeaseAgeTicks = 0;
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct PhaseCurve(
        RitePhase Phase,
        float CameraWeight,
        float SwellScale,
        float PullIntensity,
        float ItemEmerge,
        float FlareIntensity,
        float Dissolve
    );

    internal static AnomalyAccess EvaluateAccess(
        bool worldLocked,
        bool worldClaimed,
        string worldOwnerId,
        string playerCharacterGuid,
        Ownership ownership
    )
    {
        if (!worldLocked)
            return AnomalyAccess.Hidden;

        if (!worldClaimed)
            return AnomalyAccess.FirstClaim;

        if (
            string.IsNullOrEmpty(worldOwnerId)
            || string.IsNullOrEmpty(playerCharacterGuid)
            || !string.Equals(worldOwnerId, playerCharacterGuid, StringComparison.Ordinal)
        )
            return AnomalyAccess.Hidden;

        return !ownership.OwnsNaught || !ownership.OwnsSignature
            ? AnomalyAccess.OwnerReclaim
            : AnomalyAccess.Hidden;
    }

    internal readonly record struct MpRiteAbortContext(
        bool IsMultiplayerClient,
        bool RiteIsReclaim,
        bool RewardSent,
        int RiteTick,
        int MyPlayerWhoAmI,
        string MyCharacterGuid,
        int ActiveRitePlayer,
        bool WorldClaimed,
        string WorldOwnerId,
        int CurrentSyncRevision,
        int RiteStartSyncRevision
    );

    internal static bool ShouldAbortMultiplayerRite(in MpRiteAbortContext ctx)
    {
        if (
            !ctx.RiteIsReclaim
            && ctx.WorldClaimed
            && !string.Equals(ctx.WorldOwnerId, ctx.MyCharacterGuid, StringComparison.Ordinal)
        )
            return true;

        if (!ctx.IsMultiplayerClient || ctx.RewardSent)
            return false;

        if (ctx.ActiveRitePlayer >= 0 && ctx.ActiveRitePlayer != ctx.MyPlayerWhoAmI)
            return true;

        if (
            ctx.CurrentSyncRevision > ctx.RiteStartSyncRevision
            && ctx.ActiveRitePlayer != ctx.MyPlayerWhoAmI
        )
            return true;

        return ctx.RiteTick > PassingShoreAnomalyTuning.MpLeaseConfirmTimeoutTicks
            && ctx.ActiveRitePlayer != ctx.MyPlayerWhoAmI;
    }

    internal static RewardMask ResolveRewards(bool worldClaimed, bool isOwner, Ownership ownership)
    {
        if (!worldClaimed)
            return new RewardMask(GrantNaught: true, GrantSignature: true);

        if (isOwner)
            return new RewardMask(
                GrantNaught: !ownership.OwnsNaught,
                GrantSignature: !ownership.OwnsSignature
            );

        return default;
    }

    internal static float ComputeProximityBlend(
        float distancePx,
        bool bossActive,
        float dissolveProgress
    )
    {
        if (bossActive || !float.IsFinite(distancePx))
            return 0f;

        float outer = PassingShoreAnomalyTuning.AtmosphereOuterRadiusPx;
        float inner = PassingShoreAnomalyTuning.AtmosphereInnerRadiusPx;
        float t = Math.Clamp((outer - distancePx) / Math.Max(1f, outer - inner), 0f, 1f);
        float smooth = t * t * (3f - 2f * t);
        return smooth * Math.Clamp(1f - dissolveProgress, 0f, 1f);
    }

    internal static RiteEvaluation EvaluateRite(int tick, bool isReclaim)
    {
        if (tick <= 0)
            return new RiteEvaluation(
                Phase: RitePhase.Idle,
                NormalizedProgress: 0f,
                CameraWeight: 0f,
                SwellScale: 1f,
                PullIntensity: 0f,
                ItemEmergeProgress: 0f,
                FlareIntensity: 0f,
                DissolveProgress: 0f,
                ShouldGrantReward: false,
                IsComplete: false,
                ShouldApplyNonBossImmunity: false,
                ShouldDeceleratePlayer: false,
                ShouldTriggerWindupSound: false,
                ShouldTriggerUnsheathSound: false,
                ShouldTriggerResurgeSound: false,
                ShouldTriggerSheathSound: false
            );

        return isReclaim ? EvaluateReclaim(tick) : EvaluateFirstClaim(tick);
    }

    private static RiteEvaluation EvaluateReclaim(int tick)
    {
        int duration = PassingShoreAnomalyTuning.ReclaimDurationTicks;
        float norm = Math.Clamp((float)tick / duration, 0f, 1f);
        float flare = MathF.Sin(Math.Clamp(norm / 0.65f, 0f, 1f) * MathF.PI) * 0.72f;
        float dissolve = SmoothStep(0.55f, 1f, norm);
        float swell = 1f + 0.16f * MathF.Sin(norm * MathF.PI);
        float emerge =
            norm < 0.65f ? SmoothStep(0.05f, 0.50f, norm) : 1f - SmoothStep(0.65f, 0.90f, norm);

        return new RiteEvaluation(
            Phase: RitePhase.ShimmerReclaim,
            NormalizedProgress: norm,
            CameraWeight: 0f,
            SwellScale: swell,
            PullIntensity: 0.45f * (1f - dissolve),
            ItemEmergeProgress: emerge,
            FlareIntensity: flare,
            DissolveProgress: dissolve,
            ShouldGrantReward: tick == PassingShoreAnomalyTuning.ReclaimGrantTick,
            IsComplete: tick >= duration,
            ShouldApplyNonBossImmunity: false,
            ShouldDeceleratePlayer: false,
            ShouldTriggerWindupSound: false,
            ShouldTriggerUnsheathSound: false,
            ShouldTriggerResurgeSound: tick == 1,
            ShouldTriggerSheathSound: false
        );
    }

    private static RiteEvaluation EvaluateFirstClaim(int tick)
    {
        int p1 = PassingShoreAnomalyTuning.Phase1EndTick;
        int p2 = PassingShoreAnomalyTuning.Phase2EndTick;
        int p3 = PassingShoreAnomalyTuning.Phase3EndTick;
        int dur = PassingShoreAnomalyTuning.FirstClaimDurationTicks;
        PhaseCurve curve = EvaluateFirstClaimCurve(tick, p1, p2, p3, dur);
        bool preDissolve = tick < p3;

        return new RiteEvaluation(
            Phase: curve.Phase,
            NormalizedProgress: Math.Clamp((float)tick / dur, 0f, 1f),
            CameraWeight: curve.CameraWeight,
            SwellScale: curve.SwellScale,
            PullIntensity: curve.PullIntensity,
            ItemEmergeProgress: curve.ItemEmerge,
            FlareIntensity: curve.FlareIntensity,
            DissolveProgress: curve.Dissolve,
            ShouldGrantReward: tick == PassingShoreAnomalyTuning.ClaimGrantTick,
            IsComplete: tick >= dur,
            ShouldApplyNonBossImmunity: preDissolve,
            ShouldDeceleratePlayer: preDissolve,
            ShouldTriggerWindupSound: tick == 1,
            ShouldTriggerUnsheathSound: tick == p1,
            ShouldTriggerResurgeSound: tick == p2,
            ShouldTriggerSheathSound: tick == p3
        );
    }

    private static PhaseCurve EvaluateFirstClaimCurve(int tick, int p1, int p2, int p3, int dur)
    {
        float camMax = PassingShoreAnomalyTuning.CameraFocusWeightMax;
        if (tick < p1)
        {
            float ease = SmoothStep(0f, 1f, (float)tick / p1);
            return new PhaseCurve(
                RitePhase.EventHorizonPull,
                camMax * ease,
                1f + 0.10f * ease,
                0.25f + 0.75f * ease,
                0f,
                0f,
                0f
            );
        }

        if (tick < p2)
        {
            float local = (float)(tick - p1) / (p2 - p1);
            float ease = SmoothStep(0f, 1f, local);
            return new PhaseCurve(
                RitePhase.HorizonParting,
                camMax,
                1.10f + 0.26f * ease,
                1f - 0.25f * local,
                ease,
                0.12f * ease,
                0f
            );
        }

        if (tick < p3)
        {
            float local = (float)(tick - p2) / (p3 - p2);
            return new PhaseCurve(
                RitePhase.ManifestationClaim,
                camMax,
                1.36f - 0.12f * local,
                0.75f * (1f - local),
                1f - SmoothStep(0.35f, 1f, local),
                MathF.Sin(local * MathF.PI),
                0f
            );
        }

        float dissolveEase = SmoothStep(
            0f,
            1f,
            Math.Clamp((float)(tick - p3) / (dur - p3), 0f, 1f)
        );
        return new PhaseCurve(
            RitePhase.Dissolution,
            camMax * (1f - dissolveEase),
            MathHelper.Lerp(1.24f, 0.25f, dissolveEase),
            0f,
            0f,
            0f,
            dissolveEase
        );
    }

    internal static Ownership ScanPlayerOwnership(
        Player? player,
        int naughtType,
        int signatureType,
        Item? clientMouseItem,
        bool includeClientMouseItem,
        Item[]? worldItems = null
    )
    {
        if (player is null)
            return default;

        bool hasNaught = false;
        bool hasSignature = false;

        ScanArray(player.inventory, naughtType, signatureType, ref hasNaught, ref hasSignature);
        ScanArray(player.armor, naughtType, signatureType, ref hasNaught, ref hasSignature);

        if (player.Loadouts is { } loadouts)
        {
            for (int i = 0; i < loadouts.Length; i++)
            {
                ScanArray(
                    loadouts[i]?.Armor,
                    naughtType,
                    signatureType,
                    ref hasNaught,
                    ref hasSignature
                );
            }
        }

        ScanArray(player.bank?.item, naughtType, signatureType, ref hasNaught, ref hasSignature);
        ScanArray(player.bank2?.item, naughtType, signatureType, ref hasNaught, ref hasSignature);
        ScanArray(player.bank3?.item, naughtType, signatureType, ref hasNaught, ref hasSignature);
        ScanArray(player.bank4?.item, naughtType, signatureType, ref hasNaught, ref hasSignature);
        ScanSingleItem(
            player.trashItem,
            naughtType,
            signatureType,
            ref hasNaught,
            ref hasSignature
        );

        if (includeClientMouseItem)
            ScanSingleItem(
                clientMouseItem,
                naughtType,
                signatureType,
                ref hasNaught,
                ref hasSignature
            );

        ScanActiveWorldItems(
            worldItems,
            naughtType,
            signatureType,
            ref hasNaught,
            ref hasSignature
        );

        return new Ownership(hasNaught, hasSignature);
    }

    private static void ScanActiveWorldItems(
        Item[]? worldItems,
        int naughtType,
        int signatureType,
        ref bool hasNaught,
        ref bool hasSignature
    )
    {
        if (worldItems is null || (hasNaught && hasSignature))
            return;

        int limit = Math.Min(Main.maxItems, worldItems.Length);
        for (int i = 0; i < limit; i++)
        {
            Item? item = worldItems[i];
            if (item is not { active: true, stack: > 0 })
                continue;

            ScanSingleItem(item, naughtType, signatureType, ref hasNaught, ref hasSignature);
            if (hasNaught && hasSignature)
                return;
        }
    }

    private static void ScanArray(
        Item[]? items,
        int naughtType,
        int signatureType,
        ref bool hasNaught,
        ref bool hasSignature
    )
    {
        if (items is null || (hasNaught && hasSignature))
            return;

        for (int i = 0; i < items.Length; i++)
        {
            ScanSingleItem(items[i], naughtType, signatureType, ref hasNaught, ref hasSignature);
            if (hasNaught && hasSignature)
                return;
        }
    }

    private static void ScanSingleItem(
        Item? item,
        int naughtType,
        int signatureType,
        ref bool hasNaught,
        ref bool hasSignature
    )
    {
        if (item is null || item.stack <= 0)
            return;

        if (naughtType > 0 && item.type == naughtType)
            hasNaught = true;
        if (signatureType > 0 && item.type == signatureType)
            hasSignature = true;
    }

    private static float SmoothStep(float edge0, float edge1, float value)
    {
        float t = Math.Clamp((value - edge0) / Math.Max(1e-5f, edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
