using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Players;

internal static class PassingShoreAnomalyPresenter
{
    internal readonly record struct PresentationInputs(
        Player Player,
        PassingShoreAnomalyTimeline.AnomalyAccess Access,
        Vector2 Anchor,
        Vector2 MouseWorld,
        float DistancePx,
        bool BossActive,
        bool RiteActive,
        bool RiteIsReclaim,
        int RiteTick,
        bool DiscoveredAnomaly,
        PassingShoreAnomalyTimeline.Ownership Ownership,
        int DispersionTick,
        int DispersionSeed
    );

    internal static float AdvanceCameraWeight(
        float currentWeight,
        bool riteActive,
        bool riteIsReclaim,
        int riteTick,
        bool bossActive
    )
    {
        float targetWeight = 0f;
        if (riteActive && !bossActive)
            targetWeight = PassingShoreAnomalyTimeline
                .EvaluateRite(riteTick, riteIsReclaim)
                .CameraWeight;

        float next = MathHelper.Lerp(
            currentWeight,
            targetWeight,
            PassingShoreAnomalyTuning.CameraLerpSpeed
        );
        return MathF.Abs(next) < 0.001f && targetWeight <= 0f ? 0f : next;
    }

    internal static void ApplyCameraFocus(Player player, float cameraWeight)
    {
        if (
            Main.dedServ
            || Main.gameMenu
            || player.whoAmI != Main.myPlayer
            || cameraWeight <= 0.001f
            || !PassingShoreAnomalyAuthority.IsLocked
        )
            return;

        var focusWorld = Vector2.Lerp(
            player.Center,
            PassingShoreAnomalyAuthority.WorldAnchor,
            cameraWeight
        );
        Vector2 desired =
            focusWorld - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float borderPx = (Main.offLimitBorderTiles + 1) * 16f;
        float worldW = Main.maxTilesX * 16f;
        float worldH = Main.maxTilesY * 16f;
        float minX = worldW > Main.screenWidth + borderPx * 2f ? borderPx : 0f;
        float maxX = Math.Max(minX, worldW - minX - Main.screenWidth);
        float minY = worldH > Main.screenHeight + borderPx * 2f ? borderPx : 0f;
        float maxY = Math.Max(minY, worldH - minY - Main.screenHeight);
        desired.X = Math.Clamp(desired.X, minX, maxX);
        desired.Y = Math.Clamp(desired.Y, minY, maxY);
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, desired, 0.85f);
    }

    internal static void PublishSnapshot(in PresentationInputs input)
    {
        bool visible =
            input.Access != PassingShoreAnomalyTimeline.AnomalyAccess.Hidden
            || input.RiteActive
            || input.DispersionTick > 0;
        if (!visible || !PassingShoreAnomalyAuthority.IsLocked)
        {
            PassingShorePresentation.Clear();
            return;
        }

        PassingShoreAnomalyTimeline.RiteEvaluation eval = input.RiteActive
            ? PassingShoreAnomalyTimeline.EvaluateRite(input.RiteTick, input.RiteIsReclaim)
            : PassingShoreAnomalyTimeline.EvaluateRite(0, isReclaim: false);
        bool dispersionOnly =
            !input.RiteActive && input.Access == PassingShoreAnomalyTimeline.AnomalyAccess.Hidden;
        float dissolveProgress = dispersionOnly ? 1f : eval.DissolveProgress;

        float proximity = PassingShoreAnomalyTimeline.ComputeProximityBlend(
            input.DistancePx,
            input.BossActive,
            dissolveProgress
        );

        bool anotherPlayerClaiming =
            PassingShoreAnomalyAuthority.ActiveRitePlayer >= 0
            && PassingShoreAnomalyAuthority.ActiveRitePlayer != input.Player.whoAmI;
        bool cursorHovered =
            Vector2.Distance(input.MouseWorld, input.Anchor)
            <= PassingShoreAnomalyTuning.HoverHitRadiusPx;
        bool showPrompt =
            !input.RiteActive
            && !input.BossActive
            && !anotherPlayerClaiming
            && input.Access != PassingShoreAnomalyTimeline.AnomalyAccess.Hidden
            && input.DistancePx <= PassingShoreAnomalyTuning.InteractRadiusPx
            && !input.Player.dead;

        (float lensingRadius, float lensingStrength) = dispersionOnly
            ? (0f, 0f)
            : ComputeLensing(in eval, input.BossActive);

        bool showMapMarker =
            input.DiscoveredAnomaly
            && input.Access != PassingShoreAnomalyTimeline.AnomalyAccess.Hidden
            && !input.RiteActive;
        bool showNaught = !input.RiteIsReclaim || !input.Ownership.OwnsNaught;
        bool showSig = !input.RiteIsReclaim || !input.Ownership.OwnsSignature;
        float openEnv = dispersionOnly ? 0f : 1f;
        float dispersionProg =
            input.DispersionTick > 0
                ? Math.Clamp(
                    (float)input.DispersionTick / PassingShoreAnomalyTuning.DispersionDurationTicks,
                    0f,
                    1f
                )
                : 0f;

        PassingShorePresentation.Publish(
            new PassingShorePresentation.VisualSnapshot(
                IsVisible: true,
                ShowMapMarker: showMapMarker,
                WorldAnchor: input.Anchor,
                ProximityBlend: proximity,
                OpenEnvelope: openEnv,
                DissolveProgress: dissolveProgress,
                SwellScale: eval.SwellScale,
                PullIntensity: eval.PullIntensity,
                FlareIntensity: eval.FlareIntensity,
                ItemEmergeProgress: eval.ItemEmergeProgress,
                ShowPrompt: showPrompt,
                IsReclaimMode: input.Access
                    == PassingShoreAnomalyTimeline.AnomalyAccess.OwnerReclaim,
                IsCursorHovered: cursorHovered,
                ShowNaughtSilhouette: showNaught,
                ShowSignatureGlint: showSig,
                LensingRadiusPx: lensingRadius,
                LensingStrength: lensingStrength,
                DispersionSeed: input.DispersionSeed,
                DispersionProgress: dispersionProg
            )
        );
    }

    internal static void PlayBeatAudio(
        in PassingShoreAnomalyTimeline.RiteEvaluation eval,
        Vector2 anchor
    )
    {
        if (eval.ShouldTriggerWindupSound)
            SoundEngine.PlaySound(WeepSound.AcheronWindup, anchor);
        if (eval.ShouldTriggerUnsheathSound)
            SoundEngine.PlaySound(WeepSound.AcheronUnsheath, anchor);
        if (eval.ShouldTriggerResurgeSound)
            SoundEngine.PlaySound(WeepSound.AcheronResurge, anchor);
        if (eval.ShouldTriggerSheathSound)
            SoundEngine.PlaySound(WeepSound.AcheronSheath, anchor);
    }

    private static (float Radius, float Strength) ComputeLensing(
        in PassingShoreAnomalyTimeline.RiteEvaluation eval,
        bool bossActive
    )
    {
        bool fullQuality =
            (WeepClientConfig.Instance?.DomainVfxQuality ?? DomainVfxQuality.Full)
            == DomainVfxQuality.Full;
        if (!fullQuality || bossActive || eval.DissolveProgress >= 0.95f)
            return (0f, 0f);

        float riteBoost = Math.Max(eval.ItemEmergeProgress, eval.PullIntensity * 0.55f);
        float radius = MathHelper.Lerp(
            PassingShoreAnomalyTuning.LensingBaseRadiusPx,
            PassingShoreAnomalyTuning.LensingMaxRadiusPx,
            riteBoost
        );
        float strength =
            MathHelper.Lerp(
                PassingShoreAnomalyTuning.LensingIdleStrength,
                PassingShoreAnomalyTuning.LensingPeakStrength,
                riteBoost
            ) * (1f - eval.DissolveProgress);
        return (radius, strength);
    }
}
