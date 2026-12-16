using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only renderer for Naught's Beat-3 Katana Reality-Tear portals and
/// transient target-side exit portals.
/// Drawn behind projectiles via WeepWorldRenderHub (NPCsOverTiles pass).
/// </summary>
internal static class SpatialPortalRenderSystem
{
    private const float BaseQuadHalfWidth = 64f;
    private const float BaseQuadHalfHeight = 76f;
    private const float ExitPortalScale = 0.72f;

    [StructLayout(LayoutKind.Auto)]
    private struct ExitPortal
    {
        public int Owner;
        public Vector2 Position;
        public Vector2 TargetAnchor;
        public float Angle;
        public int RemainingTicks;
        public int AgeTicks;
        public float OpenProgress;
        public float FlareIntensity;
        public float CrackImpulse;
        public float Seed;
    }

    private static readonly List<ExitPortal> ExitPortals = new(
        WeepBalance.SpatialPortalExitMaxActive
    );

    private readonly struct TearUniforms(Effect fx)
    {
        public readonly EffectParameter? Open = fx.Parameters["uOpen"];
        public readonly EffectParameter? Crack = fx.Parameters["uCrack"];
        public readonly EffectParameter? Decay = fx.Parameters["uDecay"];
        public readonly EffectParameter? Collapse = fx.Parameters["uCollapse"];
        public readonly EffectParameter? ReachGlint = fx.Parameters["uReachGlint"];
        public readonly EffectParameter? Flare = fx.Parameters["uFlare"];
        public readonly EffectParameter? Fade = fx.Parameters["uFade"];
        public readonly EffectParameter? Seed = fx.Parameters["uSeed"];
    }

    internal static void ClearExitPortals() => ExitPortals.Clear();

    internal static void TriggerExitPortal(
        Player owner,
        Vector2 targetPos,
        Vector2 aimDir,
        int beat
    )
    {
        if (
            Main.dedServ
            || (uint)owner.whoAmI >= Main.maxPlayers
            || !WeepRenderScope.AllowsOwner(owner.whoAmI)
        )
            return;

        Vector2 dir = aimDir.LengthSquared() > 0.001f ? Vector2.Normalize(aimDir) : Vector2.UnitX;
        float reuseRadiusSq =
            WeepBalance.SpatialPortalExitReuseRadiusPx * WeepBalance.SpatialPortalExitReuseRadiusPx;

        Vector2 portalPos;
        int reuseIdx = FindReusableExitPortal(owner.whoAmI, targetPos, reuseRadiusSq);
        if (reuseIdx >= 0)
        {
            ExitPortal existing = ExitPortals[reuseIdx];
            int budgetLeft = WeepBalance.SpatialPortalExitMaxLifetimeTicks - existing.AgeTicks;
            existing.RemainingTicks = Math.Min(
                WeepBalance.SpatialPortalExitDurationTicks,
                budgetLeft
            );
            existing.TargetAnchor = targetPos;
            existing.FlareIntensity = 1f;
            existing.CrackImpulse = MathF.Max(existing.CrackImpulse, 0.55f);
            ExitPortals[reuseIdx] = existing;
            portalPos = existing.Position;
        }
        else
        {
            Vector2 perp = new(-dir.Y, dir.X);
            portalPos =
                targetPos
                - dir * WeepBalance.SpatialPortalExitOffsetPx
                + perp * Main.rand.NextFloat(-18f, 18f);
            float tearAngle =
                dir.ToRotation() + MathHelper.PiOver2 + Main.rand.NextFloat(-0.35f, 0.35f);

            if (ExitPortals.Count >= WeepBalance.SpatialPortalExitMaxActive)
                ExitPortals.RemoveAt(0);

            ExitPortals.Add(
                new ExitPortal
                {
                    Owner = owner.whoAmI,
                    Position = portalPos,
                    TargetAnchor = targetPos,
                    Angle = tearAngle,
                    RemainingTicks = WeepBalance.SpatialPortalExitDurationTicks,
                    AgeTicks = 0,
                    OpenProgress = 0.25f,
                    FlareIntensity = 1f,
                    CrackImpulse = 0.85f,
                    Seed = Main.rand.NextFloat(),
                }
            );
        }

        SpawnDuplicatedWeaponArc(owner.whoAmI, portalPos, targetPos, dir, beat);
        SpawnExitPortalSparks(portalPos, dir);
    }

