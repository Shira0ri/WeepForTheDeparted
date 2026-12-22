using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
    private void UpdateAmbientLightAndEmbers()
    {
        float collapseT = MathHelper.Clamp(
            (timer - WeepOctoboltTuning.RiftCollapseStartTick)
                / (float)
                    Math.Max(
                        1,
                        WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseStartTick
                    ),
            0f,
            1f
        );
        float lightEnv = MathHelper.Clamp(timer / 10f, 0.25f, 1f) * (1f - collapseT * collapseT);
        Lighting.AddLight(
            Projectile.Center,
            new Vector3(0.86f, 0.36f, 1.48f) * lightEnv * (0.85f + 0.18f * tier)
        );

        float halfSize = VisualHalfSize;

        // Gentle inward-drifting void embers during hold
        if (timer >= 10 && timer < WeepOctoboltTuning.RiftCollapseStartTick)
        {
            int cadence = tier >= 2 ? 2 : 3;
            if (timer % cadence == 0)
            {
                SpawnHoldEmbers(halfSize);
            }
        }
        // Gravity-implosion suction sparks pulling violently into the singularity
        else if (
            timer >= WeepOctoboltTuning.RiftCollapseStartTick
            && timer <= WeepOctoboltTuning.RiftCollapseGlintStartTick + 6
            && timer % 2 == 0
        )
        {
            for (int i = 0; i < 2; i++)
            {
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                float dist =
                    halfSize * Main.rand.NextFloat(0.42f, 0.88f) * (1f - collapseT * 0.55f);
                Vector2 dir = ang.ToRotationVector2();
                Vector2 spawnPos = Projectile.Center + dir * dist;
                Vector2 vel = -dir * Main.rand.NextFloat(6.5f, 12.5f);
                Color col =
                    i == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
                WeepParticles
                    .SpawnNaught<VoidSparkPrt>(
                        CasterProjectile.Slot(Projectile),
                        spawnPos,
                        vel,
                        col,
                        Main.rand.NextFloat(0.65f, 1.05f)
                    )
                    ?.Configure(Main.rand.Next(10, 16), col, 1.25f);
            }
        }
    }

    private void SpawnHoldEmbers(float halfSize)
    {
        int count = tier >= 3 ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            float dist = halfSize * Main.rand.NextFloat(0.56f, 1.04f);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 tangent = new(-dir.Y, dir.X);
            Vector2 spawnPos = Projectile.Center + dir * dist;
            Vector2 vel =
                -dir * Main.rand.NextFloat(1.4f, 2.8f) + tangent * Main.rand.NextFloat(-0.9f, 0.9f);
            Color col = Main.rand.NextBool(3)
                ? WeepOctoboltTuning.HotLavender
                : WeepOctoboltTuning.ElectricViolet;
            WeepParticles
                .SpawnNaught<VoidSparkPrt>(
                    CasterProjectile.Slot(Projectile),
                    spawnPos,
                    vel,
                    col,
                    Main.rand.NextFloat(0.45f, 0.78f)
                )
                ?.Configure(Main.rand.Next(24, 38), col, 0.85f);
        }
    }
}
