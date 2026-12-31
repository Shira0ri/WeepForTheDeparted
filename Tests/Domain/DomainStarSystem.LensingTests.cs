using System;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class DomainStarSystem
{
    internal static void RunStarLensingTests()
    {
        VerifyLensingGeometry();
        VerifyLensingBoundaries();
        VerifyLensedVisibility();
        VerifyStarCoreColor();
        VerifyUltCoordSafeNormalize();
    }

    private static void VerifyLensingGeometry()
    {
        foreach (float aspect in new[] { 0.75f, 1f, 16f / 9f, 3f })
        {
            float radius = NihilityDomainVisualTuning.HorizonShape.X;
            float peak = radius + NihilityDomainVisualTuning.StarLensingBand.Y;
            var radial = new Vector2(-0.6f, -0.8f);
            Vector2 source =
                BlackHoleCenter + new Vector2(radial.X * peak / aspect, radial.Y * peak);
            var lens = GetStarLensing(source, aspect);
            Vector2 displacement = lens.Position - source;
            displacement.X *= aspect;
            AssertStarLens(
                Math.Abs(lens.Strength - 1f) < 0.00001f
                    && Vector2.Distance(
                        displacement,
                        radial * NihilityDomainVisualTuning.StarLensingOffset
                    ) < 0.00001f,
                "Peak lensing must be radial and aspect-correct."
            );
            var tangent = new Vector2(MathF.Cos(lens.Rotation), MathF.Sin(lens.Rotation));
            AssertStarLens(
                Math.Abs(Vector2.Dot(radial, tangent)) < 0.00001f,
                "The lensing streak must be tangent to the halo."
            );
        }
    }

    private static void VerifyLensingBoundaries()
    {
        float radius = NihilityDomainVisualTuning.HorizonShape.X;
        float inner = radius + NihilityDomainVisualTuning.StarLensingBand.X;
        float outer = radius + NihilityDomainVisualTuning.StarLensingBand.Z;
        foreach (float distance in new[] { 0f, 0.1f, inner, outer, outer + 0.1f })
        {
            Vector2 source = BlackHoleCenter - new Vector2(0f, distance);
            var lens = GetStarLensing(source, 1f);
            AssertStarLens(
                Vector2.Distance(source, lens.Position) < 0.00001f && lens.Strength < 0.00001f,
                "Core and distant stars must not be lensed."
            );
        }
        Vector2 belowWater = BlackHoleCenter + new Vector2(0f, radius + 0.08f);
        AssertStarLens(
            GetStarLensing(belowWater, 1f).Position == belowWater,
            "Do not independently lens stars below the waterline."
        );
        for (int i = 0; i <= 100; i++)
        {
            float distance = MathHelper.Lerp(inner, outer, i / 100f);
            Vector2 source = BlackHoleCenter - new Vector2(0f, distance);
            var lens = GetStarLensing(source, 1f);
            AssertStarLens(
                float.IsFinite(lens.Position.X)
                    && float.IsFinite(lens.Position.Y)
                    && float.IsFinite(lens.Rotation)
                    && lens.Strength >= 0f
                    && lens.Strength <= 1f
                    && Vector2.Distance(source, lens.Position)
                        <= NihilityDomainVisualTuning.StarLensingOffset + 0.00001f,
                "Lensing must remain finite and bounded across the entire band."
            );
        }
    }

    private static void VerifyLensedVisibility()
    {
        float peak =
            NihilityDomainVisualTuning.HorizonShape.X
            + NihilityDomainVisualTuning.StarLensingBand.Y;
        Vector2 source = BlackHoleCenter - new Vector2(0f, peak);
        var star = new DomainStar
        {
            Position = source,
            Brightness = 1f,
            TwinklePhase = MathHelper.PiOver2,
        };
        var lens = GetStarLensing(source, 1f);
        bool Visible(
            Vector2 src,
            Vector2 rendered,
            (Vector2, float)? audience = null,
            bool ripple = false,
            Vector2? center = null,
            float radius = 0f
        ) =>
            TryGetVisibleStarAlpha(
                star,
                src,
                rendered,
                1f,
                audience,
                ripple,
                center ?? source,
                radius,
                1f,
                out _
            );

        AssertStarLens(Visible(source, source), "An unmasked source star should remain visible.");
        AssertStarLens(
            !Visible(source, lens.Position, (source, 0.009f)),
            "Lensing must not move a star outside its audience mask."
        );
        Vector2 revealCenter = source + new Vector2(0f, 0.11f);
        AssertStarLens(
            Visible(source, source, ripple: true, center: revealCenter, radius: 0.09f)
                && !Visible(
                    source,
                    lens.Position,
                    ripple: true,
                    center: revealCenter,
                    radius: 0.09f
                ),
            "Lensing must not reveal displayed starlight ahead of the reveal wave."
        );
        star.Position = BlackHoleCenter;
        AssertStarLens(
            !Visible(BlackHoleCenter, lens.Position),
            "Displaced coordinates cannot bypass the source event-horizon cull."
        );
    }

    private static void AssertStarLens(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
