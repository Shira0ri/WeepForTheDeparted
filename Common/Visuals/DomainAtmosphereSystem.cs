using System;
using System.Runtime.InteropServices;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed partial class DomainAtmosphereSystem : ModSystem
{
    private enum ParticleKind
    {
        Rain,
        Ash,
        Fog,
        Spray,
        Splash,
        ImpactRing,
    }

    [StructLayout(LayoutKind.Auto)]
    private struct Particle
    {
        internal Vector2 Position;
        internal Vector2 Velocity;
        internal Color Color;
        internal float Length;
        internal float Width;
        internal float Alpha;
        internal float Parallax;
        internal float Age;
        internal int Life;
        internal ParticleKind Kind;
        internal float Bleed;
    }

    private static readonly Particle[] Particles = new Particle[DomainAtmosphereTuning.Capacity];
    private static Texture2D? streakTexture;
    private static Texture2D? fogTexture;
    private static Texture2D? ringTexture;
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
        DisposeTextures();
    }

    private static void DisposeTextures()
    {
        Texture2D? streak = streakTexture;
        Texture2D? fog = fogTexture;
        Texture2D? ring = ringTexture;
        streakTexture = fogTexture = ringTexture = null;
        if (Main.dedServ || (streak is null && fog is null && ring is null))
            return;
        Main.QueueMainThreadAction(() =>
        {
            if (streak is { IsDisposed: false })
                streak.Dispose();
            if (fog is { IsDisposed: false })
                fog.Dispose();
            if (ring is { IsDisposed: false })
                ring.Dispose();
        });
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
        {
            previousScreenPosition = Main.screenPosition;
            SeedAtmosphere();
        }
        timer++;
        UpdateParticles();
        previousScreenPosition = Main.screenPosition;
        if (timer % DomainAtmosphereTuning.RainInterval == 0)
            for (int i = 0; i < DomainAtmosphereTuning.RainSpawnCount; i++)
                SpawnRain(false);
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
            float rate =
                IsRainEffect(p.Kind) && suspendRain ? DomainAtmosphereTuning.SuspendedSpeed : 1f;
            p.Age += rate;
            if (p.Age >= p.Life)
            {
                p.Life = 0;
                continue;
            }
            if (p.Kind == ParticleKind.Spray)
                p.Velocity *= DomainAtmosphereTuning.SprayDrag;
            Vector2 next =
                p.Position
                + p.Velocity * rate
                + (Main.screenPosition - previousScreenPosition) * (1f - p.Parallax);
            if (p.Kind == ParticleKind.Rain && TryRainImpact(ref p, next))
                continue;
            p.Position = next;
            if (p.Kind == ParticleKind.Splash)
                p.Velocity.Y += DomainAtmosphereTuning.SplashGravity * rate;
        }
    }

    private static bool HasActiveUltimate()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.ModProjectile is SlashedDreamUltimate)
                return true;
        return false;
    }

    private static Vector2 ScreenToWorld(Vector2 screen)
    {
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        if (MathF.Abs(transform.Determinant()) <= 1e-6f)
            return screen + Main.screenPosition;
        return Vector2.Transform(screen, Matrix.Invert(transform)) + Main.screenPosition;
    }

    private static float Horizon() =>
        NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            new Vector2(Main.screenWidth, Main.screenHeight),
            Main.GameViewMatrix.TransformationMatrix
        ) * Main.screenHeight;

    private static void SeedAtmosphere()
    {
        for (int i = 0; i < DomainAtmosphereTuning.InitialRainCount; i++)
            SpawnRain(true);
        for (int i = 0; i < DomainAtmosphereTuning.InitialFogCount; i++)
        {
            SpawnFog();
            int index = (cursor + Particles.Length - 1) % Particles.Length;
            Particles[index].Age = Main.rand.Next(Particles[index].Life);
        }
    }

    private static void SpawnRain(bool seeded)
    {
        Vector2 pos = ScreenToWorld(
            new Vector2(
                Main.rand.NextFloat(Main.screenWidth),
                seeded
                    ? Main.rand.NextFloat(MathHelper.Clamp(Horizon(), 0f, Main.screenHeight))
                    : 0f
            )
        );
        if (NihilityDomainSystem.HasWaterline && pos.Y >= NihilityDomainSystem.WaterlineWorldY)
            return;
        Add(
            pos,
            new Vector2(DomainAtmosphereTuning.RainDrift, DomainAtmosphereTuning.RainSpeed),
            DomainAtmosphereTuning.Silver,
            DomainAtmosphereTuning.RainLength,
            DomainAtmosphereTuning.RainWidth,
            DomainAtmosphereTuning.RainAlpha,
            DomainAtmosphereTuning.RainLife,
            ParticleKind.Rain
        );
        int index = (cursor + Particles.Length - 1) % Particles.Length;
        TryRainImpact(ref Particles[index], Particles[index].Position);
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
            ParticleKind.Ash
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
            Main.rand.NextBool(DomainAtmosphereTuning.CrimsonChance)
                ? DomainAtmosphereTuning.FogCrimson
                : DomainAtmosphereTuning.Ash,
            DomainAtmosphereTuning.FogLength,
            DomainAtmosphereTuning.FogThickness,
            DomainAtmosphereTuning.FogAlpha,
            DomainAtmosphereTuning.FogLife,
            ParticleKind.Fog
        );
    }

    internal static void EnqueueSlash(
        Vector2 position,
        Vector2 direction,
        float length,
        float strength
    )
    {
        if (!HasWork())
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
                Main.rand.NextBool()
                    ? DomainAtmosphereTuning.Crimson
                    : DomainAtmosphereTuning.Silver,
                DomainAtmosphereTuning.SprayLength,
                DomainAtmosphereTuning.SprayWidth,
                DomainAtmosphereTuning.SprayAlpha,
                DomainAtmosphereTuning.SprayLife,
                ParticleKind.Spray,
                strength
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
        ParticleKind kind,
        float bleed = 0f
    )
    {
        Particles[cursor] = new Particle
        {
            Position = position,
            Velocity = velocity,
            Color = color,
            Length =
                length
                * Main.rand.NextFloat(
                    DomainAtmosphereTuning.SizeMin,
                    DomainAtmosphereTuning.SizeMax
                ),
            Width =
                width
                * Main.rand.NextFloat(
                    DomainAtmosphereTuning.SizeMin,
                    DomainAtmosphereTuning.SizeMax
                ),
            Alpha = alpha,
            Life = life,
            Kind = kind,
            Bleed = bleed,
            Parallax = Main.rand.NextFloat(
                DomainAtmosphereTuning.ParallaxMin,
                DomainAtmosphereTuning.ParallaxMax
            ),
        };
        if (
            kind == ParticleKind.Rain
            && Particles[cursor].Parallax >= DomainAtmosphereTuning.ForegroundParallax
        )
            Particles[cursor].Color = DomainAtmosphereTuning.RainCrimson;
        cursor = (cursor + 1) % Particles.Length;
    }

    private static void Draw(SpriteBatch batch, GraphicsDevice device)
    {
        EnsureTextures(device);
        DrawParticles(batch, false);
        DrawParticles(batch, true);
    }

    private static void DrawParticles(SpriteBatch batch, bool luminous)
    {
        batch.Begin(
            SpriteSortMode.Deferred,
            luminous ? BlendState.Additive : BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            foreach (Particle p in Particles)
                if (
                    p.Life != 0
                    && (
                        p.Kind == ParticleKind.Rain
                        || p.Kind == ParticleKind.Spray
                        || p.Kind == ParticleKind.Splash
                        || p.Kind == ParticleKind.ImpactRing
                    ) == luminous
                    && NihilityDomainSystem.IsPositionInActiveDomain(p.Position)
                )
                    DrawParticle(batch, p);
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawParticle(SpriteBatch batch, Particle p)
    {
        if (p.Kind == ParticleKind.ImpactRing)
        {
            DrawImpactRing(batch, p);
            return;
        }
        if (p.Life <= 0)
            return;
        float progress = p.Age / p.Life;
        float fade =
            p.Kind == ParticleKind.Fog
                ? MathF.Sin(progress * MathF.PI)
                : Math.Min(1f, Math.Min(p.Age, p.Life - p.Age) / DomainAtmosphereTuning.FadeTicks);
        Texture2D? texture = p.Kind == ParticleKind.Fog ? fogTexture : streakTexture;
        if (texture is not { IsDisposed: false } || texture.Width <= 0 || texture.Height <= 0)
            return;
        float rotation =
            p.Kind == ParticleKind.Fog ? 0f : p.Velocity.SafeNormalize(Vector2.UnitX).ToRotation();
        float width =
            p.Width
            * (
                p.Kind == ParticleKind.Spray
                    ? 1f - progress * DomainAtmosphereTuning.SprayTaper
                    : 1f
            );
        Vector2 scale = new(p.Length * p.Parallax / texture.Width, width / texture.Height);
        Vector2 origin = new(texture.Width * 0.5f, texture.Height * 0.5f);
        float alpha = p.Alpha * fade * NihilityDomainSystem.DomainIntensity;
        if (p.Kind == ParticleKind.Spray && p.Bleed >= DomainAtmosphereTuning.BleedThreshold)
            batch.Draw(
                texture,
                p.Position - Main.screenPosition,
                null,
                DomainAtmosphereTuning.FogCrimson * (alpha * DomainAtmosphereTuning.BleedAlpha),
                rotation,
                origin,
                scale * DomainAtmosphereTuning.BleedScale,
                SpriteEffects.None,
                0f
            );
        batch.Draw(
            texture,
            p.Position - Main.screenPosition,
            null,
            p.Color * alpha,
            rotation,
            origin,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    private static void EnsureTextures(GraphicsDevice device)
    {
        if (ringTexture is not { IsDisposed: false })
            ringTexture = CreateRingTexture(device);
        if (streakTexture is not { IsDisposed: false })
            streakTexture = CreateTexture(device, false);
        if (fogTexture is not { IsDisposed: false })
            fogTexture = CreateTexture(device, true);
    }

    private static Texture2D CreateTexture(GraphicsDevice device, bool fog)
    {
        int width = DomainAtmosphereTuning.TextureWidth;
        int height = DomainAtmosphereTuning.TextureHeight;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float v = (y + 0.5f) / height * 2f - 1f;
                float alpha = fog
                    ? MathF.Max(
                        0f,
                        MathF.Exp(
                            -DomainAtmosphereTuning.FogFalloff
                                * ((u * 2f - 1f) * (u * 2f - 1f) + v * v)
                        ) - DomainAtmosphereTuning.FogEdge
                    )
                    : MathF.Pow(u, DomainAtmosphereTuning.StreakTailPower)
                        * MathF.Max(
                            0f,
                            1f
                                - MathF.Abs(v)
                                    / MathF.Max(
                                        DomainAtmosphereTuning.StreakTipFloor,
                                        1f - u * DomainAtmosphereTuning.StreakTipTaper
                                    )
                        )
                        * MathF.Min(1f, (1f - u) * DomainAtmosphereTuning.StreakHeadFalloff);
                pixels[y * width + x] = Color.White * alpha;
            }
        }
        Texture2D texture = new(device, width, height);
        texture.SetData(pixels);
        return texture;
    }
}
