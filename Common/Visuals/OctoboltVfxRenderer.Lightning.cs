using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static partial class OctoboltVfxRenderer
{
    internal partial struct PassScope
    {
        public void DrawAnimeLightningBolt(
            Vector2 start,
            Vector2 end,
            float halfWidth,
            float branchHalfWidth,
            float progress,
            float flash,
            float opacity,
            float seed,
            int jitterStep,
            bool includeBranches = true
        )
        {
            Vector2 span = end - start;
            float lenSq = span.LengthSquared();
            if (!IsValid || opacity <= 0.01f || lenSq < 64f)
                return;

            float len = MathF.Sqrt(lenSq);
            Vector2 dir = span / len;
            Vector2 perp = new(-dir.Y, dir.X);

            Span<Vector2> pts = stackalloc Vector2[7];
            pts[0] = start;
            pts[6] = end;

            float amp = MathHelper.Clamp(len * 0.105f, 7f, 26f);
            for (int i = 1; i < 6; i++)
            {
                float u = i / 6f;
                float envelope = MathF.Sin(u * MathHelper.Pi);
                float sign = (i & 1) == 0 ? 1f : -1f;
                float h = MathF.Sin(seed * 41.3f + i * 7.7f + jitterStep * 11.3f);
                float offset = sign * (0.45f + 0.55f * MathF.Abs(h)) * amp * envelope;
                pts[i] = Vector2.Lerp(start, end, u) + perp * offset;
            }

            DrawLightningMainChain(pts, dir, halfWidth, progress, flash, opacity, seed);

            if (!includeBranches || branchHalfWidth <= 0.5f)
                return;

            DrawLightningBranches(
                pts,
                dir,
                len,
                branchHalfWidth,
                progress,
                flash,
                opacity,
                seed,
                jitterStep
            );
        }

        private void DrawLightningMainChain(
            ReadOnlySpan<Vector2> pts,
            Vector2 dir,
            float halfWidth,
            float progress,
            float flash,
            float opacity,
            float seed
        )
        {
            for (int i = 0; i < 6; i++)
            {
                float segW = halfWidth * (1f - 0.30f * (i / 5f));
                Vector2 overlap = (pts[i + 1] - pts[i]).SafeNormalize(dir) * 2.5f;
                DrawRazorBeam(
                    pts[i] - overlap,
                    pts[i + 1] + overlap,
                    segW,
                    progress,
                    flash,
                    opacity,
                    seed + i * 0.13f
                );
            }
        }

        private void DrawLightningBranches(
            ReadOnlySpan<Vector2> pts,
            Vector2 dir,
            float len,
            float branchHalfWidth,
            float progress,
            float flash,
            float opacity,
            float seed,
            int jitterStep
        )
        {
            for (int b = 0; b < 2; b++)
            {
                int nodeIdx = b == 0 ? 2 : 4;
                float branchSign = b == 0 ? 1f : -1f;
                float forkAngle =
                    branchSign
                    * (
                        0.52f
                        + 0.28f * MathF.Abs(MathF.Cos(seed * 23f + b * 4.1f + jitterStep * 3.7f))
                    );
                Vector2 bDir = dir.RotatedBy(forkAngle);
                Vector2 bPerp = new(-bDir.Y, bDir.X);
                float bLen = len * (0.26f + 0.14f * MathF.Abs(MathF.Sin(seed * 19f + b * 2.9f)));
                Vector2 mid = pts[nodeIdx] + bDir * (bLen * 0.52f) + bPerp * (branchSign * 7f);
                Vector2 tip = pts[nodeIdx] + bDir * bLen;

                DrawRazorBeam(
                    pts[nodeIdx],
                    mid,
                    branchHalfWidth,
                    progress,
                    flash * 0.85f,
                    opacity * 0.88f,
                    seed + 0.61f + b * 0.19f
                );
                DrawRazorBeam(
                    mid,
                    tip,
                    branchHalfWidth * 0.72f,
                    progress,
                    flash * 0.70f,
                    opacity * 0.72f,
                    seed + 0.77f + b * 0.19f
                );
            }
        }
    }
}
