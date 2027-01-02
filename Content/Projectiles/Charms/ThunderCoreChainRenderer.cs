using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;
using static WeepForTheDeparted.Content.Projectiles.Charms.ThunderCoreChainPlanner;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

/// <summary>
/// Client-side visual renderer and spark presenter for A6 Thunder Core Chain Lightning pulses.
/// Handles endpoint-anchored shader arcs, solo-boss surface corona arcs, node core flashes,
/// and DomainVfxQuality.Reduced scaling without touching combat authority.
/// </summary>
internal static class ThunderCoreChainRenderer
{
    private const float PrimaryFlashRadius = 30f;
    private const float NodeFlashRadius = 22f;
    private const float MinArcHalfWidth = 18f;
    private const float MaxArcHalfWidth = 44f;
    private const float MinArcJitter = 0.28f;
    private const float MaxArcJitter = 0.54f;

    internal static void AddOwnerCameraPunch(Player? owner, Vector2 focusPos)
    {
        if (Main.dedServ || owner == null || owner.whoAmI != Main.myPlayer)
            return;

        Main.instance.CameraModifiers.Add(
            new PunchCameraModifier(focusPos, Vector2.UnitY, 2.8f, 6f, 7, 1200f, "ThunderCoreBolt")
        );
    }

    internal static void SpawnNodeSparks(Vector2 pos, bool isPrimary, DomainVfxQuality quality)
    {
        if (Main.dedServ)
            return;

        int count = ThunderCoreChainPlanner.GetSparkCount(quality, isPrimary ? 10 : 4);
        for (int i = 0; i < count; i++)
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            float speed = isPrimary
                ? Main.rand.NextFloat(2.4f, 6.8f)
                : Main.rand.NextFloat(1.6f, 4.4f);
            Vector2 vel = angle.ToRotationVector2() * speed;
            Color col = (i % 3) switch
            {
                0 => new Color(255, 220, 255),
                1 => new Color(185, 45, 255),
                _ => new Color(255, 45, 80),
            };
            WeepParticles.Spawn<VoidSparkPrt>(
                pos + Main.rand.NextVector2Circular(10f, 10f),
                vel,
                col,
                Main.rand.NextFloat(0.68f, 0.98f)
            );
        }
    }

    internal static void DrawPulse(
        Vector2 primaryPos,
        int primaryWhoAmI,
        Vector2 primaryHitboxSize,
        bool soloCoronaActive,
        IReadOnlyList<ChainArc> arcs,
        int pulseAgeTicks,
        int arcLifetimeTicks,
        float seed,
        DomainVfxQuality quality
    )
    {
        if (Main.dedServ || arcLifetimeTicks <= 0)
            return;

        Vector2 livePrimary = ResolveLivePos(primaryWhoAmI, primaryPos);
        float primaryAge = MathHelper.Clamp(pulseAgeTicks / (float)arcLifetimeTicks, 0f, 1f);
        if (
            DrawShaderPulse(
                livePrimary,
                primaryHitboxSize,
                primaryAge,
                soloCoronaActive,
                arcs,
                pulseAgeTicks,
                arcLifetimeTicks,
                seed,
                quality
            )
        )
            return;

        DrawFallbackPulse(
            livePrimary,
            primaryHitboxSize,
            primaryAge,
            soloCoronaActive,
            arcs,
            pulseAgeTicks,
            arcLifetimeTicks,
            quality
        );
    }

    private static bool DrawShaderPulse(
        Vector2 livePrimary,
        Vector2 primaryHitboxSize,
        float primaryAge,
        bool soloCoronaActive,
        IReadOnlyList<ChainArc> arcs,
        int pulseAgeTicks,
        int arcLifetimeTicks,
        float seed,
        DomainVfxQuality quality
    )
    {
        Effect? fx = ShaderLoader.ThunderCoreShader;
        if (
            fx is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
        )
            return false;

        if (
            fx.Techniques["BoltTech"] is not { } boltTech
            || fx.Techniques["NodeFlashTech"] is not { } flashTech
        )
            return false;

        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return false;

        using var techScope = new ChrysosEffectTechniqueScope(fx);
        BindSharedParameters(fx, scope.ViewProjection, noise);

        float baseBranch = ThunderCoreChainPlanner.GetBranchIntensity(quality);
        int maxArcsPerWave = ThunderCoreChainPlanner.GetMaxVisualArcsPerWave(quality);

        fx.CurrentTechnique = boltTech;
        if (soloCoronaActive && primaryAge < 1f)
            DrawSoloCoronaArcs(
                scope.Device,
                fx,
                livePrimary,
                primaryHitboxSize,
                primaryAge,
                seed,
                quality
            );

        DrawChainArcs(
            scope.Device,
            fx,
            arcs,
            pulseAgeTicks,
            arcLifetimeTicks,
            seed,
            baseBranch,
            maxArcsPerWave
        );

        fx.CurrentTechnique = flashTech;
        if (primaryAge < 1f)
            DrawNodeFlash(scope.Device, fx, livePrimary, PrimaryFlashRadius, primaryAge, seed);

        DrawChainNodeFlashes(
            scope.Device,
            fx,
            arcs,
            pulseAgeTicks,
            arcLifetimeTicks,
            seed,
            maxArcsPerWave
        );
        return true;
    }

    private static void BindSharedParameters(Effect fx, Matrix viewProjection, Texture2D noise)
    {
        fx.Parameters["transformMatrix"]?.SetValue(viewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uOpacity"]?.SetValue(1.0f);
        fx.Parameters["uColHot"]?.SetValue(new Vector3(1.85f, 1.45f, 1.75f));
        fx.Parameters["uColCrimson"]?.SetValue(new Vector3(1.45f, 0.10f, 0.28f));
        fx.Parameters["uColViolet"]?.SetValue(new Vector3(0.72f, 0.16f, 1.25f));
        fx.Parameters["uNoiseTex"]?.SetValue(noise);
    }

    private static void DrawSoloCoronaArcs(
        GraphicsDevice device,
        Effect fx,
        Vector2 center,
        Vector2 hitboxSize,
        float age,
        float seed,
        DomainVfxQuality quality
    )
    {
        float rx = MathHelper.Clamp(hitboxSize.X * 0.55f, 22f, 76f);
        float ry = MathHelper.Clamp(hitboxSize.Y * 0.55f, 22f, 76f);
        int coronaCount = quality == DomainVfxQuality.Reduced ? 2 : 4;
        float baseAngle = seed * MathHelper.TwoPi;
        for (int i = 0; i < coronaCount; i++)
        {
            float a0 = baseAngle + i * (MathHelper.TwoPi / coronaCount);
            float a1 = a0 + 2.25f + ((i & 1) == 0 ? 0.35f : -0.25f);
            Vector2 p0 = center + new Vector2(MathF.Cos(a0) * rx, MathF.Sin(a0) * ry);
            Vector2 p1 = center + new Vector2(MathF.Cos(a1) * rx, MathF.Sin(a1) * ry);
            DrawArcQuad(device, fx, p0, p1, age, (seed + i * 0.23f) % 1f, 0.20f);
        }
    }

    private static void DrawChainArcs(
        GraphicsDevice device,
        Effect fx,
        IReadOnlyList<ChainArc> arcs,
        int pulseAgeTicks,
        int arcLifetimeTicks,
        float seed,
        float baseBranch,
        int maxArcsPerWave
    )
    {
        int currentWave = -1;
        int waveDrawn = 0;
        for (int i = 0; i < arcs.Count; i++)
        {
            ChainArc arc = arcs[i];
            if (arc.WaveIndex != currentWave)
            {
                currentWave = arc.WaveIndex;
                waveDrawn = 0;
            }

            if (waveDrawn >= maxArcsPerWave)
                continue;

            float age = (pulseAgeTicks - arc.SpawnTick) / (float)arcLifetimeTicks;
            if (age < 0f || age >= 1f)
                continue;

            waveDrawn++;
            Vector2 start = ResolveLivePos(arc.SourceWhoAmI, arc.SourcePos);
            Vector2 end = ResolveLivePos(arc.TargetWhoAmI, arc.TargetPos);
            float arcSeed = (seed + i * 0.173f + arc.WaveIndex * 0.091f) % 1f;
            DrawArcQuad(device, fx, start, end, age, arcSeed, baseBranch);
        }
    }

    private static void DrawChainNodeFlashes(
        GraphicsDevice device,
        Effect fx,
        IReadOnlyList<ChainArc> arcs,
        int pulseAgeTicks,
        int arcLifetimeTicks,
        float seed,
        int maxArcsPerWave
    )
    {
        int currentWave = -1;
        int waveDrawn = 0;
        for (int i = 0; i < arcs.Count; i++)
        {
            ChainArc arc = arcs[i];
            if (arc.WaveIndex != currentWave)
            {
                currentWave = arc.WaveIndex;
                waveDrawn = 0;
            }

            if (waveDrawn >= maxArcsPerWave)
                continue;

            float age = (pulseAgeTicks - arc.SpawnTick) / (float)arcLifetimeTicks;
            if (age < 0f || age >= 1f)
                continue;

            waveDrawn++;
            Vector2 target = ResolveLivePos(arc.TargetWhoAmI, arc.TargetPos);
            DrawNodeFlash(device, fx, target, NodeFlashRadius, age, (seed + i * 0.13f) % 1f);
        }
    }

    private static void DrawArcQuad(
        GraphicsDevice device,
        Effect fx,
        Vector2 start,
        Vector2 end,
        float age,
        float arcSeed,
        float baseBranch
    )
    {
        Vector2 axis = end - start;
        float len = axis.Length();
        if (len < 2f)
            return;

        float lenT = MathHelper.Clamp((len - 32f) / 220f, 0f, 1f);
        float halfWidth = MathHelper.Lerp(MinArcHalfWidth, MaxArcHalfWidth, lenT);
        float jitter = MathHelper.Lerp(MinArcJitter, MaxArcJitter, lenT);
        float branch = baseBranch * MathHelper.Lerp(0.45f, 1.0f, lenT);

        fx.Parameters["uSeed"]?.SetValue(arcSeed);
        fx.Parameters["uAge"]?.SetValue(age);
        fx.Parameters["uJitter"]?.SetValue(jitter);
        fx.Parameters["uBranch"]?.SetValue(branch);

        Vector2 perp = new Vector2(-axis.Y / len, axis.X / len) * halfWidth;
        WeepRenderScope.DrawQuad(device, fx, start - perp, start + perp, end - perp, end + perp);
    }

    private static void DrawNodeFlash(
        GraphicsDevice device,
        Effect fx,
        Vector2 pos,
        float radius,
        float age,
        float flashSeed
    )
    {
        fx.Parameters["uSeed"]?.SetValue(flashSeed);
        fx.Parameters["uAge"]?.SetValue(age);
        WeepRenderScope.DrawCenteredQuad(device, fx, pos, radius, radius);
    }

    private static void DrawFallbackPulse(
        Vector2 livePrimary,
        Vector2 primaryHitboxSize,
        float primaryAge,
        bool soloCoronaActive,
        IReadOnlyList<ChainArc> arcs,
        int pulseAgeTicks,
        int arcLifetimeTicks,
        DomainVfxQuality quality
    )
    {
        int maxArcsPerWave = ThunderCoreChainPlanner.GetMaxVisualArcsPerWave(quality);
        if (soloCoronaActive && primaryAge < 1f)
        {
            float alpha = 1f - primaryAge;
            float rx = MathHelper.Clamp(primaryHitboxSize.X * 0.5f, 20f, 64f);
            Vector2 p1 = livePrimary + new Vector2(-rx, -rx * 0.4f) - Main.screenPosition;
            Vector2 p2 = livePrimary + new Vector2(rx, rx * 0.4f) - Main.screenPosition;
            Weep2DPrimitives.DrawGlowLine(
                Main.spriteBatch,
                p1,
                p2,
                new Color(255, 245, 255) * alpha,
                new Color(185, 45, 255) * (0.85f * alpha),
                3f,
                12f
            );
        }

        int currentWave = -1;
        int waveDrawn = 0;
        for (int i = 0; i < arcs.Count; i++)
        {
            ChainArc arc = arcs[i];
            if (arc.WaveIndex != currentWave)
            {
                currentWave = arc.WaveIndex;
                waveDrawn = 0;
            }

            if (waveDrawn >= maxArcsPerWave)
                continue;

            float age = (pulseAgeTicks - arc.SpawnTick) / (float)arcLifetimeTicks;
            if (age < 0f || age >= 1f)
                continue;

            waveDrawn++;
            float alpha = 1f - age;
            Vector2 p1 = ResolveLivePos(arc.SourceWhoAmI, arc.SourcePos) - Main.screenPosition;
            Vector2 p2 = ResolveLivePos(arc.TargetWhoAmI, arc.TargetPos) - Main.screenPosition;
            Weep2DPrimitives.DrawGlowLine(
                Main.spriteBatch,
                p1,
                p2,
                new Color(255, 245, 255) * alpha,
                new Color(185, 45, 255) * (0.9f * alpha),
                3f,
                14f
            );
        }
    }

    internal static Vector2 ResolveLivePos(int whoAmI, Vector2 fallbackPos) =>
        whoAmI >= 0 && whoAmI < Main.maxNPCs && Main.npc[whoAmI] is { active: true } npc
            ? npc.Center
            : fallbackPos;
}
