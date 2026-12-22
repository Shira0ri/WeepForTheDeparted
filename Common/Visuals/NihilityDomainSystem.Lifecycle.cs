using System;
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

        Main.OnPreDraw += NihilityDomainRender.PreDraw;
        Main.OnPostDraw += NihilityDomainRender.PostDraw;
        IL_Main.UpdateAudio += ScaleWorldAudio;
        IL_ActiveSound.Update += ScaleAmbientSound;

        try
        {
            ChrysosPostProcessSystem.Register(new NihilityPostFilterPass());

            SkyManager.Instance[BlackHoleSky.Name] = new BlackHoleSky();
            skyRegistered = true;
            Filters.Scene[BlackHoleSky.Name] = new Filter(
                new ScreenShaderData("FilterMiniTower")
                    .UseColor(0.03f, 0.03f, 0.06f)
                    .UseOpacity(0f),
                EffectPriority.High
            );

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

    public override void ClearWorld() => ClearWorldSession();

    public override void OnWorldUnload() => ClearWorldSession();

    private static void ClearWorldSession()
    {
        if (Main.dedServ)
            return;

        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.ModProjectile is SlashedDreamUltimate ultimate)
                ultimate.StopUltMusic();
        DeactivateDomain();
        UpdateDomainFilter(0f);
        NegativeFlash = AnomalyPulse = MusicSilenceFactor = 0f;
        visibleCaster = -1;
        DomainStarSystem.Clear();
        NihilityDomainRender.ReleaseTargets();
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
            Main.OnPreDraw -= NihilityDomainRender.PreDraw;
            Main.OnPostDraw -= NihilityDomainRender.PostDraw;
            IL_Main.UpdateAudio -= ScaleWorldAudio;
            IL_ActiveSound.Update -= ScaleAmbientSound;
            domainFilter = null;
            skyRegistered = false;
            ChrysosPostProcessSystem.Unregister(NihilityPostFilterPass.PassId);
        }
    }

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
            !Main.gameMenu && (IsDomainActive || domainFilter?.IsActive() == true);

        public void Execute(in ChrysosPostProcessContext context)
        {
            if (context.FinalTarget is not { IsDisposed: false } target)
            {
                DrawUngradedNpcsAfterCapture();
                return;
            }

            GraphicsDevice device = target.GraphicsDevice;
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
                ChrysosRenderState.RestoreRenderTargetsIfChanged(device, previousTargets);
                device.Viewport = previousViewport;
                device.ScissorRectangle = previousScissor;
            }
        }

        public void OnFrameEnd() { }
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
            SpriteBatch sb = Main.spriteBatch;
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
            try
            {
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

                        Main.instance.DrawNPCDirect(sb, npc, false, Main.screenPosition);
                    }
                }
            }
            finally
            {
                sb.End();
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
        if (filterOpacity > 0.01f)
            SpawnDomainAmbientDust();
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

    private static void SpawnDomainAmbientDust()
    {
        // Spawn atmospheric falling red/silver rain and ash particles when fully open or opening
        if (
            !DomainClosingActive
            && (!DomainRevealActive || DomainRevealProgress > 0.35f)
            && Main.rand.NextBool(2)
        )
        {
            Vector2 spawnPos =
                Main.screenPosition + new Vector2(Main.rand.NextFloat(Main.screenWidth), -20f);
            if (
                Main.netMode != NetmodeID.MultiplayerClient
                || DomainNet.IsNearby(spawnPos, DomainRevealOrigin)
            )
            {
                var d = Dust.NewDustPerfect(
                    spawnPos,
                    DustID.CrimsonTorch,
                    new Vector2(Main.rand.NextFloat(-2f, -1f), Main.rand.NextFloat(8f, 16f)),
                    0,
                    Color.Lerp(Color.Crimson, Color.White, Main.rand.NextFloat(0.3f)),
                    Main.rand.NextFloat(0.8f, 1.4f)
                );
                d.noGravity = true;
            }
        }

        // Spawn suction convergence particles collapsing into the player during the reverse closing wave
        if (DomainClosingActive && Main.rand.NextBool(2) && DomainRevealRadius > 20f)
        {
            Vector2 dustOffset = Main.rand.NextVector2CircularEdge(
                Math.Min(DomainRevealRadius * 0.85f, 900f),
                Math.Min(DomainRevealRadius * 0.85f, 900f)
            );
            Vector2 dustPos = DomainRevealOrigin + dustOffset;
            Vector2 dustVel =
                (DomainRevealOrigin - dustPos).SafeNormalize(Vector2.Zero)
                * Main.rand.NextFloat(8f, 16f);
            var d = Dust.NewDustPerfect(
                dustPos,
                DustID.CrimsonTorch,
                dustVel,
                0,
                Color.Lerp(Color.Crimson, Color.White, 0.35f),
                Main.rand.NextFloat(0.9f, 1.4f)
            );
            d.noGravity = true;
        }
    }
}