    internal static void TickExitPortals()
    {
        if (Main.dedServ || Main.gamePaused || ExitPortals.Count == 0)
            return;

        for (int i = ExitPortals.Count - 1; i >= 0; i--)
        {
            ExitPortal e = ExitPortals[i];
            e.AgeTicks++;
            e.RemainingTicks--;
            if (
                e.RemainingTicks <= 0
                || e.AgeTicks >= WeepBalance.SpatialPortalExitMaxLifetimeTicks
            )
            {
                ExitPortals.RemoveAt(i);
                continue;
            }

            e.OpenProgress = MathF.Min(1f, e.OpenProgress + 0.22f);
            e.FlareIntensity = MathF.Max(0f, e.FlareIntensity - 0.14f);
            e.CrackImpulse = MathF.Max(0f, e.CrackImpulse - 0.12f);
            ExitPortals[i] = e;
        }
    }

    private static int FindReusableExitPortal(int ownerSlot, Vector2 targetPos, float reuseRadiusSq)
    {
        int bestIdx = -1;
        float bestDistSq = reuseRadiusSq;

        for (int i = 0; i < ExitPortals.Count; i++)
        {
            ExitPortal e = ExitPortals[i];
            if (e.Owner != ownerSlot || e.AgeTicks >= WeepBalance.SpatialPortalExitMaxLifetimeTicks)
                continue;

            float distSq = Vector2.DistanceSquared(e.TargetAnchor, targetPos);
            if (distSq <= bestDistSq)
            {
                bestDistSq = distSq;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private static void SpawnDuplicatedWeaponArc(
        int ownerSlot,
        Vector2 portalPos,
        Vector2 targetPos,
        Vector2 fallbackDir,
        int beat
    )
    {
        Vector2 slashVec = targetPos - portalPos;
        Vector2 slashDir =
            slashVec.LengthSquared() > 1f ? Vector2.Normalize(slashVec) : fallbackDir;
        int facing = slashDir.X >= 0f ? 1 : -1;
        int clampedBeat = Math.Clamp(beat, 0, WeepBalance.Active.ComboBaseReachPx.Length - 1);
        float reachPx = WeepBalance.Active.ComboBaseReachPx[clampedBeat];

        NaughtSlashArcDef def = NaughtSlashArcRenderer.BuildBeatDef(
            clampedBeat,
            slashDir.ToRotation(),
            facing,
            reachPx,
            Main.rand.NextFloat()
        );
        NaughtSlashRenderSystem.AddLingering(
            in def,
            portalPos,
            currentAge: 0f,
            speedMult: 1.15f,
            owner: ownerSlot
        );
    }

    private static void SpawnExitPortalSparks(Vector2 portalPos, Vector2 dir)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector2 vel =
                dir.RotatedBy(Main.rand.NextFloat(-0.75f, 0.75f)) * Main.rand.NextFloat(2.2f, 5.4f);
            int dustType = (i & 1) == 0 ? DustID.Shadowflame : DustID.RedTorch;
            var d = Dust.NewDustPerfect(portalPos, dustType, vel, 70, default, 0.95f);
            d.noGravity = true;
        }
    }

    internal static void DrawPortals(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (
            Main.dedServ
            || Main.gameMenu
            || (!SpatialPortalSystem.HasAnyActivePortal() && ExitPortals.Count == 0)
        )
            return;

        Effect? fx = ShaderLoader.SpatialPortalTearShader;
        Texture2D? noise = ChrysosShaderLoader.RiftNoise?.Value;
        if (fx == null || noise == null)
            return;

        using var scope = WeepPrimitiveScope.Begin(spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        float horizonY = NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            screenSize,
            Main.GameViewMatrix.TransformationMatrix
        );

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);
        fx.Parameters["uResolution"]?.SetValue(screenSize);
        fx.Parameters["uDomainCenter"]
            ?.SetValue(new Vector2(NihilityDomainVisualTuning.BlackHoleCenter.X, horizonY));
        fx.Parameters["uHorizonY"]?.SetValue(horizonY);
        fx.Parameters["uHorizonShape"]?.SetValue(NihilityDomainVisualTuning.HorizonShape);
        fx.Parameters["uDiskShape"]?.SetValue(NihilityDomainVisualTuning.DiskShape);
        TearUniforms uniforms = new(fx);

        float maxReachPx =
            WeepBalance.Active.ComboBaseReachPx[^1] + WeepBalance.SpatialPortalReachGlintPadPx;

        for (int ownerSlot = 0; ownerSlot < Main.maxPlayers; ownerSlot++)
        {
            SpatialPortalPool pool = SpatialPortalSystem.GetPool(ownerSlot);
            if (pool.Count == 0)
                continue;

            Player owner = Main.player[ownerSlot];
            if (!owner.active || !WeepRenderScope.AllowsOwner(ownerSlot))
                continue;

            DrawOwnerPortals(scope.Device, fx, in uniforms, owner, pool, maxReachPx);
        }

        if (ExitPortals.Count > 0)
            DrawExitPortals(scope.Device, fx, in uniforms);
    }

