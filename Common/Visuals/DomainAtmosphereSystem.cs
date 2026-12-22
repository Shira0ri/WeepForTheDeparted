using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class DomainAtmosphereSystem : ModSystem
{
    private struct Particle
    {
        internal Vector2 Position;
        internal Vector2 Velocity;
        internal Color Color;
        internal float Length;
        internal float Width;
        internal float Alpha;
        internal float Parallax;
        internal int Age;
        internal int Life;
        internal bool Rain;
    }

    private static readonly Particle[] Particles = new Particle[DomainAtmosphereTuning.Capacity];
    private static int cursor;
    private static int timer;
    private static Vector2 previousScreenPosition;

    public override void Load() =>
        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            Draw,
            isActive: HasWork,
            weight: DomainAtmosphereTuning.PassWeight
        );

    public override void Unload()
    {
        ChrysosWorldRenderSystem.UnregisterWorldPass(ChrysosWorldRenderPass.AfterDust, Draw);
        Reset();
    }

    public override void ClearWorld() => Reset();

    public override void OnWorldLoad() => Reset();

    public override void OnWorldUnload() => Reset();

    private static void Reset()
    {
        Array.Clear(Particles, 0, Particles.Length);
        cursor = timer = 0;
        previousScreenPosition = Main.screenPosition;
    }

    private static bool HasWork() => !Main.gameMenu && NihilityDomainSystem.IsDomainActive;

    public override void PostUpdateEverything() => UpdateAtmosphere();

    private static void UpdateAtmosphere()
    {
        if (!HasWork())
        {
            if (timer != 0)
                Reset();
            return;
        }
        if (Main.gamePaused)
            return;
        if (timer == 0)
            previousScreenPosition = Main.screenPosition;
        timer++;
        UpdateParticles();
        previousScreenPosition = Main.screenPosition;
        if (timer % DomainAtmosphereTuning.RainInterval == 0)
            SpawnRain();
        if (timer % DomainAtmosphereTuning.AshInterval == 0)
            SpawnAsh();
        if (timer % DomainAtmosphereTuning.FogInterval == 0)
            SpawnFog();
    }

    private static void UpdateParticles()
    {
        bool suspendRain = NihilityDomainSystem.UltWaveActive || HasActiveUltimate();
        for (int i = 0; i < Particles.Length; i++)
        {
            ref Particle p = ref Particles[i];
            if (p.Life == 0)
                continue;
            if (++p.Age >= p.Life)
            {
                p.Life = 0;
                continue;
            }
            float rate = p.Rain && suspendRain ? DomainAtmosphereTuning.SuspendedSpeed : 1f;
            p.Position +=
                p.Velocity * rate
                + (Main.screenPosition - previousScreenPosition) * (1f - p.Parallax);
        }
    }

    private static bool HasActiveUltimate()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.ModProjectile is SlashedDreamUltimate)
                return true;
        return false;
    }

    private static Vector2 ScreenToWorld(Vector2 screen) =>
        Vector2.Transform(screen, Matrix.Invert(Main.GameViewMatrix.TransformationMatrix))
        + Main.screenPosition;

    private static float Horizon() =>
        NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            new Vector2(Main.screenWidth, Main.screenHeight),
            Main.GameViewMatrix.TransformationMatrix
        ) * Main.screenHeight;

    private static void SpawnRain()
    {
        Vector2 pos = ScreenToWorld(new Vector2(Main.rand.NextFloat(Main.screenWidth), 0f));
        Add(
            pos,
            new Vector2(DomainAtmosphereTuning.RainDrift, DomainAtmosphereTuning.RainSpeed),
            Main.rand.NextBool(DomainAtmosphereTuning.CrimsonChance)
                ? DomainAtmosphereTuning.Crimson
                : DomainAtmosphereTuning.Silver,
            DomainAtmosphereTuning.RainLength,
            DomainAtmosphereTuning.Width,
            DomainAtmosphereTuning.RainAlpha,
            DomainAtmosphereTuning.RainLife,
            true
        );
    }

    private static void SpawnAsh()
    {
        Vector2 pos = ScreenToWorld(
            new Vector2(
                Main.rand.NextFloat(Main.screenWidth),
                Horizon()
                    + Main.rand.NextFloat(
                        -DomainAtmosphereTuning.SurfaceRange,
                        DomainAtmosphereTuning.SurfaceRange
                    )
            )
        );
        Add(
            pos,
            new Vector2(
                Main.rand.NextFloat(
                    -DomainAtmosphereTuning.AshDrift,
                    DomainAtmosphereTuning.AshDrift
                ),
                -DomainAtmosphereTuning.AshSpeed
            ),
            Main.rand.NextBool(DomainAtmosphereTuning.CrimsonChance)
                ? DomainAtmosphereTuning.Crimson
                : DomainAtmosphereTuning.Ash,
            DomainAtmosphereTuning.Width,
            DomainAtmosphereTuning.Width,
            DomainAtmosphereTuning.AshAlpha,
            DomainAtmosphereTuning.AshLife,
            false
        );
    }

    private static void SpawnFog()
    {
        Vector2 pos = ScreenToWorld(
            new Vector2(
                Main.rand.NextFloat(Main.screenWidth),
                Horizon()
                    + Main.rand.NextFloat(
                        -DomainAtmosphereTuning.FogHorizonRange,
                        DomainAtmosphereTuning.FogHorizonRange
                    )
            )
        );
        Add(
            pos,
            new Vector2(DomainAtmosphereTuning.FogSpeed, 0f),
            DomainAtmosphereTuning.Silver,
            DomainAtmosphereTuning.FogLength,
            DomainAtmosphereTuning.FogThickness,
            DomainAtmosphereTuning.FogAlpha,
            DomainAtmosphereTuning.FogLife,
            false
        );
    }

    internal static void EnqueueSlash(Vector2 position, Vector2 direction, float length)
    {
        if (Main.dedServ || !HasWork())
            return;
        direction = direction.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < DomainAtmosphereTuning.SprayCount; i++)
        {
            Vector2 velocity =
                direction.RotatedBy(
                    Main.rand.NextFloat(
                        -DomainAtmosphereTuning.SpraySpread,
                        DomainAtmosphereTuning.SpraySpread
                    )
                ) * DomainAtmosphereTuning.SpraySpeed;
            Add(
                position
                    + direction
                        * Main.rand.NextFloat(-length, length)
                        * DomainAtmosphereTuning.SprayPositionScale,
                velocity,
                DomainAtmosphereTuning.Silver,
                DomainAtmosphereTuning.SprayLength,
                DomainAtmosphereTuning.Width,
                DomainAtmosphereTuning.SprayAlpha,
                DomainAtmosphereTuning.SprayLife,
                false
            );
        }
    }

    private static void Add(
        Vector2 position,
        Vector2 velocity,
        Color color,
        float length,
        float width,
        float alpha,
        int life,
        bool rain
    )
    {
        Particles[cursor] = new Particle
        {
            Position = position,
            Velocity = velocity,
            Color = color,
            Length = length,
            Width = width,
            Alpha = alpha,
            Life = life,
            Rain = rain,
            Parallax = Main.rand.NextFloat(
                DomainAtmosphereTuning.ParallaxMin,
                DomainAtmosphereTuning.ParallaxMax
            ),
        };
        cursor = (cursor + 1) % Particles.Length;
    }

    private static void Draw(SpriteBatch batch, GraphicsDevice device)
    {
        batch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            foreach (Particle p in Particles)
            {
                if (p.Life == 0 || !NihilityDomainSystem.IsPositionInActiveDomain(p.Position))
                    continue;
                float fade = Math.Min(
                    1f,
                    Math.Min(p.Age, p.Life - p.Age) / DomainAtmosphereTuning.FadeTicks
                );
                Vector2 direction = p.Velocity.SafeNormalize(Vector2.UnitX);
                batch.Draw(
                    TextureAssets.MagicPixel.Value,
                    p.Position - Main.screenPosition,
                    null,
                    p.Color * (p.Alpha * fade * NihilityDomainSystem.DomainIntensity),
                    direction.ToRotation(),
                    Vector2.Zero,
                    new Vector2(p.Length * p.Parallax, p.Width),
                    SpriteEffects.None,
                    0f
                );
            }
        }
        finally
        {
            batch.End();
        }
    }
}
