using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    private static void ShedPetal(Flower flower)
    {
        float tick = NormalizedTick(flower.Age, flower.TotalDuration);
        float release =
            (tick - RainbladeFlowerTuning.PetalFadeStartTick)
            / (RainbladeFlowerTuning.TotalTicks - RainbladeFlowerTuning.PetalFadeStartTick);
        if (
            release <= 0f
            || release >= 1f
            || Main.GameUpdateCount % RainbladeFlowerTuning.ShredInterval != 0
            || !CanPresent(flower)
        )
            return;
        int index = Main.rand.Next(RainbladeFlowerTuning.PetalAngles.Length);
        Vector2 axis = (
            RainbladeFlowerTuning.PetalAngles[index] + flower.Aura.FlowerTilt
        ).ToRotationVector2();
        float radius = PetalRadius(flower.Diameter);
        Vector2 position = flower.Center + axis * radius * release;
        Vector2 velocity =
            axis * RainbladeFlowerTuning.ShredSpeed
            + flower.SlashAngle.ToRotationVector2() * RainbladeFlowerTuning.ShredDrift;
        WeepParticles.SpawnNaught<RainbladeShredPrt>(
            flower.Owner,
            position,
            velocity,
            RainbladeFlowerTuning.ShredColor,
            RainbladeFlowerTuning.ShredScale,
            RainbladeFlowerTuning.ShredLifetime
        );
        Vector2 wind = flower.SlashAngle.ToRotationVector2() * RainbladeFlowerTuning.ShredSpeed;
        RainbladeShredPrt? wisp = WeepParticles.SpawnNaught<RainbladeShredPrt>(
            flower.Owner,
            position,
            wind,
            RainbladeFlowerTuning.InkWispColor,
            RainbladeFlowerTuning.InkWispScale,
            RainbladeFlowerTuning.ShredLifetime
        );
        wisp?.ConfigureInk(wind.ToRotation() + MathHelper.PiOver2);
    }
}
