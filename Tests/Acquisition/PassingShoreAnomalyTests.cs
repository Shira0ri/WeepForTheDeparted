using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Items.Accessories;
using WeepForTheDeparted.Content.Items.Debug;
using WeepForTheDeparted.Content.Items.Weapons;
using AnomalyAccess = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyTimeline.AnomalyAccess;
using OceanSide = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyPlacement.OceanSide;
using Ownership = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyTimeline.Ownership;
using RenderQuality = WeepForTheDeparted.Common.Visuals.PassingShoreAnomalyRenderer.RenderQuality;
using RewardMask = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyTimeline.RewardMask;
using RiteEvaluation = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyTimeline.RiteEvaluation;
using RiteLease = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyTimeline.RiteLease;
using RitePhase = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyTimeline.RitePhase;
using TileProbe = WeepForTheDeparted.Common.Systems.PassingShoreAnomalyPlacement.TileProbe;

namespace WeepForTheDeparted.Tests;

internal static class PassingShoreAnomalyTests
{
    private const int FakeNaughtType = 9101;
    private const int FakeSignatureType = 9102;

    internal static void Run()
    {
        TestRecipesRemovedAndLocalizationClean();
        TestOuterOceanDetectionAndWorldSizes();
        TestSinglePerWorldLockInvariance();
        TestHighestWaterTileAndFallbacks();
        TestFirstClaimRiteTimeline();
        TestReclaimAndBossSuppression();
        TestDeepOwnershipScan();
        TestEligibilityAndRewardMasks();
        TestMultiplayerRiteLease();
        TestAuthoritativeRiteProximityAndLeaseRelease();
        TestTagAndNetRoundTrips();
        TestVisualSnapshotAndQualityTiers();
        TestDispersionTailPresentationSnapshot();
    }

    private static void TestRecipesRemovedAndLocalizationClean()
    {
        AssertNoRecipeOverride(typeof(Naught));
        AssertNoRecipeOverride(typeof(AlongThePassingShore));
        AssertNoRecipeOverride(typeof(NihilityDebugItem));

        string tuningPath = Path.Combine(
            FindRepoRoot(),
            "Common",
            "Tuning",
            "WeepLightConeTuning.cs"
        );
        Check(File.Exists(tuningPath), $"Missing tuning file at {tuningPath}");
        string tuningSource = File.ReadAllText(tuningPath);
        Check(
            !tuningSource.Contains("RecipeSilk", StringComparison.Ordinal)
                && !tuningSource.Contains("RecipeFallenStars", StringComparison.Ordinal)
                && !tuningSource.Contains("RecipeIronBars", StringComparison.Ordinal)
                && !tuningSource.Contains("RecipeRubies", StringComparison.Ordinal),
            "Unused Recipe* constants must be removed from WeepLightConeTuning.cs."
        );

        string hjsonPath = Path.Combine(
            AppContext.BaseDirectory,
            "Localization",
            "en-US_Mods.WeepForTheDeparted.hjson"
        );
        Check(File.Exists(hjsonPath), $"Missing localization file at {hjsonPath}");
        string raw = File.ReadAllText(hjsonPath);
        Check(!raw.Contains('\r', StringComparison.Ordinal), "HJSON must remain LF-only.");
        Check(
            !raw.Contains("Conditions.SinglePlayerOnly", StringComparison.Ordinal),
            "Removed Conditions.SinglePlayerOnly key must not exist in HJSON."
        );
        Check(
            raw.Contains(
                "WeaponAcquisition: Found at the black-hole anomaly over the outer Ocean",
                StringComparison.Ordinal
            ),
            "WeaponAcquisition must reference the outer Ocean black-hole anomaly."
        );
        Check(
            raw.Contains(
                "Acquisition: Claimed alongside Naught at the outer Ocean black-hole anomaly",
                StringComparison.Ordinal
            ),
            "LightCone.Acquisition must reference the outer Ocean black-hole anomaly."
        );
        Check(
            raw.Contains("JoinWhisper:", StringComparison.Ordinal)
                && raw.Contains("PromptClaim:", StringComparison.Ordinal)
                && raw.Contains("PromptReclaim:", StringComparison.Ordinal)
                && raw.Contains("MapMarker: Silent Horizon", StringComparison.Ordinal),
            "PassingShoreAnomaly localization keys must all be present."
        );
    }

    private static void AssertNoRecipeOverride(Type itemType)
    {
        MethodInfo? addRecipes = itemType.GetMethod(
            nameof(ModItem.AddRecipes),
            BindingFlags.Instance | BindingFlags.Public
        );
        Check(
            addRecipes is not null && addRecipes.DeclaringType == typeof(ModItem),
            $"{itemType.Name} must not override AddRecipes()."
        );
    }

