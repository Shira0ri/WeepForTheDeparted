using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

/// <summary>
/// Client 2.5D perspective renderer consuming Ult3DScene snapshots in two passes
/// bracketing Terraria's native player draw via ChrysosWorldRender:
/// - DrawBeforePlayers: far (-Z) SlashShader ribbons, Z-sorted NihilityAfterimageRenderer afterimages, and far 3D blade.
/// - DrawAfterPlayers: front 3D blade/sheath, near (+Z) SlashShader ribbons, cleaved reality seams, crimson vignette, and gleam flashes.
/// </summary>
public static class Ult3DRenderHandle
{
    private static readonly List<Ult3DScene> activeScenesScratch = new();

    private static Texture2D? cachedUltBladeTex;
    private static Texture2D? cachedSheathTex;
    private static Texture2D? cachedHiltTex;
    private static Texture2D? cachedBrushTex;
    private static Texture2D? cachedNoiseTex;

    private static int renderErrorCooldown;
    private static int consecutiveRenderErrors;
    private static long lastCooldownDecrementTick = -1;
    private static long beforePassSucceededTick = -1;
    private static ILog? logger;
    private const int ErrorRetryCooldownTicks = 60;
    private const int MaxConsecutiveRenderErrors = 5;

    internal static void SetLogger(ILog? modLogger) => logger = modLogger;

    public static bool IsUltShaderAndRenderHealthy { get; private set; } = true;
    internal static int RenderErrorCooldown => renderErrorCooldown;
    internal static int ConsecutiveRenderErrors => consecutiveRenderErrors;
    internal static long BeforePassSucceededTick => beforePassSucceededTick;
    internal static bool RibbonCacheValidForFrame => Ult3DRibbonPass.ValidForFrame;
    internal static int RibbonCacheEntryCount => Ult3DRibbonPass.EntryCount;

    internal static void ClearRibbonCache() => Ult3DRibbonPass.ClearCache();

    internal static void PruneInactiveRibbonCache(IReadOnlyList<Ult3DScene> activeScenes) =>
        Ult3DRibbonPass.PruneInactive(activeScenes);

    internal static void MarkRibbonCacheFrame(int renderId, int index, uint currentTick) =>
        Ult3DRibbonPass.MarkFrame(renderId, index, currentTick);

    internal static void RecordBeforePassSuccess(uint currentTick) =>
        beforePassSucceededTick = currentTick;

    internal static void RecordAfterPassSuccess(uint currentTick)
    {
        if (beforePassSucceededTick == currentTick)
        {
            consecutiveRenderErrors = 0;
            beforePassSucceededTick = -1;
        }
    }

    internal static void ResetSessionHealth()
    {
        IsUltShaderAndRenderHealthy = true;
        renderErrorCooldown = 0;
        consecutiveRenderErrors = 0;
        lastCooldownDecrementTick = -1;
        beforePassSucceededTick = -1;
        Ult3DRibbonPass.ResetCache();
    }

    private static bool CanAttemptUltRender() => CanAttemptUltRender(Main.GameUpdateCount);

    internal static bool CanAttemptUltRender(uint currentTick)
    {
        if (!IsUltShaderAndRenderHealthy)
            return false;
        if (renderErrorCooldown > 0)
        {
            if (lastCooldownDecrementTick != currentTick)
            {
                lastCooldownDecrementTick = currentTick;
                renderErrorCooldown--;
            }
            return false;
        }
        return lastCooldownDecrementTick != currentTick;
    }

    private static void RecordUltRenderFailure(string passName, Exception ex) =>
        RecordUltRenderFailure(passName, ex, Main.GameUpdateCount);

    internal static void RecordUltRenderFailure(string passName, Exception ex, uint currentTick)
    {
        consecutiveRenderErrors++;
        renderErrorCooldown = ErrorRetryCooldownTicks;
        lastCooldownDecrementTick = currentTick;
        beforePassSucceededTick = -1;
        Ult3DRibbonPass.ResetCache();
        if (consecutiveRenderErrors >= MaxConsecutiveRenderErrors)
            IsUltShaderAndRenderHealthy = false;
        logger?.Warn(
            $"[Ult3DRenderHandle] {passName} failure ({consecutiveRenderErrors}/{MaxConsecutiveRenderErrors}).",
            ex
        );
    }

