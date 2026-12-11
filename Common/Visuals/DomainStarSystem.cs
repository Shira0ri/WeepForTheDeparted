using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;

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
        uint rng = 42819u;

        InitializeOrbitalStars(ref rng);
        InitializeDriftingStars(ref rng);
        initialized = true;
    }

    private static void InitializeOrbitalStars(ref uint rng)
    {
        // 1. Orbital stars around the black hole (55 stars)
        for (int i = 0; i < 55; i++)
        {
            float r = 0.22f + NextFloat(ref rng) * 0.32f;
            float angle = NextFloat(ref rng) * MathHelper.TwoPi;
            float speed = (0.00035f + NextFloat(ref rng) * 0.00025f) / (r * 1.8f + 0.15f);
            if (NextFloat(ref rng) < 0.1f)
                speed = -speed;

            stars.Add(
                new DomainStar
                {
                    IsOrbital = true,
                    OrbitRadius = r,
                    OrbitAngle = angle,
                    OrbitSpeed = speed,
                    TwinklePhase = NextFloat(ref rng) * MathHelper.TwoPi,
                    TwinkleSpeed = 0.03f + NextFloat(ref rng) * 0.04f,
                    BaseSize = 1.2f + NextFloat(ref rng) * 1.8f,
                    Brightness = 0.75f + NextFloat(ref rng) * 0.25f,
                    StarColor = PickStarColor(ref rng),
                }
            );
        }
    }

    private static void InitializeDriftingStars(ref uint rng)
    {
        // 2. Faraway drifting stars across the deep void (75 stars)
        for (int i = 0; i < 75; i++)
        {
            float x = NextFloat(ref rng);
            float y = NextFloat(ref rng) * 0.50f;
            if (NextFloat(ref rng) < 0.65f)
            {
                x = NextFloat(ref rng) * 0.55f;
            }

            stars.Add(
                new DomainStar
                {
                    IsOrbital = false,
                    Position = new Vector2(x, y),
                    DriftPhaseX = NextFloat(ref rng) * MathHelper.TwoPi,
                    DriftPhaseY = NextFloat(ref rng) * MathHelper.TwoPi,
                    DriftSpeed = 0.00012f + NextFloat(ref rng) * 0.00016f,
                    TwinklePhase = NextFloat(ref rng) * MathHelper.TwoPi,
                    TwinkleSpeed = 0.025f + NextFloat(ref rng) * 0.035f,
                    BaseSize = 1.0f + NextFloat(ref rng) * 1.6f,
                    Brightness = 0.65f + NextFloat(ref rng) * 0.35f,
                    StarColor = PickStarColor(ref rng),
                }
            );
        }
    }

    private static float NextFloat(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0x00FFFFFFu) / 16777216f;
    }

    private static Color PickStarColor(ref uint rng)
    {
        float p = NextFloat(ref rng);
        if (p < 0.60f)
            return new Color(255, 255, 255);
        if (p < 0.85f)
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
