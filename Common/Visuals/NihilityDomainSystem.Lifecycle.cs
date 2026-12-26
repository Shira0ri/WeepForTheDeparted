using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public partial class NihilityDomainSystem : ModSystem
{
    public override void Load()
    {
        if (Main.dedServ)
            return;

        Main.OnPreDraw += PreDrawDomainFields;
        Main.OnPostDraw += NihilityDomainRender.PostDraw;
        IL_Main.UpdateAudio += ScaleWorldAudio;
        IL_ActiveSound.Update += ScaleAmbientSound;

        try
        {
            ChrysosPostProcessSystem.Register(new NihilityPostFilterPass());

            SkyManager.Instance[BlackHoleSky.Name] = new BlackHoleSky();
            skyRegistered = true;

            Asset<Effect>? domainShaderAsset = ShaderLoader.NihilityDomainShaderAsset;
            if (domainShaderAsset != null)
            {
                domainFilter = new Filter(
                    new NihilityDomainShaderData(domainShaderAsset, "P0"),
                    EffectPriority.VeryHigh
                );
            }
            else if (WeepCompatibility.HasNotQuiteNitrate)
            {
                domainFilter = new Filter(
                    new ScreenShaderData("FilterMiniTower")
                        .UseColor(0.08f, 0.02f, 0.05f)
                        .UseOpacity(0f),
                    EffectPriority.VeryHigh
                );
            }

            if (domainFilter != null)
                Filters.Scene[FilterName] = domainFilter;
        }
        catch (Exception ex)
            when (ex is AssetLoadException or InvalidOperationException or ObjectDisposedException)
        {
            domainFilter = null;
            ModContent
                .GetInstance<WeepForTheDepartedMod>()
                ?.Logger.Warn("Failed to register NihilityDomain filter.", ex);
        }
    }

    private static void PreDrawDomainFields(GameTime time)
    {
        DomainWaterWakeSystem.PreDraw(time);
        NihilityDomainRender.PreDraw(time);
    }

    public override void ClearWorld() => ClearWorldSession();

    public override void OnWorldUnload() => ClearWorldSession();

    private static void ClearWorldSession()
    {
        if (Main.dedServ)
            return;

        if (Main.projectile is not null)
        {
            for (int i = 0; i < Main.projectile.Length; i++)
            {
                Projectile projectile = Main.projectile[i];
                if (projectile is { active: true, ModProjectile: SlashedDreamUltimate ultimate })
                    ultimate.StopUltMusic();
            }
        }
        DeactivateDomain();
        UpdateDomainFilter(0f);
        (domainFilter?.GetShader() as NihilityDomainShaderData)?.RestoreAuxiliaryState();
        NegativeFlash = AnomalyPulse = MusicSilenceFactor = 0f;
        visibleCaster = -1;
        DomainStarSystem.Clear();
        NihilityDomainRender.ReleaseTargets();
        ChrysosRenderTargetPool.Release(NihilityDomainBloom.ScratchOwner);
    }

    private static float ScaleVolume(float volume) =>
        Main.netMode == NetmodeID.MultiplayerClient ? volume * (1f - MusicSilenceFactor) : volume;

    private static void ScaleWorldAudio(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (
            cursor.TryGotoNext(
                MoveType.After,
                i => i.MatchLdsfld<Main>(nameof(Main.musicVolume)),
                i => i.OpCode == OpCodes.Mul
            )
        )
            cursor.EmitDelegate<Func<float, float>>(ScaleVolume);
        ScaleAmbientSound(il);
    }

    private static void ScaleAmbientSound(ILContext il)
    {
        var cursor = new ILCursor(il);
        while (
            cursor.TryGotoNext(MoveType.After, i => i.MatchLdsfld<Main>(nameof(Main.ambientVolume)))
        )
            cursor.EmitDelegate<Func<float, float>>(ScaleVolume);
    }

    public override void Unload()
    {
        TargetMusicSilence = 0f;
        MusicSilenceFactor = 0f;

        if (!Main.dedServ)
        {
            ClearWorldSession();
            UnregisterSceneEffects();
            DomainStarSystem.DisposeGlow();
            Main.OnPreDraw -= PreDrawDomainFields;
            Main.OnPostDraw -= NihilityDomainRender.PostDraw;
            IL_Main.UpdateAudio -= ScaleWorldAudio;
            IL_ActiveSound.Update -= ScaleAmbientSound;
            domainFilter = null;
            skyRegistered = false;
            ChrysosPostProcessSystem.Unregister(NihilityPostFilterPass.PassId);
        }
    }

    private static void UnregisterSceneEffects()
    {
        if (skyRegistered)
        {
            UnregisterSky(SkyManager.Instance, BlackHoleSky.Name);
            skyRegistered = false;
        }
        UnregisterFilter(Filters.Scene, FilterName);
        UnregisterFilter(Filters.Scene, BlackHoleSky.Name);
    }

    internal static void UnregisterSky(SkyManager? manager, string? key)
    {
        if (manager is null || string.IsNullOrEmpty(key))
            return;
        try
        {
            Dictionary<string, CustomSky>? effects = GetEffects(manager);
            if (effects is null || !effects.TryGetValue(key, out CustomSky? entry))
                return;
            if (entry is null)
            {
                effects.Remove(key);
                return;
            }
            try
            {
                try
                {
                    if (entry.IsActive())
                        manager.Deactivate(key);
                }
                catch (InvalidOperationException)
                {
                    // Ignore deactivation errors during mod unload.
                }
                entry.Reset();
            }
            finally
            {
                effects.Remove(key);
                GetActiveSkies(manager)?.Remove(entry);
            }
        }
        catch (Exception ex) when (ex is MissingFieldException or TypeLoadException)
        {
            // Ignore private-field mismatch on unload across tML updates.
        }
    }

    internal static void UnregisterFilter(FilterManager? manager, string? key)
    {
        if (manager is null || string.IsNullOrEmpty(key))
            return;
        try
        {
            Dictionary<string, Filter>? effects = GetEffects(manager);
            if (effects is null || !effects.TryGetValue(key, out Filter? entry))
                return;
            if (entry is null)
            {
                effects.Remove(key);
                return;
            }
            try
            {
                if (entry.IsActive())
                    manager.Deactivate(key);
            }
            catch (InvalidOperationException)
            {
                // Ignore deactivation errors during mod unload.
            }
            finally
            {
                effects.Remove(key);
                LinkedList<Filter>? activeFilters = GetActiveFilters(manager);
                if (
                    activeFilters?.Remove(entry) == true
                    && entry.Priority >= GetPriorityThreshold(manager)
                )
                {
                    ref int activeCount = ref GetActiveFilterCount(manager);
                    if (activeCount > 0)
                        activeCount--;
                }
            }
        }
        catch (Exception ex) when (ex is MissingFieldException or TypeLoadException)
        {
            // Ignore private-field mismatch on unload across tML updates.
        }
    }

    // [UnsafeAccessor] on generic declaring types (EffectManager<T>) throws MissingFieldException on .NET 8;
    // Expression.Field binds the inherited protected internal _effects field once per T without S3011.
    internal static Dictionary<string, T>? GetEffects<T>(EffectManager<T> manager)
        where T : GameEffect => EffectManagerAccessor<T>.Getter(manager);

    private static class EffectManagerAccessor<T>
        where T : GameEffect
    {
        internal static readonly Func<EffectManager<T>, Dictionary<string, T>?> Getter =
            CreateGetter();

        private static Func<EffectManager<T>, Dictionary<string, T>?> CreateGetter()
        {
            try
            {
                ParameterExpression param = Expression.Parameter(
                    typeof(EffectManager<T>),
                    "manager"
                );
                return Expression
                    .Lambda<Func<EffectManager<T>, Dictionary<string, T>?>>(
                        Expression.Field(param, "_effects"),
                        param
                    )
                    .Compile();
            }
            catch (Exception ex) when (ex is ArgumentException or MissingFieldException)
            {
                return static _ => null;
            }
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_activeSkies")]
    internal static extern ref LinkedList<CustomSky>? GetActiveSkies(SkyManager manager);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_activeFilters")]
    internal static extern ref LinkedList<Filter>? GetActiveFilters(FilterManager manager);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_activeFilterCount")]
    internal static extern ref int GetActiveFilterCount(FilterManager manager);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_priorityThreshold")]
    internal static extern ref EffectPriority GetPriorityThreshold(FilterManager manager);

    private static void UpdateDomainFilter(float opacity)
    {
        if (Main.dedServ || domainFilter == null)
            return;
        if (
            Main.netMode == NetmodeID.MultiplayerClient
            && domainFilter.GetShader() is not NihilityDomainShaderData
            && !DomainNet.ViewportInside(DomainRevealOrigin)
        )
            opacity = 0f;

        if (opacity > 0.01f)
        {
            if (!domainFilter.IsActive())
                Filters.Scene.Activate(FilterName, Main.LocalPlayer.Center);

            domainFilter.GetShader().UseOpacity(opacity);
        }
        else if (domainFilter.IsActive())
        {
            Filters.Scene.Deactivate(FilterName);
        }
    }

    private sealed class NihilityPostFilterPass : IChrysosPostProcessPass
    {
        internal const string PassId = "WeepForTheDeparted.NihilityDomain.PostFilter";

        public string Id => PassId;
        public ChrysosPostProcessStage Stage => ChrysosPostProcessStage.AfterVanillaFilters;
        public int Order => 100;

        public bool HasWork() =>
            !Main.gameMenu
            && (
                IsDomainActive
                || domainFilter?.IsActive() == true
                || domainFilter?.GetShader()
                    is NihilityDomainShaderData { AuxiliaryStatePending: true }
            );

        public void Execute(in ChrysosPostProcessContext context)
        {
            try
            {
                ExecutePass(in context);
            }
            finally
            {
                (domainFilter?.GetShader() as NihilityDomainShaderData)?.RestoreAuxiliaryState();
            }
        }

        private static void ExecutePass(in ChrysosPostProcessContext context)
        {
            if (context.FinalTarget is not { IsDisposed: false } target)
            {
                DrawUngradedNpcsAfterCapture();
                return;
            }

            if (
                domainFilter?.IsActive() == true
                && domainFilter.GetShader() is NihilityDomainShaderData
            )
                NihilityDomainBloom.Apply(in context);
            GraphicsDevice device = target.GraphicsDevice;
            if (device.IsDisposed)
                return;
            RenderTargetBinding[] previousTargets = device.GetRenderTargets();
            Viewport previousViewport = device.Viewport;
            Rectangle previousScissor = device.ScissorRectangle;
            try
            {
                if (previousTargets.Length != 1 || previousTargets[0].RenderTarget != target)
                    device.SetRenderTarget(target);
                DrawUngradedNpcsAfterCapture();
            }
            finally
            {
                if (!device.IsDisposed)
                {
                    ChrysosRenderState.RestoreRenderTargetsIfChanged(device, previousTargets);
                    device.Viewport = previousViewport;
                    device.ScissorRectangle = previousScissor;
                }
            }
        }

        public void OnFrameEnd() =>
            (domainFilter?.GetShader() as NihilityDomainShaderData)?.RestoreAuxiliaryState();
    }

    private static void DrawUngradedNpcsAfterCapture()
    {
        // The legacy grade restores NPC colors after capture. The fallback grades NPCs with the world.
        if (
            WeepCompatibility.HasNotQuiteNitrate
            && IsDomainActive
            && DomainIntensity > 0.05f
            && !Main.gameMenu
        )
        {
            using var scope = WeepSpriteBatchScope.Begin(
                Main.spriteBatch,
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                rasterizer: Main.Rasterizer,
                transform: Main.GameViewMatrix.TransformationMatrix
            );
            if (!scope.IsValid)
                return;
            SpriteBatch sb = Main.spriteBatch;
            var screenRect = new Rectangle(
                (int)Main.screenPosition.X - 100,
                (int)Main.screenPosition.Y - 100,
                Main.screenWidth + 200,
                Main.screenHeight + 200
            );

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (
                    npc.active
                    && !npc.friendly
                    && !npc.isLikeATownNPC
                    && npc.Hitbox.Intersects(screenRect)
                    && (
                        Main.netMode == NetmodeID.SinglePlayer
                        || DomainNet.IsNearby(npc.Center, DomainRevealOrigin)
                    )
                )
                {
                    // Do not redraw whole intact NPC over active dismemberment slices!
                    if (NihilityDismemberNpc.CanTakeOverDraw(npc))
                        continue;

                    if (IsPartialDomain && !IsPositionInsideDomain(npc.Center))
                        continue;

                    Main.instance.DrawNPCDirect(sb, npc, npc.behindTiles, Main.screenPosition);
                }
            }
        }
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        Vector2 origin = held ? ScreenBreakFinisherSystem.HeldDomainOrigin : DomainRevealOrigin;
        if (
            Main.dedServ
            || (held ? ScreenBreakFinisherSystem.HeldPartialDomain : IsPartialDomain)
            || (!held && ((!IsDomainActive && !DomainClosingActive) || DomainIntensity <= 0.005f))
            || !DomainNet.ViewportInside(origin)
        )
            return;

        // Dim ambient lighting with the reveal and closing waves.
        float waveDim =
            !held && (DomainRevealActive || DomainClosingActive)
                ? MathHelper.Clamp(DomainRevealRadius / 1200f, 0f, 1f)
                : 1f;

        float effectIntensity = (held ? 1f : DomainIntensity) * waveDim;
        if (effectIntensity <= 0.005f)
            return;

        bool hasNotQuiteNitrate = WeepCompatibility.HasNotQuiteNitrate;
        float tileDim = hasNotQuiteNitrate ? 0.92f : 0.56f;
        float backgroundDim = hasNotQuiteNitrate ? 0.98f : 0.72f;
        tileColor = Color.Lerp(tileColor, Color.Black, effectIntensity * tileDim);
        backgroundColor = Color.Lerp(backgroundColor, Color.Black, effectIntensity * backgroundDim);
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        ApplySpectatorField();
        WeepVolumetricMist.Queue();
        UpdateMusicAndFlashes();

        float filterOpacity = (IsDomainActive || DomainClosingActive) ? DomainIntensity : 0f;
        if (ScreenBreakFinisherSystem.IsHoldingDomainFull())
            filterOpacity = 1f;
        UpdateDomainFilter(filterOpacity);
    }

    private static void UpdateMusicAndFlashes()
    {
        MusicSilenceFactor = MathHelper.Lerp(MusicSilenceFactor, TargetMusicSilence, 0.10f);
        if (Math.Abs(MusicSilenceFactor - TargetMusicSilence) < 0.005f)
            MusicSilenceFactor = TargetMusicSilence;

        if (
            Main.netMode == NetmodeID.SinglePlayer
            && MusicSilenceFactor > 0.001f
            && Main.musicFade != null
        )
        {
            float maxMusicVol = 1f - MusicSilenceFactor;
            for (int i = 0; i < Main.musicFade.Length; i++)
            {
                if (Main.musicFade[i] > maxMusicVol)
                    Main.musicFade[i] = maxMusicVol;
            }
        }

        if (DomainIntensity > 0.01f)
            DomainStarSystem.Update();

        NegativeFlash = NegativeFlash > 0.01f ? MathHelper.Lerp(NegativeFlash, 0f, 0.22f) : 0f;
        AnomalyPulse = AnomalyPulse > 0.01f ? MathHelper.Lerp(AnomalyPulse, 0f, 0.15f) : 0f;
    }
}