    internal static void DisposeAllResources()
    {
        ResetSessionHealth();
        cachedUltBladeTex = null;
        cachedSheathTex = null;
        cachedHiltTex = null;
        cachedBrushTex = null;
        cachedNoiseTex = null;
        Ult3DRibbonPass.DisposeBuffers();
        Ult3DEnvironmentPass.ClearScratch();
        activeScenesScratch.Clear();
    }

    private static void CollectActiveUltimates()
    {
        activeScenesScratch.Clear();
        IReadOnlyList<Ult3DScene> scenes = WeepVisualFrameBuckets.ActiveUltScenes;
        for (int i = 0; i < scenes.Count; i++)
        {
            Ult3DScene scene = scenes[i];
            if (scene.IsActive && WeepRenderScope.AllowsOwner(scene.OwnerSlot))
                activeScenesScratch.Add(scene);
        }
    }

    private static void EnsureAssets()
    {
        if (cachedUltBladeTex is not { IsDisposed: false })
            cachedUltBladeTex = TryLoadTexture(
                "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade"
            );
        if (cachedSheathTex is not { IsDisposed: false })
            cachedSheathTex = TryLoadTexture(
                "WeepForTheDeparted/Content/Items/Weapons/NaughtSheathBody"
            ) ?? TryLoadTexture("WeepForTheDeparted/Content/Items/Weapons/NaughtSheath");
        if (cachedHiltTex is not { IsDisposed: false })
            cachedHiltTex = TryLoadTexture(
                "WeepForTheDeparted/Content/Items/Weapons/NaughtUnsheathHilt"
            );
        if (cachedBrushTex is not { IsDisposed: false })
            cachedBrushTex = ChrysosShaders.SlashBrush01?.Value;
        if (cachedNoiseTex is not { IsDisposed: false })
            cachedNoiseTex = ChrysosShaders.RiftNoise?.Value;
    }

    private static Texture2D? TryLoadTexture(string path)
    {
        if (!ModContent.HasAsset(path))
            return null;
        Asset<Texture2D> asset = ModContent.Request<Texture2D>(
            path,
            AssetRequestMode.ImmediateLoad
        );
        return asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    internal static void DrawBeforePlayers(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.gameMenu || Main.dedServ || graphicsDevice.IsDisposed)
            return;

        CollectActiveUltimates();
        if (activeScenesScratch.Count == 0)
            return;

        Effect? ultQuad = ShaderLoader.UltQuadShader;
        if (!CanAttemptUltRender() || ultQuad is not { IsDisposed: false })
            return;

        EnsureAssets();
        Ult3DRibbonPass.BeginFrame(Main.GameUpdateCount);
        Matrix transformMatrix = WeepRenderScope.BuildWorldViewProjection(graphicsDevice);
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            graphicsDevice,
            restoreRenderTargets: false
        );

