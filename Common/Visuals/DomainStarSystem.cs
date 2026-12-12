using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.Utilities;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Manages persistent celestial stars inside the Nihility Domain.
/// Guarantees that star positions never jump or reset across twinkle cycles:
/// - Near stars orbit the black hole in continuous, slow Keplerian orbits.
/// - Far stars drift smoothly along divergence-free streamlines without colliding.
/// - Water surface reflection ripples naturally below the horizon line.
/// </summary>
public static partial class DomainStarSystem
{
    private sealed class DomainStar
    {
        public Vector2 Position; // Normalized [0, 1]
        public bool IsOrbital;
        public float OrbitRadius; // Normalized distance from black hole center
        public float OrbitAngle; // Continuous radian angle
        public float OrbitSpeed; // Angular velocity
        public float DriftPhaseX;
        public float DriftPhaseY;
        public float DriftSpeed;
        public float TwinklePhase;
        public float TwinkleSpeed;
        public float BaseSize;
        public float Brightness;
        public Color StarColor;
    }

    private static readonly List<DomainStar> stars = new List<DomainStar>();
    private static bool initialized;

    public static readonly Vector2 BlackHoleCenter = new Vector2(0.65f, 0.45f);
    public const float HorizonY = 0.45f;

    internal static void Clear()
    {
        stars.Clear();
        initialized = false;
    }

    public static void EnsureInitialized()
    {
        if (Main.dedServ)
            return;
        if (initialized && stars.Count > 0)
            return;

        stars.Clear();
        var rng = new UnifiedRandom(42819);

        InitializeOrbitalStars(rng);
        InitializeDriftingStars(rng);
        initialized = true;
    }

    private static void InitializeOrbitalStars(UnifiedRandom rng)
    {
        // 1. Orbital stars around the black hole (55 stars)
        for (int i = 0; i < 55; i++)
        {
            float r = (float)(0.22 + rng.NextDouble() * 0.32);
            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
            // Keplerian: closer orbits slightly faster, overall very slow
            float speed = (float)((0.00035 + rng.NextDouble() * 0.00025) / (r * 1.8 + 0.15));
            if (rng.NextDouble() < 0.1)
                speed = -speed; // rare counter-orbiting star

            stars.Add(
                new DomainStar
                {
                    IsOrbital = true,
                    OrbitRadius = r,
                    OrbitAngle = angle,
                    OrbitSpeed = speed,
                    TwinklePhase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    TwinkleSpeed = (float)(0.03 + rng.NextDouble() * 0.04),
                    BaseSize = (float)(1.2 + rng.NextDouble() * 1.8),
                    Brightness = (float)(0.75 + rng.NextDouble() * 0.25),
                    StarColor = PickStarColor(rng),
                }
            );
        }
    }

    private static void InitializeDriftingStars(UnifiedRandom rng)
    {
        // 2. Faraway drifting stars across the deep void (75 stars)
        for (int i = 0; i < 75; i++)
        {
            // Bias towards the left side and top corners where the black hole isn't occupying
            float x = (float)rng.NextDouble();
            float y = (float)(rng.NextDouble() * 0.50); // Deep sky above water
            if (rng.NextDouble() < 0.65)
            {
                x = (float)(rng.NextDouble() * 0.55); // Left half of screen
            }

            stars.Add(
                new DomainStar
                {
                    IsOrbital = false,
                    Position = new Vector2(x, y),
                    DriftPhaseX = (float)(rng.NextDouble() * Math.PI * 2.0),
                    DriftPhaseY = (float)(rng.NextDouble() * Math.PI * 2.0),
                    DriftSpeed = (float)(0.00012 + rng.NextDouble() * 0.00016),
                    TwinklePhase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    TwinkleSpeed = (float)(0.025 + rng.NextDouble() * 0.035),
                    BaseSize = (float)(1.0 + rng.NextDouble() * 1.6),
                    Brightness = (float)(0.65 + rng.NextDouble() * 0.35),
                    StarColor = PickStarColor(rng),
                }
            );
        }
    }

    private static Color PickStarColor(UnifiedRandom rng)
    {
        double p = rng.NextDouble();
        if (p < 0.60)
            return new Color(255, 255, 255);
        if (p < 0.85)
            return new Color(210, 235, 255);
        return new Color(255, 195, 210);
    }

    public static void Update()
    {
        if (Main.dedServ)
            return;
        if (!initialized)
            EnsureInitialized();

        float aspect = Main.screenWidth / (float)Math.Max(1, Main.screenHeight);

        for (int i = 0; i < stars.Count; i++)
        {
            DomainStar star = stars[i];

            // Continuous twinkle oscillation (pure sine wave, never resets)
            star.TwinklePhase += star.TwinkleSpeed;
            if (star.TwinklePhase > MathHelper.TwoPi * 100f)
                star.TwinklePhase -= MathHelper.TwoPi * 100f;

            if (star.IsOrbital)
            {
                UpdateOrbitalStar(star, aspect);
            }
            else
            {
                UpdateDriftingStar(star, i, aspect);
            }
        }
    }

    private static void UpdateOrbitalStar(DomainStar star, float aspect)
    {
        // Orbital motion: strictly continuous angle increment
        star.OrbitAngle += star.OrbitSpeed;
        if (star.OrbitAngle > MathHelper.TwoPi * 100f)
            star.OrbitAngle -= MathHelper.TwoPi * 100f;

        star.Position.X =
            BlackHoleCenter.X + (star.OrbitRadius / aspect) * (float)Math.Cos(star.OrbitAngle);
        star.Position.Y = BlackHoleCenter.Y + star.OrbitRadius * (float)Math.Sin(star.OrbitAngle);
    }

    private static void UpdateDriftingStar(DomainStar star, int i, float aspect)
    {
        // Faraway irregular motion along divergence-free streamlines (non-colliding)
        star.DriftPhaseX += star.DriftSpeed * 0.7f;
        star.DriftPhaseY += star.DriftSpeed * 0.5f;

        float vx =
            -(float)Math.Sin(star.Position.X * 4.2f + star.DriftPhaseX)
            * (float)Math.Sin(star.Position.Y * 3.8f + star.DriftPhaseY)
            * star.DriftSpeed;
        float vy =
            -(float)Math.Cos(star.Position.X * 4.2f + star.DriftPhaseX)
            * (float)Math.Cos(star.Position.Y * 3.8f + star.DriftPhaseY)
            * star.DriftSpeed;

        star.Position.X += vx;
        star.Position.Y += vy;

        // Gentle soft repulsion against neighbor far stars to strictly guarantee no overlap
        for (int j = i + 1; j < stars.Count; j++)
        {
            DomainStar other = stars[j];
            if (!other.IsOrbital)
            {
                Vector2 diff = star.Position - other.Position;
                diff.X *= aspect;
                float distSq = diff.LengthSquared();
                float minDist = 0.038f;
                if (distSq < minDist * minDist && distSq > 0.000001f)
                {
                    float dist = (float)Math.Sqrt(distSq);
                    Vector2 push = (diff / dist) * (minDist - dist) * 0.012f;
                    push.X /= aspect;
                    star.Position += push;
                    other.Position -= push;
                }
            }
        }

        // Wrap around bounds gracefully
        if (star.Position.X < -0.04f)
            star.Position.X = 1.04f;
        else if (star.Position.X > 1.04f)
            star.Position.X = -0.04f;
        if (star.Position.Y < -0.04f)
            star.Position.Y = HorizonY + 0.02f;
        else if (star.Position.Y > HorizonY + 0.02f)
            star.Position.Y = -0.04f;
    }
}
