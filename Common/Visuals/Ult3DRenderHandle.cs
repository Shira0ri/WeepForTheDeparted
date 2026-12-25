using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client ModSystem rendering 2.5D perspective layers for SlashedDreamUltimate in two passes
/// bracketing Terraria's native player draw via ChrysosWorldRenderSystem:
/// - DrawBeforePlayers: water ripples, far (-Z) SlashShader ribbons, Z-sorted NihilityAfterimageRenderer afterimages, and far 3D blade.
/// - DrawAfterPlayers: front 3D blade/sheath, near (+Z) SlashShader ribbons, cleaved reality seams, crimson vignette, and gleam flashes.
/// </summary>
public static partial class Ult3DRenderHandle
{
    private static readonly List<SlashedDreamUltimate> activeUltsScratch = new();
    private static readonly List<UltAfterimage3D> sortedAfterimagesScratch = new();
    private static readonly List<ChrysosVertex2D> farRibbonVertsScratch = new();
    private static readonly List<ChrysosVertex2D> nearRibbonVertsScratch = new();
    private static ChrysosVertex2D[] ribbonDrawBuffer = new ChrysosVertex2D[256];

    private static BlendState? additiveBlend;
    private static BlendState AdditiveBlend =>
        additiveBlend ??= new BlendState
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.One,
        };

    private static Texture2D? cachedUltBladeTex;
    private static Texture2D? cachedSheathTex;
    private static Texture2D? cachedHiltTex;
    private static Texture2D? cachedBrushTex;
    private static Texture2D? cachedNoiseTex;

    private static int renderErrorCooldown;
    private static int consecutiveRenderErrors;
    private static long lastCooldownDecrementTick = -1;
    private static long beforePassSucceededTick = -1;
    private static bool ribbonCacheValidForFrame;
    private static uint ribbonCacheTick;
    private const int ErrorRetryCooldownTicks = 60;
    private const int MaxConsecutiveRenderErrors = 5;

    public static bool IsUltShaderAndRenderHealthy { get; private set; } = true;
    internal static int RenderErrorCooldown => renderErrorCooldown;
    internal static int ConsecutiveRenderErrors => consecutiveRenderErrors;
    internal static long BeforePassSucceededTick => beforePassSucceededTick;
    internal static bool RibbonCacheValidForFrame => ribbonCacheValidForFrame;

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
        ClearRibbonCache();
        ribbonCache.Clear();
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
        ClearRibbonCache();
        ribbonCache.Clear();
        if (consecutiveRenderErrors >= MaxConsecutiveRenderErrors)
            IsUltShaderAndRenderHealthy = false;
        ModContent
            .GetInstance<WeepForTheDepartedMod>()
            ?.Logger.Warn(
                $"[Ult3DRenderHandle] {passName} failure ({consecutiveRenderErrors}/{MaxConsecutiveRenderErrors}).",
                ex
            );
    }

    internal static void DisposeAllResources()
    {
        ResetSessionHealth();
        BlendState? oldBlend = additiveBlend;
        additiveBlend = null;
        if (!Main.dedServ && oldBlend is not null)
        {
            Main.QueueMainThreadAction(() =>
            {
                if (!oldBlend.IsDisposed)
                    oldBlend.Dispose();
            });
        }
        cachedUltBladeTex = null;
        cachedSheathTex = null;
        cachedHiltTex = null;
        cachedBrushTex = null;
        cachedNoiseTex = null;
        farRibbonVertsScratch.Clear();
        nearRibbonVertsScratch.Clear();
        sortedAfterimagesScratch.Clear();
        activeUltsScratch.Clear();
        ribbonCache.Clear();
    }

    private static void CollectActiveUltimates()
    {
        activeUltsScratch.Clear();
        IReadOnlyList<SlashedDreamUltimate> ults = WeepWorldRenderHub.ActiveUlts;
        for (int i = 0; i < ults.Count; i++)
        {
            SlashedDreamUltimate ult = ults[i];
            if (
                ult.Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(ult.Projectile))
            )
                activeUltsScratch.Add(ult);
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
            cachedBrushTex = ChrysosShaderLoader.SlashBrush01?.Value;
        if (cachedNoiseTex is not { IsDisposed: false })
            cachedNoiseTex = ChrysosShaderLoader.RiftNoise?.Value;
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

    private static void ApplyUltQuadPass(
        Effect ultQuad,
        string techniqueName,
        Matrix transformMatrix,
        Texture2D texture,
        Color silhouetteColor,
        float silhouetteStrength
    )
    {
        if (ultQuad.IsDisposed)
            return;
        using var techniqueScope = new ChrysosEffectTechniqueScope(ultQuad);
        EffectTechnique? tech = ultQuad.Techniques[techniqueName];
        if (tech != null)
            ultQuad.CurrentTechnique = tech;

        EffectTechnique? activeTech = ultQuad.CurrentTechnique;
        Texture2D? quadTex = texture ?? TextureAssets.MagicPixel?.Value;
        if (activeTech is not { Passes.Count: > 0 } || quadTex is not { IsDisposed: false })
            return;

        ultQuad.Parameters["transformMatrix"]?.SetValue(transformMatrix);
        ultQuad.Parameters["uQuadTex"]?.SetValue(quadTex);
        ultQuad
            .Parameters["uSilhouetteColor"]
            ?.SetValue(
                new Vector4(
                    silhouetteColor.R / 255f,
                    silhouetteColor.G / 255f,
                    silhouetteColor.B / 255f,
                    silhouetteColor.A / 255f
                )
            );
        ultQuad.Parameters["uSilhouetteStrength"]?.SetValue(silhouetteStrength);
        activeTech.Passes[0].Apply();
    }

    internal static void DrawBeforePlayers(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.gameMenu || Main.dedServ || graphicsDevice.IsDisposed)
            return;

        CollectActiveUltimates();
        if (activeUltsScratch.Count == 0)
            return;

        Effect? ultQuad = ShaderLoader.UltQuadShader;
        if (!CanAttemptUltRender() || ultQuad is not { IsDisposed: false })
            return;

        EnsureAssets();
        ClearRibbonCache();
        ribbonCacheTick = Main.GameUpdateCount;
        ribbonCacheValidForFrame = true;
        Matrix transformMatrix = WeepRenderScope.BuildWorldViewProjection(graphicsDevice);
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            graphicsDevice,
            restoreRenderTargets: false
        );

        try
        {
            for (int i = 0; i < activeUltsScratch.Count; i++)
            {
                RenderUltimateBehindPlayer(
                    spriteBatch,
                    graphicsDevice,
                    ultQuad,
                    transformMatrix,
                    activeUltsScratch[i]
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
        if (activeUltsScratch.Count == 0)
            return;

        Effect? ultQuad = ShaderLoader.UltQuadShader;
        if (!CanAttemptUltRender() || ultQuad is not { IsDisposed: false })
            return;

        EnsureAssets();
        if (!ribbonCacheValidForFrame || ribbonCacheTick != Main.GameUpdateCount)
            ClearRibbonCache();
        Matrix transformMatrix = WeepRenderScope.BuildWorldViewProjection(graphicsDevice);
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            graphicsDevice,
            restoreRenderTargets: false
        );

        try
        {
            for (int i = 0; i < activeUltsScratch.Count; i++)
            {
                RenderUltimateFrontOfPlayer(
                    spriteBatch,
                    graphicsDevice,
                    ultQuad,
                    transformMatrix,
                    activeUltsScratch[i]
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
            ClearRibbonCache();
        }
    }

    private static void RenderUltimateBehindPlayer(
        SpriteBatch sb,
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        SlashedDreamUltimate ult
    )
    {
        if (ult.Owner == null)
            return;

        Vector2 origin = ult.SafeFrameOrigin;
        int facing = ult.LockedFacingDir;
        float playerZ = ult.PlayerPos3D.Z;

        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        // 1. Far Layer of 3D Slash Ribbons (behind player in Z)
        DrawSlashRibbonsSplit(
            gd,
            transformMatrix,
            ult,
            origin,
            facing,
            playerZ,
            drawNearHalf: false
        );

        // 3. Z-sorted 3D Afterimage Ghosts via native NihilityAfterimageRenderer directly onto screenTarget
        DrawAfterimages(sb, ult, origin, facing);

        // 4a. Blade behind player when mid-Z sits further back than player Z
        if (!ult.IsSheathPoseActive && ult.BladeMidZ < playerZ - 6f)
        {
            DrawBladeGhostsAndSword(gd, ultQuad, transformMatrix, ult, origin, facing);
        }
    }

    private static void RenderUltimateFrontOfPlayer(
        SpriteBatch sb,
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        SlashedDreamUltimate ult
    )
    {
        if (ult.Owner == null)
            return;

        Vector2 origin = ult.SafeFrameOrigin;
        int facing = ult.LockedFacingDir;
        float playerZ = ult.PlayerPos3D.Z;

        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        // 4b. Blade / Sheath in front of native player
        bool drawBladeBehind = !ult.IsSheathPoseActive && ult.BladeMidZ < playerZ - 6f;
        if (!drawBladeBehind)
        {
            if (ult.IsSheathPoseActive)
            {
                DrawSheathAndHilt3D(sb, ult, origin, facing);
            }
            else
            {
                DrawBladeGhostsAndSword(gd, ultQuad, transformMatrix, ult, origin, facing);
            }
        }

        // 5. Near Layer of 3D Slash Ribbons (in front of player in Z)
        DrawSlashRibbonsSplit(
            gd,
            transformMatrix,
            ult,
            origin,
            facing,
            playerZ,
            drawNearHalf: true
        );

        // 6. Monumental Cleaved Reality Seams (Stygian Resurge & dimensional scars)
        DrawCleavedSeams(gd, transformMatrix, ult);

        // 7. Subtle Dark-Crimson Edge Vignette Anchoring Smooth Camera Glides
        if (
            !WeepRenderScope.IsReflectionCapture
            && ult.Owner.whoAmI == Main.myPlayer
            && ult.Owner.TryGetModPlayer<NaughtPlayer>(out var np)
            && np.UltCameraVignetteIntensity > 0.01f
        )
        {
            DrawFramingVignette(gd, ultQuad, np.UltCameraVignetteIntensity);
        }

        // 8. Scabbard Mouth / Blade Condensation Anamorphic Gleam Flashes
        DrawGleamFlashes(sb, ult);
    }
}