    private static void TestOuterOceanDetectionAndWorldSizes()
    {
        (int MaxX, int MaxY, double Surface)[] worlds =
        [
            (4200, 1200, 340.0),
            (6400, 1800, 500.0),
            (8400, 2400, 680.0),
        ];

        for (int i = 0; i < worlds.Length; i++)
        {
            var (maxX, _, surface) = worlds[i];
            OceanSide left = PassingShoreAnomalyPlacement.TryDetectOuterOceanSide(
                new Vector2(200f * 16f, (float)(surface - 40.0) * 16f),
                maxX,
                surface
            );
            Check(left == OceanSide.Left, $"Expected Left side on {maxX}-wide world.");

            OceanSide right = PassingShoreAnomalyPlacement.TryDetectOuterOceanSide(
                new Vector2((maxX - 200f) * 16f, (float)(surface - 30.0) * 16f),
                maxX,
                surface
            );
            Check(right == OceanSide.Right, $"Expected Right side on {maxX}-wide world.");

            OceanSide center = PassingShoreAnomalyPlacement.TryDetectOuterOceanSide(
                new Vector2(maxX * 0.5f * 16f, (float)(surface - 30.0) * 16f),
                maxX,
                surface
            );
            Check(center == OceanSide.None, "Inland player must not trigger lock.");

            OceanSide underground = PassingShoreAnomalyPlacement.TryDetectOuterOceanSide(
                new Vector2(120f * 16f, (float)(surface + 180.0) * 16f),
                maxX,
                surface
            );
            Check(
                underground == OceanSide.None,
                "Deep underground player must not trigger surface outer-ocean lock."
            );
        }
    }

    private static void TestSinglePerWorldLockInvariance()
    {
        PassingShoreAnomalyAuthority.ResetAllState();
        try
        {
            static TileProbe WaterAt250(int _, int y) =>
                new(HasSolidTile: y >= 285, HasWater: y >= 250 && y < 285);

            bool first = PassingShoreAnomalyAuthority.TryLockAtSide(
                OceanSide.Left,
                4200,
                1200,
                340.0,
                WaterAt250
            );
            Check(first && PassingShoreAnomalyAuthority.IsLocked, "First ocean lock must succeed.");
            Check(
                PassingShoreAnomalyAuthority.LockedSide == OceanSide.Left,
                "Locked side must be Left."
            );
            Vector2 lockedAnchor = PassingShoreAnomalyAuthority.WorldAnchor;

            bool second = PassingShoreAnomalyAuthority.TryLockAtSide(
                OceanSide.Right,
                4200,
                1200,
                340.0,
                WaterAt250
            );
            Check(!second, "Second ocean lock on opposite side must be rejected.");
            Check(
                PassingShoreAnomalyAuthority.LockedSide == OceanSide.Left
                    && PassingShoreAnomalyAuthority.WorldAnchor == lockedAnchor,
                "Single-per-world lock must remain invariant after initial lock."
            );
        }
        finally
        {
            PassingShoreAnomalyAuthority.ResetAllState();
        }
    }