    private static void DrawExitPortals(GraphicsDevice device, Effect fx, in TearUniforms uniforms)
    {
        for (int i = 0; i < ExitPortals.Count; i++)
        {
            ExitPortal e = ExitPortals[i];
            if (!WeepRenderScope.AllowsOwner(e.Owner))
                continue;

            if (!IsWithinViewport(e.Position, BaseQuadHalfHeight * 1.2f))
                continue;

            float mpAlpha = e.Owner == Main.myPlayer ? 1f : WeepBalance.SpatialPortalMpOtherAlpha;
            float closeFade =
                e.RemainingTicks <= 8 ? MathHelper.Clamp(e.RemainingTicks / 8f, 0f, 1f) : 1f;
            float openVal = MathHelper.Clamp(e.OpenProgress * closeFade, 0.05f, 1f);
            float fade = mpAlpha * closeFade;
            if (fade <= 0.01f)
                continue;

            float collapseVal = e.RemainingTicks <= 10 ? 1f - e.RemainingTicks / 10f : 0f;
            uniforms.Open?.SetValue(openVal);
            uniforms.Crack?.SetValue(e.CrackImpulse);
            uniforms.Decay?.SetValue(0f);
            uniforms.Collapse?.SetValue(collapseVal);
            uniforms.ReachGlint?.SetValue(0f);
            uniforms.Flare?.SetValue(e.FlareIntensity);
            uniforms.Fade?.SetValue(fade);
            uniforms.Seed?.SetValue(e.Seed);

            WeepRenderScope.DrawCenteredQuad(
                device,
                fx,
                e.Position,
                BaseQuadHalfWidth * ExitPortalScale,
                BaseQuadHalfHeight * ExitPortalScale,
                e.Angle - MathHelper.PiOver2
            );
        }
    }

