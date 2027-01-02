using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal static class NihilityRailBand
{
    internal static bool IsValidRequest(Vector2 originWorld, int durationTicks, int age) =>
        durationTicks > 0
        && age >= 0
        && age < durationTicks
        && float.IsFinite(originWorld.X)
        && float.IsFinite(originWorld.Y);

    internal static bool TryNormalizeAim(Vector2 aimDir, out Vector2 normAim)
    {
        normAim = Vector2.Zero;
        if (!float.IsFinite(aimDir.X) || !float.IsFinite(aimDir.Y))
            return false;

        float aimLenSq = aimDir.LengthSquared();
        if (!float.IsFinite(aimLenSq) || aimLenSq <= 1e-6f)
            return false;

        normAim = aimDir / MathF.Sqrt(aimLenSq);
        return true;
    }

    internal static RailBandEffect CreateEffect(
        Vector2 originOffsetFromPivot,
        Vector2 normAim,
        int age,
        int durationTicks,
        bool inDomain
    ) =>
        new(
            Active: true,
            OriginOffsetFromPivot: originOffsetFromPivot,
            AimDir: normAim,
            HalfWidthPx: WeepBalance.SureHitRailHalfWidthPx,
            PointBlankPx: WeepBalance.SureHitPointBlankGracePx,
            Age: age,
            Duration: durationTicks,
            InDomain: inDomain
        );

    internal static bool TickAndShouldDiscard(SeveredActor actor)
    {
        Tick(actor);
        if (actor.Planes.Count > 0 && !actor.HasAnyTimedPlane && actor.Age >= actor.MaxAge)
        {
            if (!actor.RailBand.Active)
                return true;

            for (int p = actor.Planes.Count - 1; p >= 0; p--)
                NihilityDismemberGeometry.RemovePlaneAt(actor, p);
        }

        return !actor.HasActiveContent;
    }

    internal static void Tick(SeveredActor actor)
    {
        if (!actor.RailBand.Active)
            return;

        int nextAge = actor.RailBand.Age + 1;
        actor.RailBand =
            nextAge >= actor.RailBand.Duration ? default : actor.RailBand with { Age = nextAge };
    }

    internal static float ComputeIntensity(in RailBandEffect band)
    {
        if (!band.Active || band.Duration <= 0 || band.Age < 0 || band.Age >= band.Duration)
            return 0f;

        if (band.Age <= NihilityDismemberTuning.RailBandSnapTicks)
            return 1f;

        int fadeSpan = Math.Max(1, band.Duration - NihilityDismemberTuning.RailBandSnapTicks);
        float t = Math.Clamp(
            (band.Age - NihilityDismemberTuning.RailBandSnapTicks) / (float)fadeSpan,
            0f,
            1f
        );
        return 1f - t * t * (3f - 2f * t);
    }

    internal static float ComputeSnapFlash(in RailBandEffect band, bool softenFlashes)
    {
        if (!band.Active || band.Duration <= 0 || band.Age < 0)
            return 0f;

        if (band.Age >= NihilityDismemberTuning.RailBandFlashEndTicks)
            return 0f;

        float raw =
            band.Age <= 1
                ? 1f
                : 1f
                    - Math.Clamp(
                        (band.Age - 1)
                            / (float)Math.Max(1, NihilityDismemberTuning.RailBandFlashEndTicks - 1),
                        0f,
                        1f
                    );
        return softenFlashes ? raw * NihilityDismemberTuning.RailBandSoftenCap : raw;
    }

    internal static void BindUniforms(SeveredActor actor, Effect fx, bool isBasePass)
    {
        if (!isBasePass || !actor.RailBand.Active)
        {
            fx.Parameters["uRailParams"]?.SetValue(Vector4.Zero);
            fx.Parameters["uRailSoften"]?.SetValue(0f);
            return;
        }

        WeepClientConfig? config = WeepClientConfig.Instance;
        bool soften = config?.SoftenScreenBreakFlashes ?? false;
        bool reduced =
            (config?.DomainVfxQuality ?? DomainVfxQuality.Full) == DomainVfxQuality.Reduced;

        float intensity = ComputeIntensity(in actor.RailBand);
        float snapFlash = ComputeSnapFlash(in actor.RailBand, soften);
        fx.Parameters["uRailOrigin"]?.SetValue(actor.RailBand.OriginOffsetFromPivot);
        fx.Parameters["uRailAim"]?.SetValue(actor.RailBand.AimDir);
        fx.Parameters["uRailParams"]
            ?.SetValue(
                new Vector4(
                    actor.RailBand.HalfWidthPx,
                    actor.RailBand.PointBlankPx,
                    intensity,
                    actor.RailBand.InDomain ? 1f : 0f
                )
            );
        fx.Parameters["uRailSoften"]?.SetValue(snapFlash);
        fx.Parameters["uRailReducedQuality"]?.SetValue(reduced ? 1f : 0f);
        fx.Parameters["uRailTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
    }
}
