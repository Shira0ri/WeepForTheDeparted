using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals.Water;

internal static class UltWaterImpulse
{
    internal const int MaxImpulses = 4;
    private static readonly Vector4[] Scratch = new Vector4[MaxImpulses];

    internal static void BindToShader(Effect shader, Vector2 screenSize, Matrix viewMatrix)
    {
        PackActive(WeepVisualFrameBuckets.ActiveUltScenes, screenSize, viewMatrix, Scratch);
        shader.Parameters["uFootRipple0"]?.SetValue(Scratch[0]);
        shader.Parameters["uFootRipple1"]?.SetValue(Scratch[1]);
        shader.Parameters["uFootRipple2"]?.SetValue(Scratch[2]);
        shader.Parameters["uFootRipple3"]?.SetValue(Scratch[3]);
    }

    internal static int PackActive(
        IReadOnlyList<Ult3DScene> scenes,
        Vector2 screenSize,
        Matrix viewMatrix,
        Span<Vector4> output,
        Func<int, bool>? allowsOwner = null
    )
    {
        output.Clear();
        if (screenSize.X <= 0f || screenSize.Y <= 0f || scenes.Count == 0)
            return 0;
        Func<int, bool> ownerFilter = allowsOwner ?? WeepRenderScope.AllowsOwner;
        int written = 0;
        for (int u = 0; u < scenes.Count && written < output.Length; u++)
        {
            Ult3DScene scene = scenes[u];
            if (!scene.IsActive || !ownerFilter(scene.OwnerSlot))
                continue;
            Vector2 origin = scene.SafeFrameOrigin;
            int facing = scene.LockedFacingDir;
            for (int r = scene.WaterRipples.Count - 1; r >= 0 && written < output.Length; r--)
            {
                if (
                    TryPackRipple(
                        scene.WaterRipples[r],
                        origin,
                        facing,
                        screenSize,
                        viewMatrix,
                        out Vector4 packed
                    )
                )
                    output[written++] = packed;
            }
        }
        return written;
    }

    internal static bool TryPackRipple(
        UltWaterRipple3D ripple,
        Vector2 origin,
        int facing,
        Vector2 screenSize,
        Matrix viewMatrix,
        out Vector4 packed
    )
    {
        float progress = MathHelper.Clamp(ripple.Age / (float)Math.Max(1, ripple.MaxAge), 0f, 1f);
        float amp = (1f - progress * progress) * ripple.Opacity;
        if (amp <= 0.01f)
        {
            packed = Vector4.Zero;
            return false;
        }
        Vector2 world = Ult3DProjection.Project(ripple.Center3D, origin, facing, out float persp);
        var screen = Vector2.Transform(world - Main.screenPosition, viewMatrix);
        float zoom = Vector2.TransformNormal(Vector2.UnitY, viewMatrix).Length();
        if (!float.IsFinite(zoom) || zoom <= 0f)
            zoom = 1f;
        float radiusPx =
            MathHelper.Lerp(10f, ripple.MaxRadius, Ult3DProjection.EaseOutCubic(progress))
            * persp
            * zoom;
        packed = new Vector4(
            screen.X / screenSize.X,
            screen.Y / screenSize.Y,
            radiusPx / screenSize.Y,
            amp
        );
        return true;
    }
}