    private static void DrawOwnerPortals(
        GraphicsDevice device,
        Effect fx,
        in TearUniforms uniforms,
        Player owner,
        SpatialPortalPool pool,
        float maxReachPx
    )
    {
        bool isLocalOwner = owner.whoAmI == Main.myPlayer;
        float mpAlpha = isLocalOwner ? 1f : WeepBalance.SpatialPortalMpOtherAlpha;
        float maxReachSq = maxReachPx * maxReachPx;

        for (int i = 0; i < pool.Count; i++)
        {
            SpatialPortalPool.Entry entry = pool[i];
            if (!IsWithinViewport(entry.Position, BaseQuadHalfHeight * 1.5f))
                continue;

            DrawSinglePortal(
                device,
                fx,
                in uniforms,
                owner.MountedCenter,
                isLocalOwner,
                mpAlpha,
                maxReachPx,
                maxReachSq,
                entry
            );
        }
    }

    private static void DrawSinglePortal(
        GraphicsDevice device,
        Effect fx,
        in TearUniforms uniforms,
        Vector2 ownerCenter,
        bool isLocalOwner,
        float mpAlpha,
        float maxReachPx,
        float maxReachSq,
        SpatialPortalPool.Entry entry
    )
    {
        SpatialPortalPool.ComputeRenderScale(entry, out float widthScale, out float heightScale);

        bool isOpen = entry.State == SpatialPortalPool.State.Open;
        float openVal = isOpen ? MathHelper.Clamp(entry.OpenProgress, 0.05f, 1f) : 0f;
        float decayVal = isOpen
            ? MathHelper.Clamp(
                (float)entry.TicksLeft / WeepBalance.SpatialPortalOpenDurationTicks,
                0f,
                1f
            )
            : 0f;

        float collapseVal =
            isOpen
            && entry.TicksLeft > 0
            && entry.TicksLeft <= WeepBalance.SpatialPortalCollapseWarningTicks
                ? 1f - (float)entry.TicksLeft / WeepBalance.SpatialPortalCollapseWarningTicks
                : 0f;

        float reachGlint = 0f;
        if (isLocalOwner)
        {
            float distSq = Vector2.DistanceSquared(ownerCenter, entry.Position);
            if (distSq <= maxReachSq)
                reachGlint = 1f - MathF.Sqrt(distSq) / maxReachPx;
        }

        float spawnFade = MathHelper.Clamp(entry.SpawnPopProgress * 1.4f, 0.15f, 1f);
        float endFade =
            isOpen && entry.TicksLeft <= 6 ? MathHelper.Clamp(entry.TicksLeft / 6f, 0f, 1f) : 1f;
        float fade = mpAlpha * spawnFade * endFade;
        if (fade <= 0.01f)
            return;

        float seed = ((entry.Id * 0.6180339887f) % 1f + 1f) % 1f;
        uniforms.Open?.SetValue(openVal);
        uniforms.Crack?.SetValue(entry.CrackImpulse);
        uniforms.Decay?.SetValue(decayVal);
        uniforms.Collapse?.SetValue(collapseVal);
        uniforms.ReachGlint?.SetValue(reachGlint);
        uniforms.Flare?.SetValue(entry.FlareIntensity);
        uniforms.Fade?.SetValue(fade);
        uniforms.Seed?.SetValue(seed);

        WeepRenderScope.DrawCenteredQuad(
            device,
            fx,
            entry.Position,
            BaseQuadHalfWidth * widthScale,
            BaseQuadHalfHeight * heightScale,
            entry.Angle - MathHelper.PiOver2
        );
    }

    private static bool IsWithinViewport(Vector2 worldCenter, float pad)
    {
        float zoomX = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.X), 0.25f, 4f);
        float zoomY = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.Y), 0.25f, 4f);
        float halfW = Main.screenWidth * 0.5f / zoomX + pad;
        float halfH = Main.screenHeight * 0.5f / zoomY + pad;
        float camCenterX = Main.screenPosition.X + Main.screenWidth * 0.5f;
        float camCenterY = Main.screenPosition.Y + Main.screenHeight * 0.5f;
        return MathF.Abs(worldCenter.X - camCenterX) <= halfW
            && MathF.Abs(worldCenter.Y - camCenterY) <= halfH;
    }
}
