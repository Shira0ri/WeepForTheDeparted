using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal static class NihilityDismemberBurst
{
    private static uint lastAudioTick;

    internal static void Reset() => lastAudioTick = 0;

    internal static void Emit(SeveredActor actor, SeverPlane plane)
    {
        if (!plane.IsMiniCut && Main.GameUpdateCount != lastAudioTick)
        {
            lastAudioTick = Main.GameUpdateCount;
            SoundEngine.PlaySound(
                SoundID.Item71 with
                {
                    Pitch = 0.4f,
                    Volume = 0.65f,
                },
                actor.WorldPivot
            );
        }

        float scale = plane.EffectiveScale;
        int sparkCount = plane.IsMiniCut ? 3 : 6;
        float dustScale = plane.IsMiniCut ? 1.0f : 1.4f;
        Vector2 along = new(-plane.UnitNormal.Y, plane.UnitNormal.X);
        float spread = Math.Min(actor.SnapshotWidth, actor.SnapshotHeight) * 0.35f * scale;
        for (int k = 0; k < sparkCount; k++)
        {
            Vector2 pos =
                actor.WorldPivot + plane.AnchorLocal + along * Main.rand.NextFloat(-spread, spread);
            Vector2 vel =
                plane.UnitNormal * Main.rand.NextFloat(2f, 5f) * (Main.rand.NextBool() ? 1f : -1f)
                + along * Main.rand.NextFloat(-1f, 1f);
            var spark = Dust.NewDustPerfect(pos, DustID.CrimsonTorch, vel, 100, default, dustScale);
            spark.noGravity = true;
        }
    }
}