    private static void TestHighestWaterTileAndFallbacks()
    {
        Vector2 leftAnchor = PassingShoreAnomalyPlacement.ComputeAnchor(
            OceanSide.Left,
            4200,
            1200,
            340.0,
            (x, y) =>
            {
                int waterTop = x == 112 ? 240 : 248;
                return new TileProbe(HasSolidTile: y >= 290, HasWater: y >= waterTop && y < 290);
            }
        );
        Check(
            MathF.Abs(leftAnchor.X - (112.5f * 16f)) < 0.01f,
            $"Left anchor X should align to highest-water column 112, got {leftAnchor.X / 16f}."
        );
        Check(
            MathF.Abs(leftAnchor.Y - (240f * 16f - PassingShoreAnomalyTuning.HoverAboveWaterPx))
                < 0.01f,
            $"Left anchor Y should hover {PassingShoreAnomalyTuning.HoverAboveWaterTiles} tiles above water top 240, got {leftAnchor.Y / 16f}."
        );
        float hoverTiles = (240f * 16f - leftAnchor.Y) / 16f;
        Check(
            hoverTiles is >= 13f and <= 15f,
            $"Anchor hover height must stay within the spec's 13-15 tile band, got {hoverTiles}."
        );
        Vector2 swimmerPos = new(leftAnchor.X + 80f, 240f * 16f + 24f);
        Check(
            Vector2.Distance(swimmerPos, leftAnchor) <= PassingShoreAnomalyTuning.InteractRadiusPx,
            "A Day-1 player swimming near the ocean surface below the anomaly must be within InteractRadiusPx."
        );
        float interactRadius = PassingShoreAnomalyTuning.InteractRadiusPx;
        float serverGrace = PassingShoreAnomalyTuning.ServerProximityGracePx;
        float abortRadius = PassingShoreAnomalyTuning.RiteAbortDistancePx;
        Check(
            serverGrace >= interactRadius && abortRadius >= serverGrace,
            "Proximity thresholds must satisfy InteractRadiusPx <= ServerProximityGracePx <= RiteAbortDistancePx."
        );

        int targetRightCol = 8400 - 110;
        Vector2 rightAnchor = PassingShoreAnomalyPlacement.ComputeAnchor(
            OceanSide.Right,
            8400,
            2400,
            680.0,
            (x, y) =>
            {
                int waterTop = x == targetRightCol ? 520 : 526;
                return new TileProbe(HasSolidTile: y >= 570, HasWater: y >= waterTop && y < 570);
            }
        );
        Check(
            MathF.Abs(rightAnchor.X - ((targetRightCol + 0.5f) * 16f)) < 0.01f
                && MathF.Abs(
                    rightAnchor.Y - (520f * 16f - PassingShoreAnomalyTuning.HoverAboveWaterPx)
                ) < 0.01f,
            "Right ocean anchor on Large world must align above highest water tile."
        );

        Vector2 drainedAnchor = PassingShoreAnomalyPlacement.ComputeAnchor(
            OceanSide.Left,
            4200,
            1200,
            340.0,
            (x, y) =>
            {
                int solidTop = x == 108 ? 292 : 300;
                return new TileProbe(HasSolidTile: y >= solidTop, HasWater: false);
            }
        );
        Check(
            MathF.Abs(drainedAnchor.X - (108.5f * 16f)) < 0.01f
                && MathF.Abs(
                    drainedAnchor.Y - (292f * 16f - PassingShoreAnomalyTuning.HoverAboveWaterPx)
                ) < 0.01f,
            "Drained ocean must fall back to highest solid surface tile plus hover offset."
        );

        Vector2 entombed = new(112.5f * 16f, 226f * 16f);
        Vector2 lifted = PassingShoreAnomalyPlacement.ValidateAndResolveAnchor(
            entombed,
            4200,
            1200,
            (x, y) =>
                new TileProbe(
                    HasSolidTile: x >= 109 && x <= 116 && y >= 220 && y <= 232,
                    HasWater: false
                )
        );
        Check(
            lifted.Y < 219f * 16f,
            $"Entombed saved anchor must lift clear above solid box, got tile Y={lifted.Y / 16f}."
        );
    }

    private static void TestFirstClaimRiteTimeline()
    {
        RiteEvaluation p1Start = PassingShoreAnomalyTimeline.EvaluateRite(1, false);
        Check(
            p1Start.Phase == RitePhase.EventHorizonPull
                && p1Start.ShouldTriggerWindupSound
                && p1Start.ShouldApplyNonBossImmunity
                && p1Start.ShouldDeceleratePlayer
                && !p1Start.ShouldGrantReward,
            "Tick 1 must begin EventHorizonPull with Windup audio and non-boss guard."
        );

        RiteEvaluation p2Start = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.Phase1EndTick,
            false
        );
        Check(
            p2Start.Phase == RitePhase.HorizonParting
                && p2Start.ShouldTriggerUnsheathSound
                && p2Start.CameraWeight >= PassingShoreAnomalyTuning.CameraFocusWeightMax - 0.001f,
            "Phase 2 start must trigger Unsheath audio and hold camera focus."
        );

        RiteEvaluation p2Mid = PassingShoreAnomalyTimeline.EvaluateRite(135, false);
        Check(
            p2Mid.ItemEmergeProgress > 0.35f && p2Mid.SwellScale > 1.15f,
            "Phase 2 mid must swell the horizon and draw out item silhouettes."
        );