        try
        {
            for (int i = 0; i < activeScenesScratch.Count; i++)
            {
                RenderUltimateBehindPlayer(
                    spriteBatch,
                    graphicsDevice,
                    ultQuad,
                    transformMatrix,
                    activeScenesScratch[i]
                );
            }
            RecordBeforePassSuccess(Main.GameUpdateCount);
        }
        catch (Exception ex)
            when (ex is InvalidOperationException or ObjectDisposedException or ArgumentException)
        {
            RecordUltRenderFailure(nameof(DrawBeforePlayers), ex);
        }
    }

    internal static void DrawAfterPlayers(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.gameMenu || Main.dedServ || graphicsDevice.IsDisposed)
            return;

        CollectActiveUltimates();
        if (activeScenesScratch.Count == 0)
            return;

        Effect? ultQuad = ShaderLoader.UltQuadShader;
        if (!CanAttemptUltRender() || ultQuad is not { IsDisposed: false })
            return;

        EnsureAssets();
        Ult3DRibbonPass.EnsureFrameValid(Main.GameUpdateCount);
        Matrix transformMatrix = WeepRenderScope.BuildWorldViewProjection(graphicsDevice);
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            graphicsDevice,
            restoreRenderTargets: false
        );

        try
        {
            for (int i = 0; i < activeScenesScratch.Count; i++)
            {
                RenderUltimateFrontOfPlayer(
                    spriteBatch,
                    graphicsDevice,
                    ultQuad,
                    transformMatrix,
                    activeScenesScratch[i]
                );
            }
            RecordAfterPassSuccess(Main.GameUpdateCount);
        }
        catch (Exception ex)
            when (ex is InvalidOperationException or ObjectDisposedException or ArgumentException)
        {
            RecordUltRenderFailure(nameof(DrawAfterPlayers), ex);
        }
        finally
        {
            Ult3DRibbonPass.ClearCache();
            Ult3DRibbonPass.PruneInactive(activeScenesScratch);
        }
    }

    private static void RenderUltimateBehindPlayer(
        SpriteBatch sb,
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        Ult3DScene scene
    )
    {
        if (scene.Owner == null)
            return;

        Vector2 origin = scene.SafeFrameOrigin;
        int facing = scene.LockedFacingDir;
        float playerZ = scene.PlayerPos3D.Z;

        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        // 1. Far Layer of 3D Slash Ribbons (behind player in Z)
        Ult3DRibbonPass.DrawSplit(
            gd,
            transformMatrix,
            scene,
            origin,
            facing,
            playerZ,
            cachedBrushTex,
            cachedNoiseTex,
            drawNearHalf: false
        );

        // 3. Z-sorted 3D Afterimage Ghosts via native NihilityAfterimageRenderer directly onto screenTarget
        Ult3DEnvironmentPass.DrawAfterimages(sb, scene, origin, facing);

        // 4a. Blade behind player when mid-Z sits further back than player Z
        if (!scene.IsSheathPoseActive && scene.BladeMidZ < playerZ - 6f)
        {
            Ult3DWeaponPass.DrawBladeGhostsAndSword(
                gd,
                ultQuad,
                transformMatrix,
                scene,
                origin,
                facing,
                cachedUltBladeTex
            );
        }
    }

    private static void RenderUltimateFrontOfPlayer(
        SpriteBatch sb,
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        Ult3DScene scene
    )
    {
        if (scene.Owner == null)
            return;

        Vector2 origin = scene.SafeFrameOrigin;
        int facing = scene.LockedFacingDir;
        float playerZ = scene.PlayerPos3D.Z;

        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        // 4b. Blade / Sheath in front of native player
        bool drawBladeBehind = !scene.IsSheathPoseActive && scene.BladeMidZ < playerZ - 6f;
        if (!drawBladeBehind)
        {
            if (scene.IsSheathPoseActive)
            {
                Ult3DSheathPass.DrawSheathAndHilt3D(
                    sb,
                    scene,
                    origin,
                    facing,
                    cachedSheathTex,
                    cachedHiltTex,
                    cachedUltBladeTex
                );
            }
            else
            {
                Ult3DWeaponPass.DrawBladeGhostsAndSword(
                    gd,
                    ultQuad,
                    transformMatrix,
                    scene,
                    origin,
                    facing,
                    cachedUltBladeTex
                );
            }
        }

        // 5. Near Layer of 3D Slash Ribbons (in front of player in Z)
        Ult3DRibbonPass.DrawSplit(
            gd,
            transformMatrix,
            scene,
            origin,
            facing,
            playerZ,
            cachedBrushTex,
            cachedNoiseTex,
            drawNearHalf: true
        );

        // 6. Monumental Cleaved Reality Seams (Stygian Resurge & dimensional scars)
        Ult3DSeamsPass.DrawCleavedSeams(gd, transformMatrix, scene, cachedBrushTex, cachedNoiseTex);

        // 7. Subtle Dark-Crimson Edge Vignette Anchoring Smooth Camera Glides
        float vignetteIntensity =
            !WeepRenderScope.IsReflectionCapture && scene.Owner.whoAmI == Main.myPlayer
                ? WeepVisualHost.GetLocalPlayerVignettes().UltCameraIntensity
                : 0f;
        if (vignetteIntensity > 0.01f)
        {
            Ult3DEnvironmentPass.DrawFramingVignette(gd, ultQuad, vignetteIntensity);
        }

        // 8. Scabbard Mouth / Blade Condensation Anamorphic Gleam Flashes
        Ult3DSeamsPass.DrawGleamFlashes(sb, scene);
    }
}