        RiteEvaluation p3Start = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.Phase2EndTick,
            false
        );
        Check(
            p3Start.Phase == RitePhase.ManifestationClaim && p3Start.ShouldTriggerResurgeSound,
            "Phase 3 start must trigger Resurge audio."
        );

        RiteEvaluation grantTick = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.ClaimGrantTick,
            false
        );
        Check(grantTick.ShouldGrantReward, "ClaimGrantTick must fire authoritative grant once.");
        Check(
            !PassingShoreAnomalyTimeline
                .EvaluateRite(PassingShoreAnomalyTuning.ClaimGrantTick + 1, false)
                .ShouldGrantReward,
            "Grant trigger must be single-tick edge triggered."
        );

        RiteEvaluation p4Start = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.Phase3EndTick,
            false
        );
        Check(
            p4Start.Phase == RitePhase.Dissolution
                && p4Start.ShouldTriggerSheathSound
                && !p4Start.ShouldApplyNonBossImmunity,
            "Phase 4 start must trigger Sheath audio and end non-boss immunity."
        );

        RiteEvaluation p4End = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.FirstClaimDurationTicks,
            false
        );
        Check(
            p4End.IsComplete && p4End.DissolveProgress >= 0.999f && p4End.CameraWeight <= 0.001f,
            "Phase 4 end must complete dissolution and restore camera weight to 0."
        );
    }

    private static void TestReclaimAndBossSuppression()
    {
        RiteEvaluation reclaimStart = PassingShoreAnomalyTimeline.EvaluateRite(1, true);
        RiteEvaluation reclaimGrant = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.ReclaimGrantTick,
            true
        );
        RiteEvaluation reclaimEnd = PassingShoreAnomalyTimeline.EvaluateRite(
            PassingShoreAnomalyTuning.ReclaimDurationTicks,
            true
        );
        Check(
            reclaimStart.Phase == RitePhase.ShimmerReclaim
                && reclaimStart.CameraWeight == 0f
                && !reclaimStart.ShouldApplyNonBossImmunity
                && reclaimStart.ShouldTriggerResurgeSound
                && reclaimGrant.ShouldGrantReward
                && reclaimEnd.IsComplete,
            "Reclaim timeline must run 48-tick shimmer without camera pan or i-frames."
        );

        float closeIdle = PassingShoreAnomalyTimeline.ComputeProximityBlend(
            180f,
            bossActive: false,
            dissolveProgress: 0f
        );
        float closeBoss = PassingShoreAnomalyTimeline.ComputeProximityBlend(
            180f,
            bossActive: true,
            dissolveProgress: 0f
        );
        float farIdle = PassingShoreAnomalyTimeline.ComputeProximityBlend(
            900f,
            bossActive: false,
            dissolveProgress: 0f
        );
        Check(
            closeIdle >= 0.99f && closeBoss == 0f && farIdle == 0f,
            "Proximity blend must reach 1 inside 16 tiles, 0 past 45 tiles, and 0 during boss fights."
        );
    }

    private static void TestDeepOwnershipScan()
    {
        Player player = CreateCleanPlayer();
        Ownership empty = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            FakeNaughtType,
            FakeSignatureType,
            null,
            includeClientMouseItem: true
        );
        Check(!empty.OwnsNaught && !empty.OwnsSignature, "Fresh player should own neither item.");

        player.bank4.item[2] = MakeItem(FakeNaughtType);
        player.Loadouts[1].Armor[4] = MakeItem(FakeSignatureType);
        Ownership banksAndLoadout = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            FakeNaughtType,
            FakeSignatureType,
            null,
            includeClientMouseItem: false
        );
        Check(
            banksAndLoadout.OwnsNaught && banksAndLoadout.OwnsSignature,
            "Deep scan must detect Naught in Void Vault and Signature in inactive EquipmentLoadout."
        );

        player = CreateCleanPlayer();
        player.trashItem = MakeItem(FakeNaughtType);
        Item mouseSignature = MakeItem(FakeSignatureType);
        Ownership clientScan = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            FakeNaughtType,
            FakeSignatureType,
            mouseSignature,
            includeClientMouseItem: true
        );
        Ownership serverScan = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            FakeNaughtType,
            FakeSignatureType,
            mouseSignature,
            includeClientMouseItem: false
        );
        Check(
            clientScan.OwnsNaught && clientScan.OwnsSignature,
            "Client deep scan must detect trashItem and Main.mouseItem."
        );
        Check(
            serverScan.OwnsNaught && !serverScan.OwnsSignature,
            "Server deep scan must ignore local client Main.mouseItem."
        );

        player = CreateCleanPlayer();
        player.bank2.item[0] = MakeItem(FakeNaughtType);
        player.bank3.item[5] = MakeItem(FakeSignatureType);
        Ownership storageScan = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            FakeNaughtType,
            FakeSignatureType,
            null,
            includeClientMouseItem: false
        );
        Check(
            storageScan.OwnsNaught && storageScan.OwnsSignature,
            "Deep scan must detect items in Safe and Defender's Forge."
        );

        player = CreateCleanPlayer();
        Item activeDropNaught = MakeItem(FakeNaughtType);
        activeDropNaught.active = true;
        Item inactiveDropSig = MakeItem(FakeSignatureType);
        inactiveDropSig.active = false;
        Item[] worldDrops = [activeDropNaught, inactiveDropSig];
        Ownership worldDropScan = PassingShoreAnomalyTimeline.ScanPlayerOwnership(
            player,
            FakeNaughtType,
            FakeSignatureType,
            null,
            includeClientMouseItem: false,
            worldDrops
        );
        Check(
            worldDropScan.OwnsNaught && !worldDropScan.OwnsSignature,
            "Active world drops must count as owned to prevent full-inventory pop-back and drop-duplication, while inactive/despawned slots must not block recovery."
        );
    }

    private static void TestEligibilityAndRewardMasks()
    {
        const string owner = "owner-guid-aaa";
        const string teammate = "teammate-guid-bbb";

        Check(
            PassingShoreAnomalyTimeline.EvaluateAccess(
                worldLocked: true,
                worldClaimed: false,
                worldOwnerId: string.Empty,
                playerCharacterGuid: teammate,
                ownership: default
            ) == AnomalyAccess.FirstClaim,
            "Unclaimed locked world must allow FirstClaim."
        );

        Check(
            PassingShoreAnomalyTimeline.EvaluateAccess(
                worldLocked: true,
                worldClaimed: true,
                worldOwnerId: owner,
                playerCharacterGuid: teammate,
                ownership: default
            ) == AnomalyAccess.Hidden,
            "Claimed world must hide anomaly from non-owner players."
        );

        Check(
            PassingShoreAnomalyTimeline.EvaluateAccess(
                worldLocked: true,
                worldClaimed: true,
                worldOwnerId: owner,
                playerCharacterGuid: owner,
                ownership: new Ownership(OwnsNaught: true, OwnsSignature: true)
            ) == AnomalyAccess.Hidden,
            "Claimed world must stay hidden when original owner owns both items."
        );

        var missingSig = new Ownership(OwnsNaught: true, OwnsSignature: false);
        Check(
            PassingShoreAnomalyTimeline.EvaluateAccess(
                worldLocked: true,
                worldClaimed: true,
                worldOwnerId: owner,
                playerCharacterGuid: owner,
                ownership: missingSig
            ) == AnomalyAccess.OwnerReclaim,
            "Original owner missing Signature must see OwnerReclaim."
        );
        RewardMask sigOnly = PassingShoreAnomalyTimeline.ResolveRewards(
            worldClaimed: true,
            isOwner: true,
            missingSig
        );
        Check(
            !sigOnly.GrantNaught && sigOnly.GrantSignature,
            "Reclaim must restore only the missing Signature accessory."
        );

        var missingNaught = new Ownership(OwnsNaught: false, OwnsSignature: true);
        RewardMask naughtOnly = PassingShoreAnomalyTimeline.ResolveRewards(
            worldClaimed: true,
            isOwner: true,
            missingNaught
        );
        Check(
            naughtOnly.GrantNaught && !naughtOnly.GrantSignature,
            "Reclaim must restore only missing Naught."
        );

        RewardMask both = PassingShoreAnomalyTimeline.ResolveRewards(
            worldClaimed: false,
            isOwner: false,
            default
        );
        Check(
            both.GrantNaught && both.GrantSignature,
            "First claim must grant Naught and Along the Passing Shore together."
        );
    }

    private static void TestMultiplayerRiteLease()
    {
        const string owner = "owner-guid-aaa";
        const string teammate = "teammate-guid-bbb";

        RiteLease lease = RiteLease.Empty;
        Check(
            !lease.TryAcquire(0, owner, false, true, false, string.Empty, bossActive: true),
            "Lease must reject acquisition while a boss is active."
        );
        Check(
            lease.TryAcquire(0, owner, false, true, false, string.Empty, bossActive: false),
            "First claimant must acquire lease."
        );
        Check(
            !lease.TryAcquire(1, teammate, false, true, false, string.Empty, bossActive: false),
            "Second player must be blocked while lease is active."
        );
        Check(
            lease.CanComplete(0, owner, false, bossActive: false)
                && !lease.CanComplete(0, owner, false, bossActive: true)
                && !lease.CanComplete(1, teammate, false, bossActive: false),
            "Lease completion must enforce claimant identity and boss-free state."
        );
        Check(
            lease.TickAndShouldRelease(holderStillValid: true, bossActive: true) && !lease.IsActive,
            "Boss spawn must release active rite lease."
        );
        Check(
            lease.TryAcquire(1, teammate, false, true, false, string.Empty, bossActive: false),
            "After abort release, another player can acquire the unclaimed lease."
        );
        Check(
            lease.TickAndShouldRelease(holderStillValid: false, bossActive: false)
                && !lease.IsActive,
            "Holder disconnect/death must release active rite lease."
        );

        Check(
            !lease.TryAcquire(1, teammate, true, true, true, owner, bossActive: false),
            "Non-owner must not acquire reclaim lease."
        );
        Check(
            lease.TryAcquire(0, owner, true, true, true, owner, bossActive: false),
            "Original owner must acquire reclaim lease."
        );

        var confirmedMp = new PassingShoreAnomalyTimeline.MpRiteAbortContext(
            IsMultiplayerClient: true,
            RiteIsReclaim: false,
            RewardSent: false,
            RiteTick: 25,
            MyPlayerWhoAmI: 2,
            MyCharacterGuid: owner,
            ActiveRitePlayer: 2,
            WorldClaimed: false,
            WorldOwnerId: string.Empty,
            CurrentSyncRevision: 4,
            RiteStartSyncRevision: 3
        );
        Check(
            !PassingShoreAnomalyTimeline.ShouldAbortMultiplayerRite(in confirmedMp),
            "Confirmed MP lease holder must continue rite."
        );

        Check(
            PassingShoreAnomalyTimeline.ShouldAbortMultiplayerRite(
                confirmedMp with
                {
                    ActiveRitePlayer = -1,
                }
            ),
            "Fresh server sync without our lease must abort optimistically started MP rite."
        );
        Check(
            PassingShoreAnomalyTimeline.ShouldAbortMultiplayerRite(
                confirmedMp with
                {
                    CurrentSyncRevision = 3,
                    ActiveRitePlayer = -1,
                    RiteTick = 65,
                }
            ),
            "Unconfirmed MP rite past confirmation timeout must abort."
        );
        Check(
            PassingShoreAnomalyTimeline.ShouldAbortMultiplayerRite(
                confirmedMp with
                {
                    WorldClaimed = true,
                    WorldOwnerId = teammate,
                    ActiveRitePlayer = -1,
                }
            ),
            "Rival player completing world claim must immediately abort local first-claim rite."
        );
    }

    private static void TestAuthoritativeRiteProximityAndLeaseRelease()
    {
        const string owner = "owner-guid-aaa";
        PassingShoreAnomalyAuthority.ResetAllState();
        try
        {
            PassingShoreAnomalyAuthority.TryLockAtSide(OceanSide.Left, 4200, 1200, 340.0, (_, y) =>
                new TileProbe(HasSolidTile: y >= 285, HasWater: y >= 250 && y < 285)
            );
            Vector2 anchor = PassingShoreAnomalyAuthority.WorldAnchor;

            Player swimmer = CreateCleanPlayer();
            swimmer.active = true;
            swimmer.whoAmI = 0;
            swimmer.Center =
                anchor + new Vector2(0f, PassingShoreAnomalyTuning.InteractRadiusPx * 0.7f);
            Check(
                PassingShoreAnomalyAuthority.RequestRiteAction(
                    PassingShoreAnomalyAuthority.RiteActionKind.StartRite,
                    swimmer,
                    owner
                ),
                "StartRite must succeed within InteractRadiusPx."
            );

            swimmer.Center =
                anchor + new Vector2(0f, PassingShoreAnomalyTuning.RiteAbortDistancePx + 48f);
            Check(
                !PassingShoreAnomalyAuthority.RequestRiteAction(
                    PassingShoreAnomalyAuthority.RiteActionKind.CompleteClaim,
                    swimmer,
                    owner
                ),
                "CompleteClaim beyond RiteAbortDistancePx must be rejected."
            );
            Check(
                PassingShoreAnomalyAuthority.ActiveRitePlayer == -1
                    && !PassingShoreAnomalyAuthority.IsClaimed,
                "Rejected CompleteClaim must release the held lease immediately without claiming."
            );

            swimmer.Center =
                anchor + new Vector2(0f, PassingShoreAnomalyTuning.InteractRadiusPx * 0.7f);
            Check(
                PassingShoreAnomalyAuthority.RequestRiteAction(
                    PassingShoreAnomalyAuthority.RiteActionKind.StartRite,
                    swimmer,
                    owner
                ),
                "StartRite must succeed again after lease release."
            );
            float midGraceDist =
                (
                    PassingShoreAnomalyTuning.ServerProximityGracePx
                    + PassingShoreAnomalyTuning.RiteAbortDistancePx
                ) * 0.5f;
            swimmer.Center = anchor + new Vector2(0f, midGraceDist);
            Check(
                PassingShoreAnomalyAuthority.RequestRiteAction(
                    PassingShoreAnomalyAuthority.RiteActionKind.CompleteClaim,
                    swimmer,
                    owner
                )
                    && PassingShoreAnomalyAuthority.IsClaimed
                    && PassingShoreAnomalyAuthority.ActiveRitePlayer == -1,
                "CompleteClaim must succeed anywhere within RiteAbortDistancePx (including beyond ServerProximityGracePx)."
            );
        }
        finally
        {
            PassingShoreAnomalyAuthority.ResetAllState();
        }
    }

    private static void TestTagAndNetRoundTrips()
    {
        PassingShoreAnomalyAuthority.ResetAllState();
        try
        {
            PassingShoreAnomalyAuthority.TryLockAtSide(OceanSide.Right, 6400, 1800, 500.0, (_, y) =>
                new TileProbe(HasSolidTile: y >= 430, HasWater: y >= 400)
            );
            Vector2 expectedAnchor = PassingShoreAnomalyAuthority.WorldAnchor;

            TagCompound worldTag = [];
            PassingShoreAnomalyAuthority.WriteWorldTag(worldTag);
            worldTag[PassingShoreAnomalyAuthority.TagClaimed] = (byte)1;
            worldTag[PassingShoreAnomalyAuthority.TagOwnerId] = "char-guid-1234";

            PassingShoreAnomalyAuthority.ResetAllState();
            Check(!PassingShoreAnomalyAuthority.IsLocked, "ResetAllState must clear locked flag.");

            PassingShoreAnomalyAuthority.ReadWorldTag(worldTag);
            Check(
                PassingShoreAnomalyAuthority.IsLocked
                    && PassingShoreAnomalyAuthority.LockedSide == OceanSide.Right
                    && PassingShoreAnomalyAuthority.WorldAnchor == expectedAnchor
                    && PassingShoreAnomalyAuthority.IsClaimed
                    && string.Equals(
                        PassingShoreAnomalyAuthority.OwnerId,
                        "char-guid-1234",
                        StringComparison.Ordinal
                    ),
                "World TagCompound round-trip must preserve lock, side, anchor, claimed, and ownerId."
            );

            using MemoryStream ms = new();
            using (BinaryWriter writer = new(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                PassingShoreAnomalyAuthority.WriteSyncPayload(writer);
            }

            PassingShoreAnomalyAuthority.ResetAllState();
            int beforeRev = PassingShoreAnomalyAuthority.SyncRevision;
            ms.Position = 0;
            using (BinaryReader reader = new(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                PassingShoreAnomalyAuthority.ReceiveSync(reader);
            }

            Check(
                PassingShoreAnomalyAuthority.SyncRevision == beforeRev + 1,
                "ReceiveSync must monotonically increment SyncRevision."
            );

            Check(
                PassingShoreAnomalyAuthority.IsLocked
                    && PassingShoreAnomalyAuthority.LockedSide == OceanSide.Right
                    && PassingShoreAnomalyAuthority.WorldAnchor == expectedAnchor
                    && PassingShoreAnomalyAuthority.IsClaimed
                    && string.Equals(
                        PassingShoreAnomalyAuthority.OwnerId,
                        "char-guid-1234",
                        StringComparison.Ordinal
                    ),
                "Binary sync payload round-trip must preserve world anomaly state."
            );

            var playerMod = new PassingShoreAnomalyPlayer();
            playerMod.Initialize();
            string initialGuid = playerMod.CharacterGuid;
            Check(!string.IsNullOrEmpty(initialGuid), "Initialize must generate a CharacterGuid.");

            TagCompound playerTag = [];
            playerMod.WritePlayerTag(playerTag);
            playerTag[PassingShoreAnomalyPlayer.TagClaimedNaught] = (byte)1;
            playerTag[PassingShoreAnomalyPlayer.TagClaimedSignature] = (byte)1;
            playerTag[PassingShoreAnomalyPlayer.TagHeardWhisper] = (byte)1;
            playerTag[PassingShoreAnomalyPlayer.TagDiscovered] = (byte)1;

            var reloaded = new PassingShoreAnomalyPlayer();
            reloaded.ReadPlayerTag(playerTag);
            Check(
                string.Equals(reloaded.CharacterGuid, initialGuid, StringComparison.Ordinal)
                    && reloaded.ClaimedNaught
                    && reloaded.ClaimedSignature
                    && reloaded.HeardShoreWhisper
                    && reloaded.DiscoveredAnomaly,
                "Player TagCompound round-trip must preserve GUID and claim/whisper/discovery flags."
            );
        }
        finally
        {
            PassingShoreAnomalyAuthority.ResetAllState();
        }
    }

    private static void TestVisualSnapshotAndQualityTiers()
    {
        PassingShorePresentation.Clear();
        try
        {
            Check(
                !PassingShorePresentation.Current.IsVisible,
                "Cleared presentation must not be visible."
            );
            PassingShorePresentation.Publish(
                new PassingShorePresentation.VisualSnapshot(
                    IsVisible: true,
                    ShowMapMarker: true,
                    WorldAnchor: new Vector2(1600f, 3200f),
                    ProximityBlend: 0.75f,
                    OpenEnvelope: 1f,
                    DissolveProgress: 0f,
                    SwellScale: 1.1f,
                    PullIntensity: 0.5f,
                    FlareIntensity: 0.2f,
                    ItemEmergeProgress: 0.6f,
                    ShowPrompt: true,
                    IsReclaimMode: false,
                    IsCursorHovered: true,
                    ShowNaughtSilhouette: true,
                    ShowSignatureGlint: true,
                    LensingRadiusPx: 180f,
                    LensingStrength: 0.4f,
                    DispersionSeed: 1,
                    DispersionProgress: 0f
                )
            );
            Check(
                PassingShorePresentation.Current.IsVisible
                    && PassingShorePresentation.Current.ShowMapMarker
                    && PassingShorePresentation.Current.WorldAnchor == new Vector2(1600f, 3200f),
                "Published visual snapshot must be readable by visuals layer."
            );

            Check(
                PassingShoreAnomalyRenderer.ResolveRenderQuality(
                    DomainVfxQuality.Full,
                    hasShader: true
                ) == RenderQuality.Full
                    && PassingShoreAnomalyRenderer.ResolveRenderQuality(
                        DomainVfxQuality.Reduced,
                        hasShader: true
                    ) == RenderQuality.Reduced
                    && PassingShoreAnomalyRenderer.ResolveRenderQuality(
                        DomainVfxQuality.Full,
                        hasShader: false
                    ) == RenderQuality.Minimal,
                "Render quality tiers must map Full, Reduced, and Minimal fallback cleanly."
            );
            Check(
                MathF.Abs(PassingShoreAnomalyRenderer.ResolveSunTintScale(RenderQuality.Full) - 1f)
                    < 0.001f
                    && PassingShoreAnomalyRenderer.ResolveSunTintScale(RenderQuality.Reduced) < 1f
                    && PassingShoreAnomalyRenderer.ResolveSunTintScale(RenderQuality.Minimal)
                        <= 0.001f,
                "Sun tint scale must decrease in Reduced and disable in Minimal."
            );

            float phase0 = 12.5f;
            float phaseIdle = PassingShoreAnomalyOverlays.AdvanceRainPhase(phase0, 1f / 60f, 0f);
            float phasePull = PassingShoreAnomalyOverlays.AdvanceRainPhase(phaseIdle, 1f / 60f, 1f);
            Check(
                phaseIdle > phase0
                    && phasePull > phaseIdle
                    && (phasePull - phaseIdle) < (phaseIdle - phase0),
                "Rain needle phase must advance monotonically and slow smoothly under PullIntensity without jumping backwards."
            );
        }
        finally
        {
            PassingShorePresentation.Clear();
        }
    }

    private static void TestDispersionTailPresentationSnapshot()
    {
        PassingShoreAnomalyAuthority.ResetAllState();
        PassingShorePresentation.Clear();
        try
        {
            PassingShoreAnomalyAuthority.TryLockAtSide(OceanSide.Left, 4200, 1200, 340.0, (_, y) =>
                new TileProbe(HasSolidTile: y >= 285, HasWater: y >= 250 && y < 285)
            );
            Player localPlayer = CreateCleanPlayer();
            localPlayer.whoAmI = 0;
            PassingShoreAnomalyPresenter.PublishSnapshot(
                new PassingShoreAnomalyPresenter.PresentationInputs(
                    Player: localPlayer,
                    Access: AnomalyAccess.Hidden,
                    Anchor: PassingShoreAnomalyAuthority.WorldAnchor,
                    MouseWorld: PassingShoreAnomalyAuthority.WorldAnchor,
                    DistancePx: 64f,
                    BossActive: false,
                    RiteActive: false,
                    RiteIsReclaim: false,
                    RiteTick: 0,
                    DiscoveredAnomaly: true,
                    Ownership: new Ownership(OwnsNaught: true, OwnsSignature: true),
                    DispersionTick: 24,
                    DispersionSeed: 1
                )
            );
            PassingShorePresentation.VisualSnapshot tail = PassingShorePresentation.Current;
            Check(
                tail.IsVisible
                    && tail.DispersionProgress > 0f
                    && tail.OpenEnvelope <= 0.001f
                    && tail.DissolveProgress >= 0.999f
                    && tail.ProximityBlend <= 0.001f
                    && tail.LensingStrength <= 0.001f
                    && !tail.ShowMapMarker
                    && !tail.ShowPrompt,
                "Post-dissolution dispersion tail must not pop proximity lighting, rain, or lensing back on."
            );
        }
        finally
        {
            PassingShoreAnomalyAuthority.ResetAllState();
            PassingShorePresentation.Clear();
        }
    }

    private static Player CreateCleanPlayer()
    {
        var player = new Player();
        for (int i = 0; i < player.inventory.Length; i++)
            player.inventory[i] = new Item();
        for (int i = 0; i < player.armor.Length; i++)
            player.armor[i] = new Item();
        for (int i = 0; i < player.Loadouts.Length; i++)
        {
            for (int j = 0; j < player.Loadouts[i].Armor.Length; j++)
                player.Loadouts[i].Armor[j] = new Item();
        }

        InitChest(player.bank);
        InitChest(player.bank2);
        InitChest(player.bank3);
        InitChest(player.bank4);
        player.trashItem = new Item();
        return player;
    }

    private static void InitChest(Chest chest)
    {
        for (int i = 0; i < chest.item.Length; i++)
            chest.item[i] = new Item();
    }

    private static Item MakeItem(int type) => new() { type = type, stack = 1 };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "arch_rules.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate arch_rules.json above '{AppContext.BaseDirectory}'."
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
